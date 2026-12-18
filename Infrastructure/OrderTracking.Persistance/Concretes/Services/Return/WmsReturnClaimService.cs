using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Application.DTOs.OperationLog;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Müşteriye açık iade akışının yazma servisi. Belge ve satırları tek transaction'da açar;
    /// sipariş sağlayıcıda doğrulanmadan belge açılmaz.
    /// Sipariş/ürün WMS'e aktarılmamış olabileceği için kodlar boş bırakılabilir, sağlayıcı kodları saklanır.
    ///
    /// İade ürün satırı ve adet bazındadır: bir siparişe birden çok talep açılabilir, her talep kendi belge
    /// numarasını ve kargo gönderisini alır; ancak bir adet yalnızca bir kez iade edilir. İptal edilmemiş her
    /// talep (açık, kabul ya da red) satırın adedini tüketir, yalnızca iptal (9) adedi serbest bırakır.
    ///
    /// Talep yazıldıktan sonra paket kargo firmasına da bildirilir; bu adım talebi <b>kesmez</b>:
    /// gönderi açılamazsa talep açık kalır, sonuçta durumu bildirilir ve müşteri paketi firmanın
    /// anlaşmalı gönderi numarasıyla şubeye teslim edebilir. Hata dbo.WmsOperationLogs'a yazılır.
    ///
    /// Şirket o site için ayarı açtıysa sipariş sitede de seçtiği duruma geçer (talep açılınca, onaylanınca,
    /// reddedilince), talep iptal edilir ya da silinirse önceki durumuna döner (<see cref="IOrderReturnStatusService"/>).
    /// Siteye yazılamaması da talebi kesmez, aynı günlüğe yazılır.
    ///
    /// Şirketin iade kuralları (<see cref="IWmsReturnClaimPolicyService"/>, varsayılan kapalı) talebe şunları ekler: değişimde
    /// yerine istenen beden / renk, ürünün fotoğrafı ve kurala uyan talebin hemen onaylanması. Değişim siparişi ve hediye çeki
    /// burada açılmaz; onları onaydan sonra personel açar.
    /// </summary>
    public sealed class WmsReturnClaimService : IWmsReturnClaimService
    {
        /// <summary>Kod açıklamaları bu dilden okunur.</summary>
        private const string Lang = WmsDefaults.LangCode;

        /// <summary>Belge numarasının türü: <c>1-RC-{sıra}</c>. Sayaç <c>dbo.WmsReturnClaimSequences</c>'tedir.</summary>
        private const string SequenceCode = "RC";

        /// <summary>dbo.WmsReturnClaimStatus: 9 İptal. İptal edilmiş talep yeni talebi engellemez.</summary>
        private const byte CancelledStatusCode = 9;

        /// <summary>dbo.WmsReturnClaimStatus: 4 Kabul.</summary>
        private const byte AcceptedStatusCode = 4;

        /// <summary>dbo.WmsReturnClaimStatus: 5 Red.</summary>
        private const byte RejectedStatusCode = 5;

        /// <summary>Ayar tanımlı değilse paketin kargoya verilmesi için tanınan gün sayısı.</summary>
        private const int DefaultValidDayLimit = 15;

        /// <summary>WmsReturnClaimLines.ItemDescription / VariantDescription kolonlarının uzunluğu.</summary>
        private const int MaxItemTextLength = 250;

        /// <summary>Aynı siparişin talep kilidi için beklenecek en uzun süre.</summary>
        private const int OrderLockTimeoutMilliseconds = 15000;

        /// <summary>Kilit alınamadığında SQL'in fırlattığı hata numarası (<see cref="AcquireOrderLockAsync"/>).</summary>
        private const int OrderLockFailedErrorNumber = 50001;

        /// <summary>
        /// dbo.WmsAfterReturnClaimActions: iade tutarı müşterinin banka hesabına (IBAN) aktarılır.
        /// Karta iadenin kodu tanımda değişebildiği için (canlıda REFUND) kontrol bu koda göre yapılır.
        /// </summary>
        private const string BankRefundActionCode = WmsReturnClaimActionCodes.Bank;

        /// <summary>2 harf ülke kodu + 2 kontrol hanesi + hesap; TR IBAN'ları ayrıca 26 karakter olmalıdır.</summary>
        private static readonly Regex IbanPattern = new("^[A-Z]{2}[0-9]{2}[A-Z0-9]{10,30}$", RegexOptions.Compiled);

        private readonly WmsHubDbContext _context;
        private readonly WmsCompanyCatalog _catalog;
        private readonly IOrderTrackingService _orderTrackingService;
        private readonly IOrderReturnClaimQuantityService _returnClaimQuantityService;
        private readonly IWmsSystemUserProvider _systemUserProvider;
        private readonly IWmsReturnClaimCargoService _returnClaimCargoService;
        private readonly IWmsOperationLogService _operationLogService;
        private readonly IWmsReturnClaimPushNotifier _pushNotifier;
        private readonly IOrderReturnStatusService _orderReturnStatusService;
        private readonly IWmsReturnClaimPolicyService _policyService;
        private readonly IWmsReturnClaimExchangeService _exchangeService;
        private readonly IWmsReturnClaimPhotoService _photoService;

        public WmsReturnClaimService(
            WmsHubDbContext context,
            WmsCompanyCatalog catalog,
            IOrderTrackingService orderTrackingService,
            IOrderReturnClaimQuantityService returnClaimQuantityService,
            IWmsSystemUserProvider systemUserProvider,
            IWmsReturnClaimCargoService returnClaimCargoService,
            IWmsOperationLogService operationLogService,
            IWmsReturnClaimPushNotifier pushNotifier,
            IOrderReturnStatusService orderReturnStatusService,
            IWmsReturnClaimPolicyService policyService,
            IWmsReturnClaimExchangeService exchangeService,
            IWmsReturnClaimPhotoService photoService)
        {
            _context = context;
            _catalog = catalog;
            _orderTrackingService = orderTrackingService;
            _returnClaimQuantityService = returnClaimQuantityService;
            _systemUserProvider = systemUserProvider;
            _returnClaimCargoService = returnClaimCargoService;
            _operationLogService = operationLogService;
            _pushNotifier = pushNotifier;
            _orderReturnStatusService = orderReturnStatusService;
            _policyService = policyService;
            _exchangeService = exchangeService;
            _photoService = photoService;
        }

        /// <summary>
        /// Siparişe iade talebi açar ve müşteriye gösterilecek takip kodu + kargo bilgisini döner.
        /// Satırlar sipariş satırına bağlanır; istenen adet satırın kalan iade adedini aşamaz. Kalan adet
        /// sipariş kilidi altında yeniden okunur, böylece eşzamanlı iki talep aynı adedi alamaz.
        /// </summary>
        public async Task<WmsReturnClaimResultResponse> CreateAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CreateWmsReturnClaimRequest request,
            string? createdIp = null,
            CancellationToken cancellationToken = default)
        {
            if (request.Items is null || request.Items.Count == 0)
                throw WmsErrors.ReturnClaimItemsRequired;

            if (request.Items.Any(i => i.Quantity <= 0))
                throw WmsErrors.ReturnClaimInvalidQuantity;

            // Sipariş sağlayıcıda var mı ve iadeye uygun mu? Satırlar ve kalan iade adetleri de buradan gelir.
            var order = await _orderTrackingService.GetOrderDetailAsync(companyId, extensionId, orderNumber, cancellationToken);
            if (!order.CanRequestReturn)
                throw WmsErrors.ReturnClaimBlocked(order.ReturnBlockReasons);

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw WmsErrors.ReturnClaimNotAllowed;

            var normalizedOrderNumber = order.OrderNumber;

            // Değişim ve hediye çeki şirketin kurallarında kapalıysa yalnız işlem adıdır; ödeme tipi kuralı onlara da uygulanır.
            var policy = await _policyService.ReadAsync(companyId, cancellationToken);
            var isExchange = policy.IsExchangeEnabled
                && IsAction(request, WmsReturnClaimActionCodes.Exchange)
                && _exchangeService.IsSupported(extensionCode);
            var isGiftVoucher = policy.IsGiftVoucherEnabled && IsAction(request, WmsReturnClaimActionCodes.GiftVoucher);

            // İade yöntemi siparişin ödeme tipine uymalı; hesaba iadede IBAN'sız talep açılmaz.
            var refundAccount = ResolveRefundAccount(
                order.PaymentTypeCode, request, isAvailableForAllPayments: isExchange || isGiftVoucher);

            // Satırlar sipariş satırına bağlanır; kalan adet aşılıyorsa müşteri bilgisi ve kargo okunmadan dönülür.
            var claimLines = BindOrderLines(request.Items, order.Items);
            if (claimLines.FirstOrDefault(l => !l.OrderItem.IsReturnable) is { } excluded)
                throw WmsErrors.ReturnClaimProductExcluded(excluded.OrderItem.ProductName);
            var returnableBeforeLock = order.Items
                .GroupBy(i => i.LineId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().ReturnableQuantity, StringComparer.Ordinal);
            EnsureReturnable(claimLines, returnableBeforeLock);

            var lineReferences = order.Items.Select(ToLineReference).ToList();

            // Fotoğraf ve yerine istenen ürün talep yazılmadan doğrulanır; eksikse müşteri aynı adımda düzeltir.
            var newLines = await PrepareLinesAsync(
                companyId, extensionCode, normalizedOrderNumber, request, claimLines, policy, isExchange, cancellationToken);

            // Belgede müşteri kartı tutulmaz; ad sağlayıcıdan maskelenmemiş olarak okunur
            // (müşteriye açık uçlar adı "B***k" biçiminde döndüğü için istekten alınamaz).
            var customerName = await _orderTrackingService.GetOrderCustomerNameAsync(
                companyId, extensionId, normalizedOrderNumber, cancellationToken);

            var cargo = await ResolveCargoCompanyAsync(companyId, request.CargoExtensionId, cancellationToken);

            // Ürün WMS'e aktarılmamış olabilir: katalogda bulunmayan kodlar satırda boş kalır,
            // birleşik tedarikçi kodu (NEBIMV3|EH-6023|017|M) ürün/renk/beden koduna ayrıştırılır.
            var catalogLines = await ResolveCatalogCodesAsync(
                companyId, claimLines.Select(l => l.Request).ToList(), cancellationToken);

            // EnableRetryOnFailure açık olduğu için kullanıcı transaction'ı execution strategy içinde açılmalıdır.
            var strategy = _context.Database.CreateExecutionStrategy();

            var (claimId, claimNumber, claimDate) = await strategy.ExecuteAsync(async ct =>
            {
                _context.ChangeTracker.Clear();

                await using var transaction = await _context.Database.BeginTransactionAsync(ct);

                // Kilit altında güncel adet: aynı siparişe az önce commit olmuş bir talep burada görünür.
                await AcquireOrderLockAsync(companyId, extensionCode, normalizedOrderNumber, ct);

                var claimedQuantities = await _returnClaimQuantityService.GetClaimedQuantitiesAsync(
                    companyId, extensionId, normalizedOrderNumber, lineReferences, ct);

                // Kilit öncesi okunan kalan adet üst sınırdır: arada iptal edilen bir talep adedi serbest
                // bıraksa bile, sağlayıcıda iptal / iade edilmiş satır yeniden iade edilebilir hale gelmez.
                EnsureReturnable(claimLines, lineReferences
                    .GroupBy(l => l.LineId, StringComparer.Ordinal)
                    .ToDictionary(
                        g => g.Key,
                        g => Math.Min(
                            returnableBeforeLock.GetValueOrDefault(g.Key),
                            Math.Max(0, g.First().Quantity - claimedQuantities.GetValueOrDefault(g.Key))),
                        StringComparer.Ordinal));

                var now = DateTime.UtcNow;

                var claim = new WmsReturnClaim
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    ClaimNumber = await NextClaimNumberAsync(companyId, ct),
                    OrderNumber = normalizedOrderNumber,
                    ExtensionCode = extensionCode,
                    SyncSource = 3,
                    ClaimDate = now,
                    StatusCode = 0,
                    ReturnReasonCode = request.ReturnReasonCode,
                    AfterReturnActionCode = request.AfterReturnActionCode,
                    CustomerNote = request.CustomerNote,
                    Iban = refundAccount.Iban,
                    IbanAccountDescription = refundAccount.AccountName,
                    CustomerDescription = customerName,
                    // Kargo firması yalnızca extension tanımıyla tutulur; firma adı belgede tekrar edilmez.
                    CargoExtensionId = cargo?.CargoExtensionId,
                    CreatedIp = createdIp,
                    LastSyncedDate = now,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _context.Set<WmsReturnClaim>().AddAsync(claim, ct);

                // Üretilen konfigürasyonlarda ilişki tanımı yoktur; EF tek SaveChanges içinde başlık/satır
                // INSERT sırasını çözemez, bu yüzden başlık (ve sıra satırı) ayrı turda yazılır.
                await _context.SaveChangesAsync(ct);

                var sortOrder = 0;
                foreach (var newLine in newLines)
                {
                    var line = newLine.Line;
                    var item = line.Request;
                    var catalog = catalogLines[item];

                    await _context.Set<WmsReturnClaimLine>().AddAsync(new WmsReturnClaimLine
                    {
                        Id = newLine.Id,
                        ClaimHeaderId = claim.Id,
                        CompanyId = companyId,
                        SortOrder = ++sortOrder,
                        ExternalClaimLineId = item.ExternalClaimLineId,
                        ItemCode = catalog.ItemCode,
                        ColorCode = catalog.ColorCode,
                        ItemDim1Code = catalog.ItemDim1Code,
                        Barcode = item.Barcode,
                        SourceImageUrl = item.SourceImageUrl,
                        ItemDescription = Truncate(line.OrderItem.ProductName, MaxItemTextLength),
                        VariantDescription = Truncate(string.Join(" / ", line.OrderItem.Options), MaxItemTextLength),
                        UnitPrice = UnitPriceOf(line),
                        Quantity = item.Quantity,
                        ReturnReasonCode = ReasonCodeOf(line, request),
                        ExchangeVariantId = newLine.Exchange?.VariantId,
                        ExchangeVariantDescription = Truncate(newLine.Exchange?.Description, MaxItemTextLength),
                        CreatedIp = createdIp,
                        CreatedDate = now,
                        UpdatedDate = now
                    }, ct);
                }

                await _context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                return (claim.Id, claim.ClaimNumber, now);
            }, cancellationToken);

            await TryStorePhotosAsync(companyId, claimId, claimNumber, newLines, CancellationToken.None);

            // Talep yazıldı; müşteri sayfayı kapatsa da sitedeki siparişin durumu değişir.
            await TryMarkOrderReturnRequestedAsync(
                companyId, extensionId, extensionCode, normalizedOrderNumber, claimNumber, lineReferences, CancellationToken.None);

            // Paket kargo firmasına bildirilir; talep yazıldıktan sonra yapılır ve talebi kesmez.
            var (cargoResult, cargoError) = await TryCreateCargoAsync(
                companyId, extensionId, normalizedOrderNumber, claimNumber, request, createdIp, cancellationToken);

            var dayLimit = await ResolveValidDayLimitAsync(companyId, cancellationToken);

            // Kurala uyan talep hemen onaylanır; müşteriye iki mesaj yerine yalnız onay SMS'i gider.
            var approval = await TryApproveByRuleAsync(
                companyId, claimNumber, policy, ToApprovalCandidate(request, claimLines, order.OrderDate, claimDate),
                CancellationToken.None);

            // Müşteri talebin alındığını SMS ile öğrenir; talep commit edildiği için gönderim hatası talebi kesmez.
            // Onay SMS'i kapalıysa kendiliğinden onaylanan talepte de bu SMS gider, müşteri habersiz kalmaz.
            var sms = approval is null || approval.Decision.IsSmsDisabled
                ? await TrySendCreatedSmsAsync(
                    companyId, extensionId, normalizedOrderNumber, claimNumber, request.CustomerNote,
                    cargoResult?.Cargo.CargoReferenceId, cancellationToken)
                : (IsSent: approval.Decision.IsSmsSent, approval.Decision.MaskedPhone, Error: approval.Decision.SmsError);

            // Mağaza yeni talebi telefonundan öğrenir. Talep yazıldı; müşteri sayfayı kapatsa da bildirim gider.
            await _pushNotifier.NotifyCreatedAsync(new WmsReturnClaimCreatedPush(
                companyId, claimId, claimNumber, normalizedOrderNumber, request.ReturnReasonCode,
                request.Items.Sum(i => i.Quantity), cargoResult is null, sms.Error is not null, approval?.RuleName), CancellationToken.None);

            return new WmsReturnClaimResultResponse(
                claimNumber,
                cargo?.Name,
                cargo?.CustomerNo,
                cargo?.AccountTitle,
                claimDate.AddDays(dayLimit),
                dayLimit,
                cargoResult is not null,
                cargoResult,
                cargoError,
                sms.IsSent,
                sms.MaskedPhone,
                sms.Error,
                approval is not null);
        }

        /// <summary>
        /// Talep satırlarını yazılacak hâle getirir: fotoğraflar okunur, değişimde yerine istenen ürün sitede doğrulanır.
        /// </summary>
        private async Task<List<NewClaimLine>> PrepareLinesAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            CreateWmsReturnClaimRequest request,
            List<ClaimLine> claimLines,
            WmsReturnClaimPolicyDto policy,
            bool isExchange,
            CancellationToken cancellationToken)
        {
            var photos = claimLines
                .Select(l => _photoService.Prepare(policy, ReasonCodeOf(l, request), l.OrderItem.ProductName, l.Request.Photos))
                .ToList();

            var selections = isExchange
                ? await _exchangeService.ResolveSelectionsAsync(
                    companyId, extensionCode, orderNumber,
                    claimLines.Select(l => new WmsExchangeSelectionRequest(
                        l.OrderItem.LineId, l.Request.ExchangeVariantId, l.Request.Quantity, l.OrderItem.ProductName)).ToList(),
                    cancellationToken)
                : null;

            return claimLines
                .Select((line, index) => new NewClaimLine(Guid.NewGuid(), line, selections?[index], photos[index]))
                .ToList();
        }

        /// <summary>Fotoğrafları saklar. Dosya deposuna ulaşılamazsa talep fotoğrafsız kalır, sebebi günlüğe yazılır.</summary>
        private async Task TryStorePhotosAsync(
            Guid companyId,
            Guid claimId,
            string claimNumber,
            List<NewClaimLine> lines,
            CancellationToken cancellationToken)
        {
            if (lines.All(l => l.Photos.Count == 0))
                return;

            try
            {
                await _photoService.StoreAsync(
                    companyId, claimId, lines.Select(l => (l.Id, l.Photos)).ToList(), cancellationToken);
            }
            catch (Exception ex)
            {
                await TryLogClaimErrorAsync(companyId, claimNumber, WmsLogPhases.Line, WmsLogCodes.Warning, ex, cancellationToken);
            }
        }

        /// <summary>
        /// Talep şirketin otomatik onay kurallarından birine uyuyorsa onaylar ve kuralın adını talebe yazar. Uymuyorsa ya da
        /// onaylanamazsa null döner; talep personelin kararını bekler.
        /// </summary>
        private async Task<RuleApproval?> TryApproveByRuleAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimPolicyDto policy,
            WmsReturnClaimApprovalCandidate candidate,
            CancellationToken cancellationToken)
        {
            if (WmsReturnClaimAutoApprovalMatcher.Match(policy, candidate) is not { } rule)
                return null;

            try
            {
                // Kargo adımı talebi ayrıca güncellemiş olabilir; karar güncel kayda yazılır.
                _context.ChangeTracker.Clear();

                var decision = await DecideAsync(
                    companyId, claimNumber, new WmsReturnClaimDecisionRequest(companyId, claimNumber), AcceptedStatusCode,
                    WmsReturnClaimSmsType.Approved, cancellationToken, rule.Name);
                return new RuleApproval(rule.Name, decision);
            }
            catch (Exception ex)
            {
                await TryLogClaimErrorAsync(companyId, claimNumber, WmsLogPhases.Settings, WmsLogCodes.Warning, ex, cancellationToken);
                return null;
            }
        }

        private static WmsReturnClaimApprovalCandidate ToApprovalCandidate(
            CreateWmsReturnClaimRequest request,
            List<ClaimLine> claimLines,
            DateTime? orderDate,
            DateTime claimDate) =>
            new(
                claimLines.Select(l => ReasonCodeOf(l, request)).ToList(),
                request.AfterReturnActionCode,
                orderDate,
                claimDate,
                claimLines.Sum(l => UnitPriceOf(l) * l.Request.Quantity));

        private static string? ReasonCodeOf(ClaimLine line, CreateWmsReturnClaimRequest request) =>
            line.Request.ReturnReasonCode ?? request.ReturnReasonCode;

        private static decimal UnitPriceOf(ClaimLine line) =>
            (decimal)Math.Round(line.OrderItem.UnitPrice, 2, MidpointRounding.AwayFromZero);

        private static bool IsAction(CreateWmsReturnClaimRequest request, string actionCode) =>
            string.Equals(request.AfterReturnActionCode?.Trim(), actionCode, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Talep oluşturma SMS'ini gönderir. Talep zaten yazılmış olduğundan hiçbir hata dışarı taşınmaz:
        /// sağlayıcı hatası da, beklenmeyen hata da sonuçta sebebiyle döner. Şirket bu SMS'i kapattıysa hatasız "gönderilmedi" döner.
        /// </summary>
        private async Task<(bool IsSent, string? MaskedPhone, string? Error)> TrySendCreatedSmsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            string? note,
            string? cargoCode,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!await _context.IsReturnClaimSmsEnabledAsync(companyId, WmsReturnClaimSmsType.Created, cancellationToken))
                    return (false, null, null);

                var message = await BuildClaimSmsMessageAsync(
                    companyId, claimNumber, orderNumber, note, cargoCode, WmsReturnClaimSmsType.Created, cancellationToken);
                var smsProviderCode = await _context.ResolveOrderTrackingSettingAsync(companyId, WmsOrderTrackingSettingKeys.SmsExtensionCode, cancellationToken);

                var maskedPhone = await _orderTrackingService.SendOrderSmsAsync(
                    companyId, extensionId, orderNumber, message, smsProviderCode, cancellationToken);

                return (true, maskedPhone, null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return (false, null, ex.Message);
            }
        }

        /// <summary>
        /// Talebin paketini kargo firmasına bildirir. Gönderi açılamazsa talep iptal edilmez:
        /// hata mesajı sonuca konur ve dbo.WmsOperationLogs'a yazılır (günlük de yazılamazsa
        /// akış yine bozulmaz). Müşteri bu durumda paketi firmanın anlaşmalı gönderi numarasıyla
        /// teslim eder; gönderi sonradan <c>return-claims/{claimNumber}/cargo</c> ile açılabilir.
        /// </summary>
        private async Task<(WmsReturnClaimCargoResultResponse? Cargo, string? ErrorMessage)> TryCreateCargoAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            CreateWmsReturnClaimRequest request,
            string? createdIp,
            CancellationToken cancellationToken)
        {
            try
            {
                var cargo = await _returnClaimCargoService.CreateAsync(
                    companyId,
                    extensionId,
                    orderNumber,
                    claimNumber,
                    new CreateWmsReturnClaimCargoRequest(
                        companyId,
                        extensionId,
                        orderNumber,
                        claimNumber,
                        request.CargoExtensionId,
                        request.PieceCount,
                        request.Desi,
                        request.Kg),
                    createdIp,
                    cancellationToken);

                return (cargo, null);
            }
            catch (Exception ex)
            {
                // Kargo firmasına ulaşılamaması talebi geçersiz kılmaz; talep açık kalır.
                await TryLogClaimErrorAsync(companyId, claimNumber, WmsLogPhases.Cargo, WmsLogCodes.ImportFailed, ex, cancellationToken);

                return (null, ex.Message);
            }
        }

        /// <summary>
        /// Sitedeki siparişi ayarda seçilen iade durumuna alır; siparişin iade edilebilir bütün adetleri (önceki taleplerle
        /// birlikte) talep edildiyse siparişin tamamı, edilmediyse bir kısmı için. Hata talebi kesmez, günlüğe yazılır.
        /// </summary>
        private async Task TryMarkOrderReturnRequestedAsync(
            Guid companyId,
            Guid extensionId,
            string extensionCode,
            string orderNumber,
            string claimNumber,
            List<OrderReturnLineReference> lines,
            CancellationToken cancellationToken)
        {
            try
            {
                var claimedQuantities = await _returnClaimQuantityService.GetClaimedQuantitiesAsync(
                    companyId, extensionId, orderNumber, lines, cancellationToken);

                await _orderReturnStatusService.MarkRequestedAsync(
                    companyId, extensionCode, orderNumber,
                    OrderReturnLineReference.AreAllClaimed(lines, claimedQuantities), cancellationToken);
            }
            catch (Exception ex)
            {
                await TryLogClaimErrorAsync(companyId, claimNumber, WmsLogPhases.Order, WmsLogCodes.OrderStatusFailed, ex, cancellationToken);
            }
        }

        /// <summary>
        /// Onaylanan / reddedilen talebin sitedeki siparişini ayarda seçilen duruma alır. Reddedilen siparişin başka geçerli
        /// talebi varsa sipariş iade durumunda kalır. Hata kararı kesmez: günlüğe yazılır, sebebi döner.
        /// </summary>
        private async Task<string?> TryMarkOrderDecidedAsync(
            Guid companyId,
            WmsReturnClaim claim,
            CancellationToken cancellationToken)
        {
            try
            {
                var isApproved = claim.StatusCode == AcceptedStatusCode;
                if (isApproved || !await HasActiveClaimAsync(companyId, claim.ExtensionCode, claim.OrderNumber, cancellationToken))
                    await _orderReturnStatusService.MarkDecidedAsync(
                        companyId, claim.ExtensionCode, claim.OrderNumber, isApproved, cancellationToken);

                return null;
            }
            catch (Exception ex)
            {
                await TryLogClaimErrorAsync(
                    companyId, claim.ClaimNumber, WmsLogPhases.Order, WmsLogCodes.OrderStatusFailed, ex, cancellationToken);

                return ex.Message;
            }
        }

        /// <summary>Siparişin iptal ve ret dışında talebi var mı.</summary>
        private Task<bool> HasActiveClaimAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            CancellationToken cancellationToken)
            => _context.Set<WmsReturnClaim>().AsNoTracking()
                .AnyAsync(c => c.CompanyId == companyId
                            && c.ExtensionCode == extensionCode
                            && c.OrderNumber == orderNumber
                            && c.StatusCode != CancelledStatusCode
                            && c.StatusCode != RejectedStatusCode, cancellationToken);

        /// <summary>
        /// Talep iptal edilince / silinince sitedeki siparişi talepten önceki durumuna döndürür. Siparişin başka geçerli
        /// (iptal ve ret dışında) talebi varsa sipariş iade talebi durumunda kalır. Hata işlemi kesmez, günlüğe yazılır.
        /// </summary>
        private async Task TryRestoreOrderStatusAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            string claimNumber,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!await HasActiveClaimAsync(companyId, extensionCode, orderNumber, cancellationToken))
                    await _orderReturnStatusService.RestoreAsync(companyId, extensionCode, orderNumber, cancellationToken);
            }
            catch (Exception ex)
            {
                await TryLogClaimErrorAsync(companyId, claimNumber, WmsLogPhases.Order, WmsLogCodes.OrderStatusFailed, ex, cancellationToken);
            }
        }

        /// <summary>Talebi kesmeyen bir hatayı dbo.WmsOperationLogs'a yazar; günlük de yazılamazsa akış bozulmaz.</summary>
        private async Task TryLogClaimErrorAsync(
            Guid companyId,
            string claimNumber,
            string phase,
            string code,
            Exception exception,
            CancellationToken cancellationToken)
        {
            _context.ChangeTracker.Clear();

            try
            {
                await _operationLogService.WriteAsync(new WmsOperationLogEntry(
                    CompanyId: companyId,
                    ModuleCode: WmsLogModules.Claim,
                    SeverityCode: (byte)WmsLogSeverityCode.Error,
                    Message: exception.Message,
                    Phase: phase,
                    Code: code,
                    Detail: exception.ToString(),
                    ApplicationCode: WmsApplicationCodes.Claim,
                    ExternalReference: claimNumber), null, cancellationToken);
            }
            catch
            {
                // Günlük yazılamazsa da işlemin sonucunu döndürmeye devam edilir.
            }
        }

        /// <summary>Siparişe açılmış iade taleplerini ürün satırlarıyla döner.</summary>
        public async Task<List<WmsReturnClaimListResponse>> GetByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var normalized = orderNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
                return [];

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);

            if (extensionCode is null)
                return [];

            var claims = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId
                         && c.ExtensionCode == extensionCode
                         && c.OrderNumber == normalized)
                .OrderByDescending(c => c.ClaimDate)
                .ToListAsync(cancellationToken);

            if (claims.Count == 0)
                return [];

            var claimIds = claims.Select(c => c.Id).ToList();
            var lines = await _context.Set<WmsReturnClaimLine>().AsNoTracking()
                .Where(l => claimIds.Contains(l.ClaimHeaderId))
                .OrderBy(l => l.SortOrder)
                .ToListAsync(cancellationToken);

            return claims.Select(c => new WmsReturnClaimListResponse(
                c.Id,
                c.ClaimNumber,
                c.ClaimDate,
                c.StatusCode,
                c.ReturnReasonCode,
                c.AfterReturnActionCode,
                c.CargoReferenceId,
                c.CargoTrackingNumber,
                lines.Where(l => l.ClaimHeaderId == c.Id)
                    .Select(l => new WmsReturnClaimLineListResponse(
                        l.SortOrder, l.ItemCode, l.ColorCode,
                        l.ItemDim1Code, l.Barcode, l.Quantity, l.ReturnReasonCode))
                    .ToList()))
                .ToList();
        }

        /// <summary>
        /// Siparişin iade taleplerini tüm detayıyla döner: kod açıklamaları (durum, sebep, iade sonrası
        /// işlem), kargo firması bilgisi ve ürün satırları. Açıklamalar yalnızca belgede geçen kodlar için
        /// toplu okunur; belge sayısı az olduğu için satırlar tek sorguda çekilip bellekte eşlenir.
        /// Giriş istemeyen müşteri uçlarından döndüğü için IBAN ve hesap sahibi boş gelir.
        /// </summary>
        public async Task<List<WmsReturnClaimDetailResponse>> GetDetailByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var normalized = orderNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
                return [];

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);

            if (extensionCode is null)
                return [];

            var claims = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId
                         && c.ExtensionCode == extensionCode
                         && c.OrderNumber == normalized)
                .OrderByDescending(c => c.ClaimDate)
                .ToListAsync(cancellationToken);

            var details = await BuildDetailsAsync(companyId, claims, cancellationToken);

            // Sipariş numarasını bilen herkes bu ucu çağırabilir: banka hesabı yanıta konmaz.
            return details
                .Select(d => d with { Iban = null, IbanAccountDescription = null })
                .ToList();
        }

        /// <summary>
        /// Şirketin iade taleplerini tüm detayıyla döner (eski WMS'e aktarım). Belge numarası verilirse
        /// tek belge döner; verilmezse tarih aralığı zorunludur, böylece tüm tablo dökülmez.
        /// </summary>
        public async Task<List<WmsReturnClaimDetailResponse>> GetDetailByCompanyAsync(
            Guid companyId,
            DateTime? startDate,
            DateTime? endDate,
            string? claimNumber,
            CancellationToken cancellationToken = default)
        {
            var normalizedClaimNumber = string.IsNullOrWhiteSpace(claimNumber) ? null : claimNumber.Trim();

            if (normalizedClaimNumber is null && (startDate is null || endDate is null))
                throw WmsErrors.ReturnClaimDateRangeRequired;

            var query = _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId);

            if (normalizedClaimNumber is not null)
            {
                query = query.Where(c => c.ClaimNumber == normalizedClaimNumber);
            }
            else
            {
                // Bitiş tarihi gün olarak verilebildiği için gün sonuna kadar kapsanır.
                var rangeStart = startDate!.Value;
                var rangeEnd = endDate!.Value.TimeOfDay == TimeSpan.Zero
                    ? endDate.Value.AddDays(1)
                    : endDate.Value;

                query = query.Where(c => c.ClaimDate >= rangeStart && c.ClaimDate < rangeEnd);
            }

            var claims = await query
                .OrderByDescending(c => c.ClaimDate)
                .ToListAsync(cancellationToken);

            return await BuildDetailsAsync(companyId, claims, cancellationToken);
        }

        /// <summary>
        /// Talep listesini detay yanıtına çevirir: kod açıklamaları (durum, sebep, iade sonrası işlem),
        /// kargo firması bilgisi ve ürün satırları. Açıklamalar yalnızca belgelerde geçen kodlar için
        /// toplu okunur; satırlar tek sorguda çekilip bellekte eşlenir.
        /// </summary>
        private async Task<List<WmsReturnClaimDetailResponse>> BuildDetailsAsync(
            Guid companyId,
            List<WmsReturnClaim> claims,
            CancellationToken cancellationToken)
        {
            if (claims.Count == 0)
                return [];

            var claimIds = claims.Select(c => c.Id).ToList();

            var lines = await _context.Set<WmsReturnClaimLine>().AsNoTracking()
                .Where(l => claimIds.Contains(l.ClaimHeaderId))
                .OrderBy(l => l.SortOrder)
                .ToListAsync(cancellationToken);

            var statusCodes = claims.Select(c => c.StatusCode)
                .Distinct()
                .ToList();

            var statusNames = await _context.Set<WmsReturnClaimStatus>().AsNoTracking()
                .Where(d => statusCodes.Contains(d.StatusCode))
                .Select(d => new { d.StatusCode, d.StatusDescription })
                .ToDictionaryAsync(d => d.StatusCode, d => d.StatusDescription, cancellationToken);

            var reasonCodes = claims.Select(c => c.ReturnReasonCode)
                .Concat(lines.Select(l => l.ReturnReasonCode))
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct()
                .ToList();

            var reasonNames = reasonCodes.Count == 0
                ? []
                : await _context.Set<WmsReturnClaimReason>().AsNoTracking()
                    .Where(r => r.CompanyId == companyId && reasonCodes.Contains(r.ReturnCode))
                    .Select(r => new { r.ReturnCode, r.ReturnReasonDescription })
                    .ToDictionaryAsync(r => r.ReturnCode, r => r.ReturnReasonDescription, cancellationToken);

            var actionCodes = claims.Select(c => c.AfterReturnActionCode)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct()
                .ToList();

            var actionNames = actionCodes.Count == 0
                ? []
                : await _context.Set<WmsAfterReturnClaimAction>().AsNoTracking()
                    .Where(a => actionCodes.Contains(a.ActionCode))
                    .Select(a => new { a.ActionCode, a.ActionDescription })
                    .ToDictionaryAsync(a => a.ActionCode, a => a.ActionDescription, cancellationToken);

            var cargoExtensionIds = claims.Select(c => c.CargoExtensionId)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            var cargoExtensions = cargoExtensionIds.Count == 0
                ? []
                : await _context.Set<ExtensionRef>().AsNoTracking()
                    .Where(e => cargoExtensionIds.Contains(e.Id))
                    .Select(e => new { e.Id, e.Code, e.Name })
                    .ToListAsync(cancellationToken);

            // Anlaşmalı gönderi no ve hesap ünvanı şirketin iade kargo tanımındadır.
            var cargoAccounts = cargoExtensionIds.Count == 0
                ? []
                : await _context.Set<WmsReturnClaimCargoCompany>().AsNoTracking()
                    .Where(c => c.CompanyId == companyId && cargoExtensionIds.Contains(c.CargoExtensionId))
                    .Select(c => new { c.CargoExtensionId, c.CustomerNo, c.AccountTitle })
                    .ToListAsync(cancellationToken);

            var itemCodes = lines.Select(l => l.ItemCode)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct()
                .ToList();

            var itemNames = itemCodes.Count == 0 || !_catalog.Has(companyId)
                ? []
                : await _catalog.Set<WmsItemDescription>(companyId)
                    .Where(d => d.CompanyId == companyId && d.LangCode == Lang && itemCodes.Contains(d.ItemCode))
                    .Select(d => new { d.ItemCode, d.ItemDescription })
                    .ToDictionaryAsync(d => d.ItemCode, d => d.ItemDescription, cancellationToken);

            var colorCodes = lines.Select(l => l.ColorCode)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct()
                .ToList();

            var colorNames = colorCodes.Count == 0 || !_catalog.Has(companyId)
                ? []
                : await _catalog.Set<WmsColorDesc>(companyId)
                    .Where(d => d.CompanyId == companyId && d.LangCode == Lang && colorCodes.Contains(d.ColorCode))
                    .Select(d => new { d.ColorCode, d.ColorDescription })
                    .ToDictionaryAsync(d => d.ColorCode, d => d.ColorDescription, cancellationToken);

            return claims.Select(c =>
            {
                var cargoExtension = cargoExtensions.FirstOrDefault(e => e.Id == c.CargoExtensionId);
                var cargoAccount = cargoAccounts.FirstOrDefault(a => a.CargoExtensionId == c.CargoExtensionId);

                return new WmsReturnClaimDetailResponse(
                    c.Id,
                    c.ClaimNumber,
                    c.ClaimDate,
                    c.OrderNumber,
                    c.ExtensionCode,
                    c.SyncSource,
                    c.StatusCode,
                    statusNames.GetValueOrDefault(c.StatusCode),
                    c.ReturnReasonCode,
                    c.ReturnReasonCode is null ? null : reasonNames.GetValueOrDefault(c.ReturnReasonCode),
                    c.AfterReturnActionCode,
                    c.AfterReturnActionCode is null ? null : actionNames.GetValueOrDefault(c.AfterReturnActionCode),
                    c.CustomerNote,
                    c.Iban,
                    c.IbanAccountDescription,
                    c.CustomerDescription,
                    c.CargoExtensionId,
                    cargoExtension?.Code,
                    cargoExtension?.Name,
                    cargoAccount?.CustomerNo,
                    cargoAccount?.AccountTitle,
                    c.CargoReferenceId,
                    c.CargoTrackingNumber,
                    c.ReceivedDate,
                    c.Note,
                    c.CreatedDate,
                    c.UpdatedDate,
                    lines.Where(l => l.ClaimHeaderId == c.Id)
                        .Select(l => new WmsReturnClaimDetailLineResponse(
                            l.Id,
                            l.SortOrder,
                            l.ExternalClaimLineId,
                            l.ItemCode,
                            l.ItemCode is null ? null : itemNames.GetValueOrDefault(l.ItemCode),
                            l.ColorCode,
                            l.ColorCode is null ? null : colorNames.GetValueOrDefault(l.ColorCode),
                            l.ItemDim1Code,
                            l.Barcode,
                            l.SourceImageUrl,
                            l.Quantity,
                            l.ReturnReasonCode,
                            l.ReturnReasonCode is null ? null : reasonNames.GetValueOrDefault(l.ReturnReasonCode),
                            l.ExchangeVariantDescription))
                        .ToList(),
                    c.ExchangeOrderNumber,
                    c.GiftVoucherDate);
            }).ToList();
        }

        /// <summary>
        /// İade talebini onaylar: durum 4 (Kabul) olur ve müşteriye bilgilendirme SMS'i gönderilir.
        /// </summary>
        public Task<WmsReturnClaimDecisionResponse> ApproveAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimDecisionRequest request,
            CancellationToken cancellationToken = default)
            => DecideAsync(companyId, claimNumber, request, AcceptedStatusCode, WmsReturnClaimSmsType.Approved, cancellationToken);

        /// <summary>
        /// İade talebini reddeder: durum 5 (Red) olur ve müşteriye bilgilendirme SMS'i gönderilir.
        /// </summary>
        public Task<WmsReturnClaimDecisionResponse> RejectAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimDecisionRequest request,
            CancellationToken cancellationToken = default)
            => DecideAsync(companyId, claimNumber, request, RejectedStatusCode, WmsReturnClaimSmsType.Rejected, cancellationToken);

        /// <summary>
        /// Onay ve ret aynı akıştır: talep bulunur, durumu yazılır, sonra müşteriye SMS gönderilir.
        /// SMS metni şirket ayarındaki şablondan üretilir. Karar kaydedildikten sonra SMS gönderilir;
        /// gönderim başarısız olursa karar geri alınmaz, sonuç modelinde sebebiyle birlikte döner.
        /// </summary>
        private async Task<WmsReturnClaimDecisionResponse> DecideAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimDecisionRequest request,
            byte statusCode,
            WmsReturnClaimSmsType smsType,
            CancellationToken cancellationToken,
            string? approvalRuleName = null)
        {
            var claim = await _context.FindReturnClaimAsync(companyId, claimNumber, cancellationToken);

            if (claim.StatusCode == CancelledStatusCode)
                throw WmsErrors.ReturnClaimCancelled;

            if (claim.StatusCode is AcceptedStatusCode or RejectedStatusCode)
                throw WmsErrors.ReturnClaimAlreadyDecided;

            var now = DateTime.UtcNow;
            claim.StatusCode = statusCode;
            claim.Note = string.IsNullOrWhiteSpace(request?.Note) ? claim.Note : request.Note.Trim();
            claim.DecidedDate = now;
            claim.ApprovalRuleName = approvalRuleName;
            claim.UpdatedDate = now;

            await _context.SaveChangesAsync(cancellationToken);

            var statusName = await _context.Set<WmsReturnClaimStatus>().AsNoTracking()
                .Where(s => s.StatusCode == statusCode)
                .Select(s => s.StatusDescription)
                .FirstOrDefaultAsync(cancellationToken);

            string? maskedPhone = null;
            string? smsError = null;
            var isSmsSent = false;

            // Şirket bu SMS'i Ayarlar'dan, personel de yalnız bu karar için kapatabilir; kapalıysa şablon da hazırlanmaz,
            // sağlayıcıya gidilmez.
            var isSmsDisabled = !await _context.IsReturnClaimSmsEnabledAsync(companyId, smsType, cancellationToken);
            if (!isSmsDisabled && (request?.IsSendSms ?? true))
            {
                var message = await BuildClaimSmsMessageAsync(
                    companyId, claim.ClaimNumber, claim.OrderNumber, claim.Note, claim.CargoReferenceId, smsType, cancellationToken);
                var smsProviderCode = await _context.ResolveOrderTrackingSettingAsync(companyId, WmsOrderTrackingSettingKeys.SmsExtensionCode, cancellationToken);

                try
                {
                    // Müşterinin telefonu siparişten okunur; siparişin sağlayıcısı belgenin kodundan çözülür.
                    var extensionId = await _context.ResolveExtensionIdAsync(claim.ExtensionCode, cancellationToken);

                    maskedPhone = await _orderTrackingService.SendOrderSmsAsync(
                        companyId, extensionId, claim.OrderNumber, message, smsProviderCode, cancellationToken);

                    isSmsSent = true;
                }
                catch (AppException ex)
                {
                    // Karar şirketin kaydıdır; müşteriye ulaşamamak kararı geçersiz kılmaz, sebebi yanıtta döner.
                    smsError = ex.Message;
                }
            }

            // Karar yazıldı; personel sayfayı kapatsa da sitedeki siparişin durumu değişir.
            var orderStatusError = await TryMarkOrderDecidedAsync(companyId, claim, CancellationToken.None);

            return new WmsReturnClaimDecisionResponse(
                claim.Id,
                claim.ClaimNumber,
                claim.OrderNumber,
                claim.StatusCode,
                statusName,
                claim.Note,
                now,
                isSmsSent,
                maskedPhone,
                smsError,
                orderStatusError,
                isSmsDisabled);
        }

        /// <summary>
        /// İade talebini iptal eder (durum 9). Açık kargo gönderisi önce firmada iptal edilir; firma
        /// iptali başaramazsa talep yine iptal edilir, gönderi açık kalır ve sebep yanıtta döner.
        /// </summary>
        public async Task<WmsReturnClaimCancelResponse> CancelAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimCancelRequest request,
            CancellationToken cancellationToken = default)
        {
            var claim = await _context.FindReturnClaimAsync(companyId, claimNumber, cancellationToken);
            var isAlreadyCancelled = claim.StatusCode == CancelledStatusCode;
            var hasOpenCargo = await HasOpenCargoAsync(claim.Id, cancellationToken);

            // Zaten iptal edilmiş talepte yapılacak tek iş, önceki iptalde firmada kapanamayan gönderidir.
            if (isAlreadyCancelled && !hasOpenCargo)
                throw WmsErrors.ReturnClaimAlreadyCancelled;

            string? cargoError = null;
            if (hasOpenCargo)
            {
                try
                {
                    // Gönderi servisi talebin referans ve takip numarasını da düşürür.
                    var extensionId = await _context.ResolveExtensionIdAsync(claim.ExtensionCode, cancellationToken);
                    await _returnClaimCargoService.CancelAsync(
                        companyId, extensionId, claim.OrderNumber, claim.ClaimNumber, cancellationToken);

                    hasOpenCargo = false;
                }
                catch (Exception ex)
                {
                    // Talebi iptal etmek şirketin kararıdır; firmaya ulaşılamaması kararı engellemez.
                    cargoError = ex.Message;
                }
            }

            var now = DateTime.UtcNow;
            if (!isAlreadyCancelled)
            {
                claim.StatusCode = CancelledStatusCode;
                claim.Note = string.IsNullOrWhiteSpace(request?.Note) ? claim.Note : request.Note.Trim();
                claim.UpdatedDate = now;

                await _context.SaveChangesAsync(cancellationToken);

                await TryRestoreOrderStatusAsync(
                    companyId, claim.ExtensionCode, claim.OrderNumber, claim.ClaimNumber, CancellationToken.None);
            }

            var statusName = await _context.Set<WmsReturnClaimStatus>().AsNoTracking()
                .Where(s => s.StatusCode == CancelledStatusCode)
                .Select(s => s.StatusDescription)
                .FirstOrDefaultAsync(cancellationToken);

            return new WmsReturnClaimCancelResponse(
                claim.Id,
                claim.ClaimNumber,
                claim.OrderNumber,
                claim.StatusCode,
                statusName,
                claim.Note,
                isAlreadyCancelled ? claim.UpdatedDate : now,
                hasOpenCargo,
                cargoError);
        }

        /// <summary>
        /// İade talebini kalıcı olarak siler. Satırlar (<c>FK_WmsReturnClaimLines_Headers</c>), gönderi
        /// kayıtları (<c>FK_WmsReturnClaimCargos_Claims</c>) ve fotoğraf kayıtları (<c>FK_WmsReturnClaimPhotos_Claims</c>)
        /// veritabanında <c>ON DELETE CASCADE</c> ile belgeyle birlikte silinir; fotoğraf dosyaları ayrıca silinir.
        /// </summary>
        public async Task DeleteAsync(
            Guid companyId,
            string claimNumber,
            CancellationToken cancellationToken = default)
        {
            var claim = await _context.FindReturnClaimAsync(companyId, claimNumber, cancellationToken);

            if (await HasOpenCargoAsync(claim.Id, cancellationToken))
                throw WmsErrors.ReturnClaimHasOpenCargo;

            var photoFileIds = await _photoService.GetFileIdsAsync(claim.Id, cancellationToken);

            _context.Set<WmsReturnClaim>().Remove(claim);
            await _context.SaveChangesAsync(cancellationToken);

            await _photoService.DeleteFilesAsync(photoFileIds, CancellationToken.None);

            await TryRestoreOrderStatusAsync(
                companyId, claim.ExtensionCode, claim.OrderNumber, claim.ClaimNumber, CancellationToken.None);
        }

        /// <summary>Talebin firmada açık (iptal edilmemiş) bir kargo gönderisi var mı?</summary>
        private Task<bool> HasOpenCargoAsync(Guid claimId, CancellationToken cancellationToken) =>
            _context.Set<WmsReturnClaimCargo>().AsNoTracking()
                .AnyAsync(c => c.ReturnClaimId == claimId && !c.IsCancelled, cancellationToken);

        /// <summary>
        /// SMS metni şirket ayarındaki şablondan üretilir; şablonda {claimNumber}, {orderNumber},
        /// {brandName}, {note} ve {cargoCode} (iade kargo kodu; gönderi açılmadıysa boş) yer tutucuları desteklenir.
        /// Ayar boşsa koddaki varsayılan kullanılır.
        /// </summary>
        private async Task<string> BuildClaimSmsMessageAsync(
            Guid companyId,
            string claimNumber,
            string orderNumber,
            string? note,
            string? cargoCode,
            WmsReturnClaimSmsType smsType,
            CancellationToken cancellationToken)
        {
            var template = await _context.ResolveOrderTrackingSettingAsync(companyId, smsType.TemplateKey, cancellationToken);
            if (string.IsNullOrWhiteSpace(template))
                template = smsType.DefaultTemplate;

            var brandName = await _context.ResolveBrandNameAsync(companyId, cancellationToken);

            return template
                .Replace("{claimNumber}", claimNumber)
                .Replace("{orderNumber}", orderNumber)
                .Replace("{brandName}", brandName)
                .Replace("{note}", note ?? string.Empty)
                .Replace("{cargoCode}", cargoCode ?? string.Empty)
                .Trim();
        }

        /// <summary>İade paketinin gönderilebileceği kargo şirketleri; kod ve ad extension tanımından okunur.</summary>
        public async Task<List<WmsCargoCompanyResponse>> GetCargoCompaniesAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            var extensions = _context.Set<ExtensionRef>().AsNoTracking();

            return await _context.Set<WmsReturnClaimCargoCompany>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.IsActive)
                .OrderBy(c => c.SortOrder).ThenBy(c => c.CargoExtensionId)
                .Select(c => new WmsCargoCompanyResponse(
                    c.CargoExtensionId,
                    extensions.Where(e => e.Id == c.CargoExtensionId).Select(e => e.Code).FirstOrDefault() ?? string.Empty,
                    extensions.Where(e => e.Id == c.CargoExtensionId).Select(e => e.Name).FirstOrDefault() ?? string.Empty,
                    c.CustomerNo,
                    c.AccountTitle))
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Satırların ürün kodlarını çözer. Kod sitenin birleşik tedarikçi kodu olarak gelebilir
        /// (<c>NEBIMV3|EH-6023|017|M</c>): ürün, renk ve beden kodu bundan ayrıştırılır. Barkod verilmişse
        /// WMS kataloğundaki kodlar esas alınır (ürün aktarılmışsa katalog kodu daha güvenilirdir);
        /// katalogda yoksa sitenin kodu olduğu gibi yazılır.
        /// </summary>
        private async Task<Dictionary<CreateWmsReturnClaimLineRequest, CatalogCodes>> ResolveCatalogCodesAsync(
            Guid companyId,
            List<CreateWmsReturnClaimLineRequest> items,
            CancellationToken cancellationToken)
        {
            var barcodes = items.Select(i => i.Barcode).Where(b => !string.IsNullOrWhiteSpace(b)).Distinct().ToList();

            var barcodeMatches = barcodes.Count == 0 || !_catalog.Has(companyId)
                ? []
                : await _catalog.Set<WmsItemBarcode>(companyId)
                    .Where(b => b.CompanyId == companyId && barcodes.Contains(b.Barcode))
                    .Select(b => new { b.Barcode, b.ItemCode, b.ColorCode, b.ItemDim1Code })
                    .ToListAsync(cancellationToken);

            var resolved = new Dictionary<CreateWmsReturnClaimLineRequest, CatalogCodes>();

            foreach (var item in items)
            {
                var match = string.IsNullOrWhiteSpace(item.Barcode)
                    ? null
                    : barcodeMatches.FirstOrDefault(b => b.Barcode == item.Barcode);

                var (parsedItemCode, parsedColorCode, parsedDim1Code) = SupplierItemCodeParser.Parse(item.ItemCode);

                resolved[item] = new CatalogCodes(
                    match?.ItemCode ?? parsedItemCode,
                    // İstekte renk/beden açıkça verilmişse kullanıcının seçimi tedarikçi kodunu ezer.
                    match?.ColorCode ?? Clean(item.ColorCode) ?? parsedColorCode,
                    match?.ItemDim1Code ?? Clean(item.ItemDim1Code) ?? parsedDim1Code);
            }

            return resolved;
        }

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string? Truncate(string? value, int maxLength) =>
            Clean(value) is { } text ? text.Length <= maxLength ? text : text[..maxLength] : null;

        /// <summary>
        /// Belge numarası: <c>1-RC-{sıra}</c>. Sayaç şirketin <c>WmsReturnClaimSequences</c> satırıdır ve
        /// <c>UPDLOCK, HOLDLOCK</c> ile okunur: aynı şirketin eşzamanlı talepleri sırayla numara alır (kilit talebin
        /// transaction'ı bitene kadar sürer). Satır yoksa açılır. Sıradaki numara zaten kullanılmışsa (ilk kullanım, eski
        /// sayaçtan geçiş) şirketin en büyük talep numarasından devam edilir; numara çakışıp talep açılışı kilitlenmez.
        /// </summary>
        private async Task<string> NextClaimNumberAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var sequences = _context.Set<WmsReturnClaimSequence>();
            var tableName = sequences.EntityType.GetTableName();
            var sequence = await sequences
                .FromSqlRaw($"SELECT * FROM dbo.[{tableName}] WITH (UPDLOCK, HOLDLOCK) WHERE CompanyId = {{0}}", companyId)
                .FirstOrDefaultAsync(cancellationToken);

            var now = DateTime.UtcNow;
            if (sequence is null)
            {
                var systemUserId = await _systemUserProvider.ResolveAsync(null, cancellationToken);
                sequence = new WmsReturnClaimSequence
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    LastNumber = 0,
                    CreatedDate = now,
                    UpdatedDate = now,
                    // Belgeyi müşteri açar; sayaç satırının audit kullanıcısı sistem kullanıcısıdır.
                    CreatedUserId = systemUserId,
                    LastUpdatedUserId = systemUserId
                };

                await sequences.AddAsync(sequence, cancellationToken);
            }

            var next = sequence.LastNumber + 1;
            var candidate = FormatClaimNumber(next);
            if (await _context.Set<WmsReturnClaim>().AnyAsync(
                    c => c.CompanyId == companyId && c.ClaimNumber == candidate, cancellationToken))
                next = await LastClaimNumberAsync(companyId, cancellationToken) + 1;

            sequence.LastNumber = next;
            sequence.UpdatedDate = now;

            return FormatClaimNumber(next);
        }

        private static string FormatClaimNumber(long number) => $"1-{SequenceCode}-{number}";

        /// <summary>Şirketin en büyük <c>1-RC-{sıra}</c> numarasındaki sıra; talep yoksa 0.</summary>
        private async Task<long> LastClaimNumberAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var prefix = $"1-{SequenceCode}-";

            // Aynı önekli numaralarda uzun olan büyüktür; eşit uzunlukta metin sırası sayı sırasıdır.
            var last = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.ClaimNumber.StartsWith(prefix))
                .OrderByDescending(c => c.ClaimNumber.Length)
                .ThenByDescending(c => c.ClaimNumber)
                .Select(c => c.ClaimNumber)
                .FirstOrDefaultAsync(cancellationToken);

            return last is not null
                   && long.TryParse(last.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : 0;
        }

        /// <summary>
        /// Seçilen kargo şirketini çözer; extension verilmezse sıradaki ilk aktif şirket kullanılır.
        /// </summary>
        private async Task<CargoCompany?> ResolveCargoCompanyAsync(
            Guid companyId,
            Guid? cargoExtensionId,
            CancellationToken cancellationToken)
        {
            var query = _context.Set<WmsReturnClaimCargoCompany>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.IsActive);

            if (cargoExtensionId.HasValue)
                query = query.Where(c => c.CargoExtensionId == cargoExtensionId.Value);

            var entity = await query
                .OrderBy(c => c.SortOrder).ThenBy(c => c.CargoExtensionId)
                .FirstOrDefaultAsync(cancellationToken);

            if (entity is null)
                return cargoExtensionId.HasValue ? throw WmsErrors.ReturnClaimCargoCompanyNotFound : null;

            var extension = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == entity.CargoExtensionId)
                .Select(e => new { e.Code, e.Name })
                .FirstOrDefaultAsync(cancellationToken);

            return new CargoCompany(
                entity.CargoExtensionId,
                extension?.Code ?? string.Empty,
                extension?.Name ?? string.Empty,
                entity.CustomerNo,
                entity.AccountTitle);
        }

        /// <summary>Talebin geçerlilik süresi şirket ayarından okunur; tanım yoksa 15 gün.</summary>
        private async Task<int> ResolveValidDayLimitAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var raw = await _context.ResolveOrderTrackingSettingAsync(
                companyId, WmsOrderTrackingSettingKeys.ReturnClaimValidDayLimit, cancellationToken);

            return int.TryParse(raw, out var days) && days > 0 ? days : DefaultValidDayLimit;
        }

        /// <summary>
        /// İade tutarının nereye döneceğini siparişin ödeme tipine göre doğrular ve belgeye yazılacak
        /// hesap bilgisini döner. Kartla (online) ödenmeyen siparişte (havale, kapıda ödeme nakit / kart,
        /// ödeme tipi bilinmeyen) para iadesi yalnızca banka hesabına yapılabilir; şirketin açtığı değişim ve hediye çeki
        /// para iadesi olmadığı için her siparişte seçilebilir. Hesaba iadede panel tutarı
        /// bu bilgiyle gönderdiği için geçerli IBAN ve hesap sahibi zorunludur.
        /// IBAN boşluksuz ve büyük harfle saklanır.
        /// </summary>
        private static (string? Iban, string? AccountName) ResolveRefundAccount(
            string? paymentTypeCode,
            CreateWmsReturnClaimRequest request,
            bool isAvailableForAllPayments)
        {
            var isCardPayment = paymentTypeCode == OrderTrackingPaymentTypeCodes.CreditCard;
            var isBankRefund = IsAction(request, BankRefundActionCode);

            if (!isCardPayment && !isBankRefund && !isAvailableForAllPayments)
                throw WmsErrors.ReturnClaimCardRefundNotAllowed;

            var iban = string.Concat((request.Iban ?? string.Empty).Where(c => !char.IsWhiteSpace(c)))
                .ToUpperInvariant();
            var accountName = request.IbanAccountDescription?.Trim();

            if (isBankRefund && (!IsValidIban(iban) || string.IsNullOrEmpty(accountName)))
                throw WmsErrors.ReturnClaimIbanRequired;

            return (
                iban.Length > 0 ? iban : null,
                string.IsNullOrEmpty(accountName) ? null : accountName);
        }

        private static bool IsValidIban(string iban) =>
            IbanPattern.IsMatch(iban) && (!iban.StartsWith("TR", StringComparison.Ordinal) || iban.Length == 26);

        /// <summary>
        /// İstek satırlarını sipariş satırlarına bağlar: <c>ExternalClaimLineId</c> siparişteki satırın
        /// kimliği olmalıdır. Ürün kodu, barkod ve görsel istekten değil sipariş satırından yazılır; böylece
        /// istek gövdesi değiştirilerek siparişte olmayan bir ürün iade edilemez.
        /// </summary>
        private static List<ClaimLine> BindOrderLines(
            List<CreateWmsReturnClaimLineRequest> items,
            List<OrderTrackingItemResponse> orderItems)
        {
            var orderItemsById = orderItems
                .GroupBy(i => i.LineId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            return items.Select(item =>
            {
                var lineId = item.ExternalClaimLineId?.Trim();
                if (string.IsNullOrEmpty(lineId) || !orderItemsById.TryGetValue(lineId, out var orderItem))
                    throw WmsErrors.ReturnClaimLineNotInOrder;

                return new ClaimLine(orderItem, item with
                {
                    ExternalClaimLineId = orderItem.LineId,
                    ItemCode = orderItem.StockCode,
                    Barcode = orderItem.Barcode,
                    SourceImageUrl = orderItem.ImageUrl
                });
            }).ToList();
        }

        /// <summary>
        /// İstenen adet satırın kalan iade adedini aşamaz. Aynı satır istekte birden çok kez gelebilir
        /// (ör. 2 adetlik satırın her adedi farklı sebeple), bu yüzden adet satır bazında toplanır.
        /// Siparişte kalan adet hiç yoksa tüm ürünler talep edilmiştir.
        /// </summary>
        private static void EnsureReturnable(
            List<ClaimLine> claimLines,
            IReadOnlyDictionary<string, int> returnableQuantities)
        {
            if (returnableQuantities.Values.All(quantity => quantity <= 0))
                throw WmsErrors.ReturnClaimAllItemsClaimed;

            foreach (var group in claimLines.GroupBy(l => l.OrderItem.LineId))
            {
                var returnable = returnableQuantities.GetValueOrDefault(group.Key);
                if (group.Sum(l => l.Request.Quantity) > returnable)
                    throw WmsErrors.ReturnClaimQuantityExceeded(group.First().OrderItem.ProductName, returnable);
            }
        }

        /// <summary>
        /// Kalan adet hesabının girdisi: satırın iade edilebilecek en fazla adedi, sipariş takip servisinin
        /// döndüğü kalan adet ile talep edilmiş adedin toplamıdır (sağlayıcıda iptal / iade edilmiş satırda 0).
        /// </summary>
        private static OrderReturnLineReference ToLineReference(OrderTrackingItemResponse item) =>
            new(item.LineId, item.Barcode, Math.Max(0, item.ReturnableQuantity + item.ClaimedQuantity));

        /// <summary>
        /// Aynı siparişe eşzamanlı açılan talepleri sıraya sokar: kalan adet kilit altında okunup yazılır,
        /// böylece iki istek aynı adedi birlikte talep edemez. Kilit transaction'a bağlıdır (commit ya da
        /// geri almayla bırakılır). Süre dolarsa (ya da kilit kilitlenmeye düşerse) müşteriye tekrar
        /// denemesi söylenir; THROW numarası <see cref="OrderLockFailedErrorNumber"/> ile aynıdır.
        /// </summary>
        private async Task AcquireOrderLockAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            CancellationToken cancellationToken)
        {
            var resource = $"WmsReturnClaim:{companyId:N}:{extensionCode}:{orderNumber}";

            try
            {
                await _context.Database.ExecuteSqlInterpolatedAsync($"""
                    DECLARE @result INT;
                    EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {OrderLockTimeoutMilliseconds};
                    IF @result < 0 THROW 50001, N'Iade talebi siparis kilidi alinamadi.', 1;
                    """, cancellationToken);
            }
            catch (SqlException ex) when (ex.Number == OrderLockFailedErrorNumber)
            {
                throw WmsErrors.ReturnClaimOrderBusy;
            }
        }

        /// <summary>Sipariş satırına bağlanmış talep satırı: siparişteki satır + belgeye yazılacak istek.</summary>
        private sealed record ClaimLine(
            OrderTrackingItemResponse OrderItem,
            CreateWmsReturnClaimLineRequest Request);

        /// <summary>Yazılmaya hazır talep satırı: kimliği, değişimde yerine istenen ürün ve fotoğrafları.</summary>
        private sealed record NewClaimLine(
            Guid Id,
            ClaimLine Line,
            WmsExchangeSelection? Exchange,
            IReadOnlyList<byte[]> Photos);

        /// <summary>Talebi kendiliğinden onaylayan kural ve kararın sonucu.</summary>
        private sealed record RuleApproval(string RuleName, WmsReturnClaimDecisionResponse Decision);

        /// <summary>Satırın WMS kataloğuyla eşlenmiş kodları; eşleşmeyen alan boştur.</summary>
        private sealed record CatalogCodes(
            string? ItemCode,
            string? ColorCode,
            string? ItemDim1Code);

        private sealed record CargoCompany(
            Guid CargoExtensionId,
            string Code,
            string Name,
            string? CustomerNo,
            string? AccountTitle);
    }
}
