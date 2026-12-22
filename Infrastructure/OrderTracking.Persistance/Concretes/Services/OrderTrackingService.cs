#nullable enable
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.Company;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Extension.Application.DTOs.Verification;
using Extension.Application.Services;
using Extension.Application.Services.Cargo;
using Extension.Application.Services.Sms;
using Microsoft.Extensions.Caching.Memory;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;

namespace OrderTracking.Persistance.Concretes.Services
{
    /// <summary>
    /// Sipariş takip ekranının veri kaynağı. Sipariş extension'ın sağlayıcısından
    /// (<see cref="IOrderTrackingOrderReader"/> → Ticimax, ikas ...) sağlayıcıdan bağımsız modelle okunur;
    /// iade kuralları, maskeleme ve SMS akışı burada, sağlayıcıya özgü eşleme sağlayıcı sınıflarındadır.
    /// </summary>
    public class OrderTrackingService : IOrderTrackingService
    {
        /// <summary>Şirket ayarı tanımlı değilse sipariş tarihinden itibaren iade talebi süresi (gün).</summary>
        private const int DefaultReturnClaimRequestDayLimit = 30;

        /// <summary>Telefonla doğrulamada karşılaştırılan hane sayısı: alan kodlu numara (5xx xxx xx xx), ülke kodu ve baştaki 0 sayılmaz.</summary>
        private const int PhoneCompareDigits = 10;

        /// <summary>
        /// Aynı siparişe bu kadar yanlış numara girilince telefonla doğrulama <see cref="PhoneAttemptWindow"/> boyunca kapanır.
        /// Ekranda numaranın son dört hanesi görünebildiği için sınır olmadan kalan haneler denenebilirdi. SMS kodu çalışmaya devam eder.
        /// </summary>
        private const int PhoneAttemptLimit = 5;

        private static readonly TimeSpan PhoneAttemptWindow = TimeSpan.FromMinutes(15);

        /// <summary>
        /// Aynı siparişe bu kadar yanlış SMS kodu girilince kodla doğrulama <see cref="PhoneAttemptWindow"/> boyunca kapanır.
        /// Kod 6 hanelidir; sınır olmadan süresi içinde farklı IP'lerden denenebilirdi.
        /// </summary>
        private const int CodeAttemptLimit = 5;

        /// <summary>Şirket internetten iade talebi almıyorsa müşteriye gösterilen gerekçe.</summary>
        private const string ReturnRequestDisabledReason =
            "Bu mağaza internetten iade talebi almıyor. İade için mağazayla iletişime geçebilirsiniz.";

        /// <summary>Siparişteki bütün ürünler şirketin iade edilemeyen ürünleri arasındaysa müşteriye gösterilen gerekçe.</summary>
        private const string AllItemsExcludedReason =
            "Siparişinizdeki ürünler iade edilemeyen ürünlerden olduğu için iade talebi oluşturulamaz.";

        private readonly IOrderTrackingOrderReader _orderReader;
        private readonly IVerificationCodeService _verificationCodeService;
        private readonly ISmsSenderService _smsSenderService;
        private readonly ICompanySettingService _companySettingService;
        private readonly ICargoSenderService _cargoSenderService;
        private readonly IOrderReturnClaimQuantityService _returnClaimQuantityService;
        private readonly IWmsReturnClaimExcludedProductService _excludedProductService;
        private readonly IMemoryCache _cache;

        public OrderTrackingService(
            IOrderTrackingOrderReader orderReader,
            IVerificationCodeService verificationCodeService,
            ISmsSenderService smsSenderService,
            ICompanySettingService companySettingService,
            ICargoSenderService cargoSenderService,
            IOrderReturnClaimQuantityService returnClaimQuantityService,
            IWmsReturnClaimExcludedProductService excludedProductService,
            IMemoryCache cache)
        {
            _orderReader = orderReader;
            _verificationCodeService = verificationCodeService;
            _smsSenderService = smsSenderService;
            _companySettingService = companySettingService;
            _cargoSenderService = cargoSenderService;
            _returnClaimQuantityService = returnClaimQuantityService;
            _excludedProductService = excludedProductService;
            _cache = cache;
        }

        /// <summary>
        /// Sipariş sorgulama: siparişin özetini döner (ürünler ve tutarlar detay ucundadır).
        /// </summary>
        public async Task<OrderTrackingSummaryResponse> GetOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);
            var returnEligibility = await ResolveReturnEligibilityAsync(companyId, extensionId, order, cancellationToken);

            return MapToSummary(order, returnEligibility);
        }

        /// <summary>
        /// Sipariş detayı: siparişin tüm bilgilerini döner.
        /// </summary>
        public async Task<OrderTrackingDetailResponse> GetOrderDetailAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);
            var returnEligibility = await ResolveReturnEligibilityAsync(companyId, extensionId, order, cancellationToken);

            return MapToDetail(order, returnEligibility);
        }

        /// <summary>
        /// Belgeye yazılacak müşteri adı: sağlayıcıdaki üye adı, yoksa teslimat adresindeki alıcı adı.
        /// Müşteriye dönen yanıtlardaki maskeleme burada uygulanmaz.
        /// </summary>
        public async Task<string?> GetOrderCustomerNameAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);
            return order.CustomerName ?? order.DeliveryAddress?.RecipientName;
        }

        /// <summary>
        /// İade gönderisinde paketi veren taraf siparişin müşterisidir (<see cref="OrderTrackingContactMapper"/>).
        /// Maskeleme yok.
        /// </summary>
        public async Task<OrderTrackingCustomerContactResponse> GetOrderCustomerContactAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);
            return OrderTrackingContactMapper.ToContact(order);
        }

        /// <summary>
        /// Sipariş numarası için doğrulama kodu üretir. Sipariş sağlayıcıda yoksa kod üretilmez,
        /// böylece geçersiz numaralarla kod üretilemez.
        /// </summary>
        public async Task<OrderTrackingVerificationResponse> SendVerificationCodeAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string? smsProviderCode = null,
            CancellationToken cancellationToken = default)
        {
            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);
            var normalizedOrderNumber = orderNumber.Trim();

            var phone = order.DeliveryAddress?.Phone;
            if (string.IsNullOrWhiteSpace(phone))
                throw AppErrors.OrderTrackingPhoneNotFound;

            var code = await _verificationCodeService.CreateAsync(
                new CreateVerificationCodeRequest(companyId, extensionId, normalizedOrderNumber));

            var smsResult = await _smsSenderService.SendSmsAsync(companyId, AppCodes.OrderTracking, phone, BuildSmsMessage(code.Key), smsProviderCode, cancellationToken);
            if (!smsResult.IsSuccess)
                throw AppErrors.OrderTrackingSmsFailed(smsResult.ErrorMessage);

            // Kod yalnızca müşteriye ulaştıktan sonra doğrulanabilir hale gelir.
            var activated = await _verificationCodeService.ActivateAsync(code.Id);

            return new OrderTrackingVerificationResponse(
                normalizedOrderNumber,
                MaskPhone(phone),
                activated.ExpireDate,
                activated.RemainingSeconds);
        }

        /// <summary>
        /// Siparişin teslimat telefonuna serbest metin SMS gönderir; doğrulama kodu akışıyla aynı
        /// telefon kaynağını ve sağlayıcı seçimini kullanır.
        /// </summary>
        public async Task<string> SendOrderSmsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string message,
            string? smsProviderCode = null,
            CancellationToken cancellationToken = default)
        {
            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);

            var phone = order.DeliveryAddress?.Phone;
            if (string.IsNullOrWhiteSpace(phone))
                throw AppErrors.OrderTrackingPhoneNotFound;

            var smsResult = await _smsSenderService.SendSmsAsync(companyId, AppCodes.OrderTracking, phone, message, smsProviderCode, cancellationToken);
            if (!smsResult.IsSuccess)
                throw AppErrors.OrderTrackingSmsFailed(smsResult.ErrorMessage);

            return MaskPhone(phone)!;
        }

        /// <summary>
        /// Müşterinin girdiği kodu doğrular; doğruysa siparişin takip bilgisini döner.
        /// </summary>
        public async Task<OrderTrackingDetailResponse> VerifyAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string key,
            CancellationToken cancellationToken = default)
        {
            var attemptKey = $"order-tracking-code:{companyId:N}:{extensionId:N}:{orderNumber.Trim().ToUpperInvariant()}";
            var failedAttempts = _cache.TryGetValue(attemptKey, out int failed) ? failed : 0;
            if (failedAttempts >= CodeAttemptLimit)
                throw AppErrors.OrderTrackingCodeAttemptsExceeded;

            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);

            try
            {
                await _verificationCodeService.VerifyAsync(
                    new VerifyVerificationCodeRequest(companyId, extensionId, orderNumber.Trim(), key));
            }
            catch (AppException ex) when (ex.ErrorCode == AppErrors.VerificationCodeInvalid.ErrorCode)
            {
                failedAttempts++;
                _cache.Set(attemptKey, failedAttempts, PhoneAttemptWindow);
                if (failedAttempts >= CodeAttemptLimit)
                    throw AppErrors.OrderTrackingCodeAttemptsExceeded;
                throw;
            }

            _cache.Remove(attemptKey);
            var returnEligibility = await ResolveReturnEligibilityAsync(companyId, extensionId, order, cancellationToken);

            return MapToDetail(order, returnEligibility);
        }

        /// <summary>
        /// SMS kodu yerine telefonla doğrulama: yazılan numara siparişin teslimat telefonuyla (doğrulama SMS'inin gittiği numara)
        /// son 10 hanesinden karşılaştırılır; "0532…", "+90 532…" ve "532…" aynı numaradır. Yanlış numaralar sipariş başına
        /// sayılır (sunucu belleğinde); sınır dolunca sayaç süresi bitene kadar numara karşılaştırılmaz.
        /// </summary>
        public async Task<OrderTrackingDetailResponse> VerifyByPhoneAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string phone,
            CancellationToken cancellationToken = default)
        {
            var entered = PhoneDigits(phone);
            if (entered.Length < PhoneCompareDigits)
                throw AppErrors.OrderTrackingPhoneInvalid;

            var attemptKey = $"order-tracking-phone:{companyId:N}:{extensionId:N}:{orderNumber.Trim().ToUpperInvariant()}";
            var failedAttempts = _cache.TryGetValue(attemptKey, out int failed) ? failed : 0;
            if (failedAttempts >= PhoneAttemptLimit)
                throw AppErrors.OrderTrackingPhoneAttemptsExceeded;

            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);

            var orderPhone = PhoneDigits(order.DeliveryAddress?.Phone);
            if (orderPhone.Length == 0)
                throw AppErrors.OrderTrackingPhoneNotFound;

            if (!string.Equals(PhoneTail(entered), PhoneTail(orderPhone), StringComparison.Ordinal))
            {
                failedAttempts++;
                _cache.Set(attemptKey, failedAttempts, PhoneAttemptWindow);
                throw failedAttempts >= PhoneAttemptLimit
                    ? AppErrors.OrderTrackingPhoneAttemptsExceeded
                    : AppErrors.OrderTrackingPhoneMismatch;
            }

            _cache.Remove(attemptKey);
            var returnEligibility = await ResolveReturnEligibilityAsync(companyId, extensionId, order, cancellationToken);

            return MapToDetail(order, returnEligibility);
        }

        private static string PhoneDigits(string? phone) =>
            new((phone ?? string.Empty).Where(char.IsDigit).ToArray());

        private static string PhoneTail(string digits) =>
            digits.Length > PhoneCompareDigits ? digits[^PhoneCompareDigits..] : digits;

        /// <summary>
        /// İade gönderisinin hareketleri: gönderi firmaya giden referans numarasıyla sorgulanır; müşteriye
        /// gösterilen numara da paketi şubeye teslim ederken kullandığı bu referanstır. Firmanın hareket
        /// sorgusu yoksa (ya da referans boşsa) boş liste döner; sorgu hata verirse (hata kargo servisinde
        /// loglanır) ekran bozulmasın diye istisna yutulur. Ekran müşteriye açık olduğu için teslim alan
        /// kişinin adı maskelenir.
        /// </summary>
        public async Task<OrderTrackingCargoTrackResponse> GetReturnCargoTrackingAsync(
            Guid companyId,
            string claimNumber,
            string? cargoProviderCode,
            string? cargoCompanyName,
            string referenceNumber,
            CancellationToken cancellationToken = default)
        {
            var normalizedClaimNumber = Trim(claimNumber);
            var companyName = Trim(cargoCompanyName);
            var reference = Trim(referenceNumber);

            if (reference is null || !_cargoSenderService.SupportsTracking(cargoProviderCode))
                return new(normalizedClaimNumber, companyName, reference, false, false, []);

            try
            {
                var movements = await _cargoSenderService.GetShipmentMovementsAsync(
                    companyId, cargoProviderCode!, reference, cancellationToken);

                return new(
                    normalizedClaimNumber,
                    companyName,
                    reference,
                    true,
                    false,
                    movements.Select(m => m with { DeliveredTo = MaskCustomerName(m.DeliveredTo) }).ToList());
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                return new(normalizedClaimNumber, companyName, reference, true, true, []);
            }
        }

        /// <summary>Sorgulama satırı: ekrandaki tabloda görünen alanlar.</summary>
        private static OrderTrackingSummaryResponse MapToSummary(
            OrderTrackingProviderOrder order,
            ReturnEligibility returnEligibility) =>
            new(
                order.OrderNumber,
                MaskCustomerName(order.CustomerName),
                order.OrderDate,
                order.StatusName,
                order.CargoCompanyName,
                order.CargoTrackingNumber,
                returnEligibility.CanRequestReturn,
                returnEligibility.BlockReasons);

        /// <summary>Detay: özet alanlar + durum kodu, takip bağlantısı, tutarlar, ödeme tipi, adres ve ürünler.</summary>
        private static OrderTrackingDetailResponse MapToDetail(
            OrderTrackingProviderOrder order,
            ReturnEligibility returnEligibility) =>
            new(
                order.OrderNumber,
                MaskCustomerName(order.CustomerName),
                order.OrderDate,
                order.StatusCode,
                order.StatusName,
                order.CargoCompanyName,
                order.CargoTrackingNumber,
                order.CargoTrackingLink,
                order.InvoiceNumber,
                order.InvoiceDate,
                order.InvoiceUrl,
                returnEligibility.CanRequestReturn,
                returnEligibility.BlockReasons,
                order.TotalAmount,
                order.TotalAmountExcludingVat,
                order.TotalVat,
                order.CargoAmount,
                order.Payment?.TypeCode,
                order.Payment?.ProviderTypeCode,
                order.Payment?.Name,
                order.OrderNote,
                MapAddress(order.DeliveryAddress),
                order.Items
                    .Select(item => MapItem(
                        item,
                        returnEligibility.ClaimedQuantities.GetValueOrDefault(item.LineId),
                        !returnEligibility.ExcludedLineIds.Contains(item.LineId)))
                    .ToList(),
                OrderTrackingProgress.From(order));

        /// <summary>Teslimat adresi; açık adres metni taşınmaz, yalnızca il/ilçe/semt döner.</summary>
        private static OrderTrackingAddressResponse? MapAddress(OrderTrackingProviderAddress? address) =>
            address is null
                ? null
                : new OrderTrackingAddressResponse(
                    MaskCustomerName(address.RecipientName),
                    MaskPhone(address.Phone),
                    address.City,
                    address.District,
                    address.Town);

        private static string BuildSmsMessage(string key) =>
            $"Siparis takip dogrulama kodunuz: {key}";

        /// <summary>
        /// İade edilebilir adet hesabının girdisi: satır kimliği, barkod ve iade edilebilecek en fazla adet.
        /// </summary>
        private static List<OrderReturnLineReference> GetReturnLineReferences(OrderTrackingProviderOrder order) =>
            order.Items
                .Select(item => new OrderReturnLineReference(item.LineId, item.Barcode, item.ReturnableBaseQuantity))
                .ToList();

        /// <summary>
        /// Satırın müşteriye gösterilen tutarları KDV dahildir; sağlayıcı birim fiyatı KDV hariç ve birim KDV
        /// olarak verir, satır toplamı adetle çarpılarak bulunur. Yuvarlama en sonda yapılır: yuvarlanmış birim
        /// fiyatı adetle çarpmak satır toplamını kuruş kaydırır. Kalan iade adedi iade edilebilir adetten talep
        /// edilen adet düşülerek bulunur; şirketin iade edilemeyen ürünlerindense kalan adet 0'dır.
        /// </summary>
        private static OrderTrackingItemResponse MapItem(OrderTrackingProviderItem item, int claimedQuantity, bool isReturnable)
        {
            var quantity = item.Quantity;
            var unitPrice = item.UnitPriceExcludingVat + item.UnitVat;

            return new OrderTrackingItemResponse(
                item.LineId,
                item.ProductName,
                item.StockCode,
                item.Barcode,
                quantity,
                RoundAmount(unitPrice),
                RoundAmount(unitPrice * quantity),
                item.VatRate,
                RoundAmount(item.UnitVat * quantity),
                RoundAmount(item.UnitPriceExcludingVat),
                RoundAmount(item.UnitPriceExcludingVat * quantity),
                item.ImageUrl,
                item.StatusCode,
                item.StatusName,
                item.Options,
                claimedQuantity,
                isReturnable ? Math.Max(0, item.ReturnableBaseQuantity - claimedQuantity) : 0,
                isReturnable);
        }

        private static double RoundAmount(double value) =>
            Math.Round(value, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// İade talebi açılabilirliği: sipariş henüz hazırlanmaya başlamamış, iptal ya da iadesi yapılmış
        /// olmamalı; kapıda ödemeli siparişte teslim edilmiş olmalı (tahsilat teslimatta yapıldığı için
        /// teslimattan önce iade edilecek bir ödeme yoktur), şirket teslimat şartını açtıysa
        /// (<c>return_claim_requires_delivery</c>) her siparişte teslim edilmiş olmalı ve sipariş tarihinden bu yana
        /// şirket ayarındaki gün sayısı (<c>return_claim_request_day_limit</c>, varsayılan 30; 0 = sınırsız)
        /// geçmemiş olmalıdır.
        ///
        /// İade ürün satırı ve adet bazındadır: bir siparişe birden çok talep açılabilir, ancak bir adet
        /// yalnızca bir kez iade edilir (iptal edilmemiş her talep adedi tüketir). Şirketin iade edilemeyen ürünlerine
        /// (<see cref="IWmsReturnClaimExcludedProductService"/>: stok kodu / barkod ya da addaki kelime) uyan satır
        /// seçilemez. İade edilebilen satırların tamamı talep edilmişse ya da hiç iade edilebilen satır yoksa sipariş de
        /// iadeye kapanır. Engel varsa müşteriye gösterilecek gerekçeler de döner. Şirket iade talebini kapattıysa
        /// (<c>return_claim_request_enabled</c>) diğer kurallara bakılmaz.
        /// </summary>
        private async Task<ReturnEligibility> ResolveReturnEligibilityAsync(
            Guid companyId,
            Guid extensionId,
            OrderTrackingProviderOrder order,
            CancellationToken cancellationToken)
        {
            var settings = await _companySettingService.GetValuesAsync(companyId);
            var isRequestEnabled = settings.GetBool(CompanySettingKeys.ReturnClaimRequestEnabled, true);
            var requiresDelivery = settings.GetBool(CompanySettingKeys.ReturnClaimRequiresDelivery, false);
            var dayLimit = ResolveReturnClaimRequestDayLimit(settings);

            var lines = GetReturnLineReferences(order);
            var claimedQuantities = await _returnClaimQuantityService.GetClaimedQuantitiesAsync(
                companyId, extensionId, order.OrderNumber, lines, cancellationToken);

            if (!isRequestEnabled)
                return new ReturnEligibility(false, [ReturnRequestDisabledReason], claimedQuantities, FrozenSet<string>.Empty);

            var excludedLineIds = await ResolveExcludedLineIdsAsync(companyId, order, cancellationToken);
            var reasons = EvaluateReturnEligibility(
                order.State,
                order.CashOnDelivery is not null,
                requiresDelivery,
                order.OrderDate,
                dayLimit);

            var returnableLines = lines
                .Where(line => line.Quantity > 0 && !excludedLineIds.Contains(line.LineId))
                .ToList();
            if (returnableLines.Count == 0 && lines.Any(line => line.Quantity > 0))
                reasons.Add(AllItemsExcludedReason);
            else if (OrderReturnLineReference.AreAllClaimed(returnableLines, claimedQuantities))
                reasons.Add(excludedLineIds.Count == 0
                    ? "Siparişteki tüm ürünler için iade talebi oluşturulmuş."
                    : "Siparişteki iade edilebilen tüm ürünler için iade talebi oluşturulmuş.");

            return new ReturnEligibility(reasons.Count == 0, reasons, claimedQuantities, excludedLineIds);
        }

        /// <summary>Şirketin iade edilemeyen ürünlerine uyan sipariş satırları (satır kimliği).</summary>
        private async Task<IReadOnlySet<string>> ResolveExcludedLineIdsAsync(
            Guid companyId,
            OrderTrackingProviderOrder order,
            CancellationToken cancellationToken)
        {
            var exclusion = new OrderReturnExclusion(await _excludedProductService.GetAsync(companyId, cancellationToken));
            if (exclusion.IsEmpty)
                return FrozenSet<string>.Empty;

            return order.Items
                .Where(item => exclusion.IsExcluded(item.StockCode, item.Barcode, item.ProductName))
                .Select(item => item.LineId)
                .ToHashSet(StringComparer.Ordinal);
        }

        /// <summary>Talep süresi şirket ayarından okunur; tanım yoksa veya geçersizse 30 gün, 0 = sınırsız.</summary>
        private static int ResolveReturnClaimRequestDayLimit(CompanySettingValues settings)
        {
            var dayLimit = settings.GetInt(
                CompanySettingKeys.ReturnClaimRequestDayLimit,
                DefaultReturnClaimRequestDayLimit);

            return dayLimit < 0 ? DefaultReturnClaimRequestDayLimit : dayLimit;
        }

        /// <summary>
        /// Sipariş düzeyindeki kural: durum, ödeme tipi ve sipariş tarihi kontrolü. Saf fonksiyondur,
        /// engel gerekçelerini döner (boşsa engel yok). Durum gerekçeleri tek seferde yazılır: hazırlanan,
        /// iptal ya da iade edilen siparişe ayrıca teslimat gerekçesi eklenmez. İade talebi alınmış sipariş teslim
        /// edilmiş sayılır. Şirketin teslimat şartı her ödeme tipini kapsadığından kapıda ödeme gerekçesinin yerine geçer.
        /// </summary>
        private static List<string> EvaluateReturnEligibility(
            OrderTrackingOrderState state,
            bool isCashOnDelivery,
            bool requiresDelivery,
            DateTime? orderDate,
            int dayLimit)
        {
            var reasons = new List<string>();

            switch (state)
            {
                case OrderTrackingOrderState.Received:
                    reasons.Add("Siparişiniz henüz hazırlanma aşamasında olduğu için iade talebi oluşturulamaz.");
                    break;
                case OrderTrackingOrderState.Cancelled:
                    reasons.Add("Siparişiniz iptal edildiği için iade talebi oluşturulamaz.");
                    break;
                case OrderTrackingOrderState.Refunded:
                    reasons.Add("Siparişinizin iadesi yapıldığı için yeni iade talebi oluşturulamaz.");
                    break;
                case OrderTrackingOrderState.Delivered or OrderTrackingOrderState.ReturnRequested:
                    break;
                default:
                    if (requiresDelivery)
                        reasons.Add("Siparişiniz henüz teslim edilmediği için iade talebi oluşturulamaz. Siparişinizi teslim aldıktan sonra iade talebi oluşturabilirsiniz.");
                    else if (isCashOnDelivery)
                        reasons.Add("Kapıda ödemeli siparişlerde iade talebi, sipariş teslim edildikten sonra oluşturulabilir.");
                    break;
            }

            if (orderDate is null)
                reasons.Add("Sipariş tarihi okunamadığı için iade talebi oluşturulamaz.");
            else if (dayLimit > 0 && (DateTime.UtcNow.Date - orderDate.Value.Date).TotalDays > dayLimit)
                reasons.Add($"İade talebi süresi dolmuş: talep, sipariş tarihinden itibaren {dayLimit} gün içinde oluşturulabilir.");

            return reasons;
        }

        /// <summary>
        /// İade talebinin açılabilirliği, açılamıyorsa müşteriye gösterilecek gerekçeler, satır kimliğine
        /// göre iptal edilmemiş taleplere girmiş adet ve şirketin iade edilemeyen ürünlerine uyan satırlar.
        /// </summary>
        private sealed record ReturnEligibility(
            bool CanRequestReturn,
            List<string> BlockReasons,
            IReadOnlyDictionary<string, int> ClaimedQuantities,
            IReadOnlySet<string> ExcludedLineIds);

        /// <summary>
        /// Ekran müşteriye açık olduğu için ad soyad maskelenir: "Gökhan Öz" → "G****n Öz".
        /// </summary>
        private static string? MaskCustomerName(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
                return null;

            var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var masked = parts.Select(MaskWord);

            return string.Join(' ', masked);
        }

        private static string MaskWord(string word) =>
            word.Length <= 2 ? word : $"{word[0]}{new string('*', word.Length - 2)}{word[^1]}";

        /// <summary>
        /// Telefonun yalnızca son dört hanesi gösterilir: "5321234567" → "******4567".
        /// </summary>
        private static string? MaskPhone(string? phone)
        {
            var digits = new string((phone ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digits.Length < 4)
                return null;

            return new string('*', digits.Length - 4) + digits[^4..];
        }

        private static string? Trim(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
