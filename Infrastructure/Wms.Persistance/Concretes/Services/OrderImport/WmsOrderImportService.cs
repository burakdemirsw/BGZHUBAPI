using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.OperationLog;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.Common;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;
// Durum kodu artik WmsOrderStatus tablosunda; enum yalnizca kodda okunabilirlik icin kullanilir.
using WmsOrderStatusCode = Wms.Domain.Enums.WmsOrderStatus;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// Normalize edilmiş siparişi WMS tablolarına açar. Tek siparişte ~20 tabloya yazıldığı ve hepsinin
    /// tek transaction'da kalması gerektiği için repository yerine doğrudan <see cref="WmsDbContext"/> kullanır;
    /// tüm yazma yine bu servisin içindedir, controller'a sızmaz.
    ///
    /// Akış: gelen kutusu (hash ile tekrar önleme) → müşteri kartı + iletişim + adresler + varsayılanlar
    /// → ürün / renk / beden / varyant / barkod → sipariş başlığı → sipariş adres kopyaları → satırlar + tutarlar → kargo.
    /// </summary>
    public sealed class WmsOrderImportService : IWmsOrderImportService
    {
        private const string TrLang = WmsDefaults.LangCode;

        private readonly WmsDbContext _context;
        private readonly IWmsSystemUserProvider _systemUserProvider;
        private readonly IWmsOrderImportSettingService _settingService;
        private readonly IWmsCodeSequenceService _codeSequenceService;
        private readonly IWmsOperationLogService _logService;
        private readonly ILogger<WmsOrderImportService> _logger;

        // Nadiren değişen kod tabloları scope ömrünce bir kez okunur (senkronda yüzlerce sipariş art arda gelir).
        private Dictionary<string, string>? _states;
        private Dictionary<string, (string CityCode, string StateCode)>? _cities;
        private Dictionary<string, string>? _districts;
        private Dictionary<string, string>? _taxOffices;
        private HashSet<string>? _countries;
        // Kod üretiminde çakışma kontrolü için tüm kodlar (pasifler dahil; UNIQUE kısıtı hepsini kapsar).
        private HashSet<string>? _stateCodes;
        private HashSet<string>? _cityCodes;
        private HashSet<string>? _districtCodes;
        private HashSet<string>? _taxOfficeCodes;
        // Kod tablosuna / eşleme tablosuna satır eklendi mi: transaction geri alınırsa önbellek DB ile tutarsız kalır.
        private bool _isLookupPending;
        private HashSet<string>? _currencies;
        private HashSet<string>? _shipmentMethods;
        private HashSet<string>? _processCodes;
        // Sadeleştirilmiş sağlayıcı kodu → dbo.ExtensionDefinitions'taki gerçek kod (FK hedefi).
        private Dictionary<string, string>? _extensionCodes;
        private HashSet<byte>? _orderTypeCodes;
        private Dictionary<string, WmsOrderStatusMapping>? _statusMappings;
        private Dictionary<string, WmsPaymentMethodMapping>? _paymentMappings;
        private readonly Dictionary<Guid, Dictionary<string, string>> _deliveryMappings = new();
        private readonly Dictionary<string, (string OfficeCode, string WarehouseCode)> _defaultWarehouses = new();

        // Eşleme satırı yoksa hedefi bulmak için kullanılan anahtar kelime katalogları (kodda sabit liste yoktur).
        private List<(byte StatusCode, string[] Keywords)>? _statusKeywords;
        private List<(string PaymentMethodCode, string[] Keywords, bool IsCashOnDelivery)>? _paymentKeywords;
        private HashSet<string>? _paymentMethodCodes;
        private readonly Dictionary<Guid, Dictionary<string, string>> _deliveryCompanyNames = new();
        private readonly Dictionary<Guid, HashSet<string>> _deliveryCompanyCodes = new();

        // Şirket + mağaza bazlı ayarlar: aktarımda kullanılan her varsayılan buradan gelir.
        private readonly Dictionary<string, WmsResolvedOrderImportSettings> _settings = new(StringComparer.OrdinalIgnoreCase);

        public WmsOrderImportService(
            WmsDbContext context,
            IWmsSystemUserProvider systemUserProvider,
            IWmsOrderImportSettingService settingService,
            IWmsCodeSequenceService codeSequenceService,
            IWmsOperationLogService logService,
            ILogger<WmsOrderImportService> logger)
        {
            _context = context;
            _systemUserProvider = systemUserProvider;
            _settingService = settingService;
            _codeSequenceService = codeSequenceService;
            _logService = logService;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<WmsOrderImportResult> ImportAsync(Guid companyId, WmsOrderImportRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            Validate(request);

            // Audit kolonlari NOT NULL: oturum kullanicisi yoksa sistem kullanicisi yazilir.
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);

            // "İkas" gibi Türkçe harf taşıyan kodlar da adaptör/eşleme kodlarıyla aynı biçime indirilir.
            var provider = WmsImportText.NormalizeProvider(request.SourceProvider);
            var sourceOrderKey = request.SourceOrderKey.Trim();
            var payloadHash = WmsImportText.Sha256Hex(request.RawPayload ?? JsonSerializer.Serialize(request));

            // Sipariş, extension'ın ExtensionDefinitions'taki kodu ile aranır ve yazılır; sadeleştirilmiş
            // kod ("ikas") yalnızca eşleştirme anahtarıdır, tabloya girmez.
            await EnsureExtensionCodesAsync(cancellationToken);
            if (!_extensionCodes!.TryGetValue(provider, out var extensionCode))
                throw WmsErrors.OrderImportExtensionNotEnabled(provider);

            // Şirket + mağaza ayarları: süreç kodu, ofis/depo, müşteri kuralları, KDV, filtreler.
            var settings = await ResolveSettingsAsync(companyId, provider, cancellationToken);

            // Alt tarih sınırı: eski siparişler hiç açılmaz, gelen kutusuna da yazılmaz.
            if (settings.MinOrderDate is { } minOrderDate && request.OrderDate < minOrderDate)
            {
                var reason = $"Sipariş tarihi ayardaki alt sınırdan eski: {request.OrderDate:u} < {minOrderDate:u}";
                await LogAsync(companyId, provider, request, WmsLogSeverityCode.Info, WmsLogPhases.Order, WmsLogCodes.OrderSkipped, reason, ownerId, cancellationToken);
                return new WmsOrderImportResult(Guid.Empty, string.Empty, provider, sourceOrderKey, false, true, null, 0, [reason]);
            }

            // Gelen kutusu transaction dışında yazılır: aktarım patlasa da ham kayıt ve hata izi kalır.
            var inbox = await _context.Set<WmsIntegrationInbox>()
                .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.SourceProvider == provider && x.PayloadHash == payloadHash, cancellationToken);

            if (inbox is not null && inbox.Status == (byte)WmsInboxStatus.Processed)
            {
                var existing = await _context.Set<WmsOrder>().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.ExtensionCode == extensionCode && x.SourceOrderKey == sourceOrderKey, cancellationToken);
                if (existing is not null)
                {
                    return new WmsOrderImportResult(existing.Id, existing.OrderNumber, provider, sourceOrderKey, false, true,
                        existing.CustomerCode, 0, ["Aynı içerik daha önce işlendi (PayloadHash eşleşti); atlandı."]);
                }
            }

            var now = DateTime.UtcNow;
            if (inbox is null)
            {
                inbox = new WmsIntegrationInbox
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    SourceProvider = provider,
                    CompanyExtensionId = request.CompanyExtensionId,
                    SyncSource = request.SyncSource,
                    EntityType = (byte)WmsIntegrationEntityType.Order,
                    EventType = "order",
                    ExternalReference = WmsImportText.Truncate(sourceOrderKey, 100),
                    PayloadHash = payloadHash,
                    Status = (byte)WmsInboxStatus.Pending,
                    ReceivedDate = now,
                    CreatedUserId = ownerId,
                    LastUpdatedUserId = ownerId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                _context.Add(inbox);
            }
            else
            {
                inbox.RetryCount++;
                inbox.Status = (byte)WmsInboxStatus.Pending;
                inbox.ErrorMessage = null;
                inbox.UpdatedDate = now;
                inbox.LastUpdatedUserId = ownerId;
            }

            await _context.SaveChangesAsync(cancellationToken);
            var inboxId = inbox.Id;
            _context.ChangeTracker.Clear();

            // EnableRetryOnFailure açık olduğu için kullanıcı transaction'ı execution strategy içinde açılmalıdır.
            var strategy = _context.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async ct =>
                {
                    _context.ChangeTracker.Clear();

                    // Önceki deneme/aktarım coğrafya satırı açtıysa ve commit edilmediyse önbellek DB'de
                    // olmayan kodları gösterir; bu durumda kod tabloları yeniden okunur.
                    if (_isLookupPending)
                        ResetPendingLookups();

                    await using var transaction = await _context.Database.BeginTransactionAsync(ct);

                    var ctx = new ImportContext(companyId, provider, extensionCode, sourceOrderKey, ownerId, DateTime.UtcNow, request, payloadHash, settings, inboxId);

                    await LoadLookupsAsync(ctx, ct);
                    await EnsureCodeTablesAsync(ctx, ct);

                    // Aktarım filtreleri (iptal / güncelleme kapalı) müşteri kartı açılmadan önce uygulanır.
                    if (await ResolveSkipReasonAsync(ctx, ct) is { } skipReason)
                    {
                        await MarkInboxAsync(inboxId, WmsInboxStatus.Ignored, skipReason, ct);
                        await _context.SaveChangesAsync(ct);
                        await transaction.CommitAsync(ct);
                        _isLookupPending = false;
                        ctx.Warn(skipReason, WmsLogPhases.Order, WmsLogCodes.OrderSkipped, WmsLogSeverityCode.Info);
                        await WriteLogsAsync(ctx, null, ct);
                        return new WmsOrderImportResult(Guid.Empty, string.Empty, provider, sourceOrderKey, false, true, null, 0, ctx.Warnings);
                    }

                    var customer = await UpsertCustomerAsync(ctx, ct);
                    var (order, isCreated, isStale) = await UpsertOrderHeaderAsync(ctx, customer, ct);

                    if (isStale)
                    {
                        // Müşteri kartı yine tazelenir; yalnızca sipariş eski veriyle ezilmez.
                        const string staleReason = "Sağlayıcıdaki değişiklik tarihi mevcut kayıttan eski; güncellenmedi.";
                        await MarkInboxAsync(inboxId, WmsInboxStatus.Ignored, staleReason, ct);
                        await _context.SaveChangesAsync(ct);
                        await transaction.CommitAsync(ct);
                        _isLookupPending = false;
                        ctx.Warn(staleReason, WmsLogPhases.Order, WmsLogCodes.OrderSkipped, WmsLogSeverityCode.Info);
                        await WriteLogsAsync(ctx, order.Id, ct);
                        return new WmsOrderImportResult(order.Id, order.OrderNumber, provider, sourceOrderKey, false, true,
                            order.CustomerCode, 0, ctx.Warnings);
                    }

                    // Sipariş başlığı, kendisine bağlı adres/satır/kargo kayıtlarından önce yazılır.
                    await FlushAsync(ct);

                    await UpsertOrderAddressesAsync(ctx, order, ct);
                    var lineCount = await UpsertLinesAsync(ctx, order, ct);
                    await UpsertPaymentAsync(ctx, order, ct);
                    await UpsertCargoAsync(ctx, order, ct);
                    await MarkInboxAsync(inboxId, WmsInboxStatus.Processed, null, ct);

                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                    _isLookupPending = false;

                    _logger.LogInformation("WMS sipariş aktarıldı. Company={CompanyId}, Provider={Provider}, Key={Key}, OrderNumber={OrderNumber}, Created={Created}",
                        companyId, provider, sourceOrderKey, order.OrderNumber, isCreated);

                    // Uyarılar (açılan kod tablosu satırları, eksik eşlemeler) commit'ten sonra günlüğe geçer.
                    await WriteLogsAsync(ctx, order.Id, ct);

                    return new WmsOrderImportResult(order.Id, order.OrderNumber, provider, sourceOrderKey, isCreated, false,
                        order.CustomerCode, lineCount, ctx.Warnings);
                }, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "WMS sipariş aktarımı başarısız. Company={CompanyId}, Provider={Provider}, Key={Key}", companyId, provider, sourceOrderKey);
                _context.ChangeTracker.Clear();
                try
                {
                    await MarkInboxAsync(inboxId, WmsInboxStatus.Error, ex.Message, cancellationToken);
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (Exception inboxEx)
                {
                    // Gelen kutusu yazılamazsa (ör. bağlantı koptu) asıl hata gizlenmesin.
                    _logger.LogWarning(inboxEx, "Gelen kutusu hata durumu yazılamadı. InboxId={InboxId}", inboxId);
                }

                // Hata izi aktarımın transaction'ından bağımsız yazılır; rollback sonrası da kalır.
                await _logService.WriteAsync(new WmsOperationLogEntry(
                    CompanyId: companyId,
                    ModuleCode: WmsLogModules.OrderImport,
                    SeverityCode: (byte)WmsLogSeverityCode.Error,
                    Message: ex.Message,
                    Phase: WmsLogPhases.Order,
                    Code: WmsLogCodes.ImportFailed,
                    Detail: ex.ToString(),
                    ApplicationCode: WmsApplicationCodes.Order,
                    ExtensionCode: ResolveExtensionCode(provider),
                    CompanyExtensionId: request.CompanyExtensionId,
                    InboxId: inboxId,
                    ExternalReference: sourceOrderKey), ownerId, cancellationToken);
                throw;
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // KAYIT SIRASI
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Bekleyen değişiklikleri açık transaction içinde veritabanına yazar.
        /// Üretilen EF konfigürasyonlarında ilişki (FK) tanımı yoktur; EF tek <c>SaveChanges</c> içinde
        /// ana kayıt/alt kayıt sırasını çözemediği için (ör. WmsOrderLines'ı WmsOrders'tan önce INSERT eder)
        /// ana kayıtlar ayrı turda yazılır. Transaction bölünmez: hata olursa hepsi geri alınır.
        /// </summary>
        private Task FlushAsync(CancellationToken ct) => _context.SaveChangesAsync(ct);

        // ══════════════════════════════════════════════════════════════════════════════
        // AYARLAR ve GÜNLÜK
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Mağazanın ayar setini çözer. Senkronda aynı scope'ta yüzlerce sipariş art arda geldiği için
        /// sonuç şirket + sağlayıcı başına bir kez okunur; admin panelindeki değişiklik sonraki taramada yansır.
        /// </summary>
        private async Task<WmsResolvedOrderImportSettings> ResolveSettingsAsync(Guid companyId, string provider, CancellationToken ct)
        {
            var key = companyId.ToString("N") + "|" + provider;
            if (_settings.TryGetValue(key, out var cached))
                return cached;

            var resolved = await _settingService.ResolveAsync(companyId, provider, ct);
            _settings[key] = resolved;
            return resolved;
        }

        /// <summary>Sadeleştirilmiş sağlayıcı kodunun ExtensionDefinitions'taki yazımı; katalog okunmadıysa null.</summary>
        private string? ResolveExtensionCode(string provider)
            => _extensionCodes is not null && _extensionCodes.TryGetValue(provider, out var code) ? code : null;

        /// <summary>Aktarım başlamadan (gelen kutusu satırı açılmadan) oluşan durumları günlüğe yazar.</summary>
        private Task LogAsync(Guid companyId, string provider, WmsOrderImportRequest request, WmsLogSeverityCode severity,
            string phase, string code, string message, Guid ownerId, CancellationToken ct)
            => _logService.WriteAsync(new WmsOperationLogEntry(
                CompanyId: companyId,
                ModuleCode: WmsLogModules.OrderImport,
                SeverityCode: (byte)severity,
                Message: message,
                Phase: phase,
                Code: code,
                ApplicationCode: WmsApplicationCodes.Order,
                ExtensionCode: ResolveExtensionCode(provider),
                CompanyExtensionId: request.CompanyExtensionId,
                ExternalReference: request.SourceOrderKey), ownerId, ct);

        /// <summary>
        /// Aktarım sırasında biriken uyarıları günlüğe yazar. Commit'ten sonra çağrılır: tabloya düşen
        /// kayıt gerçekten kalıcı olan durumu anlatır.
        /// </summary>
        private Task WriteLogsAsync(ImportContext ctx, Guid? orderId, CancellationToken ct)
        {
            if (ctx.LogEntries.Count == 0)
                return Task.CompletedTask;

            var entries = ctx.LogEntries.Select(entry => new WmsOperationLogEntry(
                CompanyId: ctx.CompanyId,
                ModuleCode: WmsLogModules.OrderImport,
                SeverityCode: (byte)entry.Severity,
                Message: entry.Message,
                Phase: entry.Phase,
                Code: entry.Code,
                ApplicationCode: WmsApplicationCodes.Order,
                ApplicationId: orderId,
                ExtensionCode: ResolveExtensionCode(ctx.Provider),
                CompanyExtensionId: ctx.Request.CompanyExtensionId,
                InboxId: ctx.InboxId,
                ExternalReference: ctx.SourceOrderKey)).ToList();

            return _logService.WriteRangeAsync(entries, ctx.UserId, ct);
        }

        /// <summary>
        /// Ayardaki aktarım filtrelerini uygular: mevcut sipariş güncellemesi kapalıysa veya sipariş
        /// iptal durumunda açılacaksa aktarım yapılmaz. Filtre yoksa null döner.
        /// </summary>
        private async Task<string?> ResolveSkipReasonAsync(ImportContext ctx, CancellationToken ct)
        {
            var isExisting = await _context.Set<WmsOrder>().AsNoTracking()
                .AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ExtensionCode == ctx.ExtensionCode && x.SourceOrderKey == ctx.SourceOrderKey, ct);

            if (isExisting && !ctx.Settings.IsUpdateExistingOrders)
                return "Mevcut sipariş güncellemesi ayarla kapatılmış; kayıt değiştirilmedi.";

            if (!isExisting && ctx.Settings.IsSkipCancelledOrders)
            {
                var status = (await ResolveStatusAsync(ctx, ctx.Request.SourceStatus, ct))?.StatusCode;
                if (status == (byte)WmsOrderStatusCode.Cancelled)
                    return $"Sipariş iptal durumunda geldi ve ayarda iptaller atlanıyor: {ctx.Request.SourceStatus}";
            }

            return null;
        }


        // ══════════════════════════════════════════════════════════════════════════════
        // DOĞRULAMA ve KOD TABLOLARI
        // ══════════════════════════════════════════════════════════════════════════════

        private static void Validate(WmsOrderImportRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (string.IsNullOrWhiteSpace(request.SourceProvider))
                throw WmsErrors.OrderImportInvalidRequest("SourceProvider zorunludur.");
            if (string.IsNullOrWhiteSpace(request.SourceOrderKey))
                throw WmsErrors.OrderImportInvalidRequest("SourceOrderKey zorunludur.");
            if (string.IsNullOrWhiteSpace(request.DocumentNumber))
                throw WmsErrors.OrderImportInvalidRequest("DocumentNumber (sağlayıcı sipariş numarası) zorunludur.");
            if (request.Customer is null)
                throw WmsErrors.OrderImportInvalidRequest("Customer zorunludur.");
            if (request.Lines is null || request.Lines.Count == 0)
                throw WmsErrors.OrderImportInvalidRequest("Sipariş en az bir satır içermelidir.");
            if (request.Lines.Any(l => l.Quantity <= 0))
                throw WmsErrors.OrderImportInvalidRequest("Satır miktarı sıfırdan büyük olmalıdır.");
        }

        private async Task LoadLookupsAsync(ImportContext ctx, CancellationToken ct)
        {
            // Pasif ülke de FK hedefi olduğu için tüm kodlar okunur; aksi halde var olan kod tekrar açılmaya çalışılır.
            _countries ??= (await _context.Set<WmsCountry>().AsNoTracking().Select(c => c.CountryCode).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            _currencies ??= (await _context.Set<WmsCurrency>().AsNoTracking().Where(c => c.IsActive).Select(c => c.CurrencyCode).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            _shipmentMethods ??= (await _context.Set<WmsShipmentMethod>().AsNoTracking().Where(s => s.IsActive).Select(s => s.ShipmentMethodCode).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            _processCodes ??= (await _context.Set<WmsProcess>().AsNoTracking().Where(p => p.IsActive).Select(p => p.ProcessCode).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            await EnsureExtensionCodesAsync(ct);

            _orderTypeCodes ??= (await _context.Set<WmsOrderType>().AsNoTracking().Where(t => t.IsActive).Select(t => t.OrderTypeCode).ToListAsync(ct))
                .ToHashSet();

            // Eşleme satırı bulunamadığında hedefi çözen anahtar kelime katalogları.
            if (_statusKeywords is null)
            {
                var statuses = await _context.Set<Wms.Domain.Entities.WmsOrderStatus>().AsNoTracking()
                    .Where(s => s.IsActive)
                    .Select(s => new { s.StatusCode, s.MatchKeywords })
                    .ToListAsync(ct);
                _statusKeywords = statuses.Select(s => (s.StatusCode, SplitKeywords(s.MatchKeywords))).ToList();
            }

            if (_paymentKeywords is null)
            {
                var methods = await _context.Set<WmsPaymentMethod>().AsNoTracking()
                    .Where(m => m.IsActive)
                    .Select(m => new { m.PaymentMethodCode, m.MatchKeywords, m.IsCashOnDelivery })
                    .ToListAsync(ct);
                _paymentKeywords = methods.Select(m => (m.PaymentMethodCode, SplitKeywords(m.MatchKeywords), m.IsCashOnDelivery)).ToList();
                _paymentMethodCodes = (await _context.Set<WmsPaymentMethod>().AsNoTracking().Select(m => m.PaymentMethodCode).ToListAsync(ct))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            if (_states is null)
            {
                var states = await (from s in _context.Set<WmsState>().AsNoTracking()
                                    join d in _context.Set<WmsStateDesc>().AsNoTracking() on s.StateCode equals d.StateCode
                                    where s.IsActive && d.LangCode == TrLang
                                    select new { s.StateCode, d.StateDescription }).ToListAsync(ct);
                _states = new Dictionary<string, string>();
                foreach (var state in states)
                    _states.TryAdd(WmsImportText.NormalizeKey(state.StateDescription), state.StateCode);

                _stateCodes = (await _context.Set<WmsState>().AsNoTracking().Select(s => s.StateCode).ToListAsync(ct))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                _cityCodes = (await _context.Set<WmsCity>().AsNoTracking().Select(c => c.CityCode).ToListAsync(ct))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                _districtCodes = (await _context.Set<WmsDistrict>().AsNoTracking().Select(d => d.DistrictCode).ToListAsync(ct))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            if (_taxOffices is null)
            {
                var taxOffices = await (from t in _context.Set<WmsTaxOffice>().AsNoTracking()
                                        join d in _context.Set<WmsTaxOfficeDesc>().AsNoTracking() on t.TaxOfficeCode equals d.TaxOfficeCode
                                        where t.IsActive && d.LangCode == TrLang
                                        select new { t.TaxOfficeCode, d.TaxOfficeDescription }).ToListAsync(ct);
                _taxOffices = new Dictionary<string, string>();
                foreach (var taxOffice in taxOffices)
                    _taxOffices.TryAdd(WmsImportText.NormalizeKey(taxOffice.TaxOfficeDescription), taxOffice.TaxOfficeCode);

                _taxOfficeCodes = (await _context.Set<WmsTaxOffice>().AsNoTracking().Select(t => t.TaxOfficeCode).ToListAsync(ct))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            if (_cities is null)
            {
                var cities = await (from c in _context.Set<WmsCity>().AsNoTracking()
                                    join d in _context.Set<WmsCityDesc>().AsNoTracking() on c.CityCode equals d.CityCode
                                    where c.IsActive && d.LangCode == TrLang
                                    select new { c.CityCode, c.StateCode, d.CityDescription }).ToListAsync(ct);
                _cities = new Dictionary<string, (string, string)>();
                foreach (var city in cities)
                    _cities.TryAdd(WmsImportText.NormalizeKey(city.CityDescription), (city.CityCode, city.StateCode));

                var districts = await (from d in _context.Set<WmsDistrict>().AsNoTracking()
                                       join dd in _context.Set<WmsDistrictDesc>().AsNoTracking() on d.DistrictCode equals dd.DistrictCode
                                       where d.IsActive && dd.LangCode == TrLang
                                       select new { d.DistrictCode, d.CityCode, dd.DistrictDescription }).ToListAsync(ct);
                _districts = new Dictionary<string, string>();
                foreach (var district in districts)
                    _districts.TryAdd(district.CityCode + "|" + WmsImportText.NormalizeKey(district.DistrictDescription), district.DistrictCode);
            }

            if (_statusMappings is null)
            {
                var mappings = await _context.Set<WmsOrderStatusMapping>().AsNoTracking().ToListAsync(ct);
                _statusMappings = new Dictionary<string, WmsOrderStatusMapping>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in mappings)
                    _statusMappings.TryAdd(m.SourceProvider.Trim() + "|" + m.SourceStatus.Trim(), m);
            }

            if (_paymentMappings is null)
            {
                var mappings = await _context.Set<WmsPaymentMethodMapping>().AsNoTracking().ToListAsync(ct);
                _paymentMappings = new Dictionary<string, WmsPaymentMethodMapping>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in mappings)
                    _paymentMappings.TryAdd(m.SourceProvider.Trim() + "|" + m.SourcePaymentMethod.Trim(), m);
            }

            if (!_deliveryMappings.ContainsKey(ctx.CompanyId))
            {
                var mappings = await _context.Set<WmsDeliveryCompanyMapping>().AsNoTracking()
                    .Where(m => m.CompanyId == ctx.CompanyId).ToListAsync(ct);
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in mappings)
                    dict.TryAdd(m.SourceProvider.Trim() + "|" + m.SourceCargoProviderName.Trim(), m.DeliveryCompanyCode);
                _deliveryMappings[ctx.CompanyId] = dict;

                // Kargo firması eşlemesi yoksa firma adından kart açılabilsin diye mevcut kart ve kodlar okunur.
                var companies = await (from c in _context.Set<WmsDeliveryCompany>().AsNoTracking()
                                       join d in _context.Set<WmsDeliveryCompanyDesc>().AsNoTracking()
                                           on new { c.CompanyId, c.DeliveryCompanyCode } equals new { d.CompanyId, d.DeliveryCompanyCode }
                                       where c.CompanyId == ctx.CompanyId && d.LangCode == TrLang
                                       select new { c.DeliveryCompanyCode, d.DeliveryCompanyDescription }).ToListAsync(ct);
                var names = new Dictionary<string, string>();
                foreach (var company in companies)
                    names.TryAdd(WmsImportText.NormalizeKey(company.DeliveryCompanyDescription), company.DeliveryCompanyCode);
                _deliveryCompanyNames[ctx.CompanyId] = names;
                _deliveryCompanyCodes[ctx.CompanyId] = (await _context.Set<WmsDeliveryCompany>().AsNoTracking()
                        .Where(c => c.CompanyId == ctx.CompanyId).Select(c => c.DeliveryCompanyCode).ToListAsync(ct))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            await ResolveWarehouseAsync(ctx, ct);
        }

        /// <summary>
        /// Belgenin ofis ve deposu. Ayarda depo verilmişse o kullanılır; verilmemişse şirketin varsayılan
        /// (IsDefault) deposu. Ofis/depo olmadan hiçbir belge açılmaz: sipariş, müşteri kartı ve satırlar yazılmaz.
        /// </summary>
        private async Task ResolveWarehouseAsync(ImportContext ctx, CancellationToken ct)
        {
            // Ayar mağaza bazında olduğu için önbellek de şirket + sağlayıcı anahtarıyla tutulur.
            var cacheKey = ctx.CompanyId.ToString("N") + "|" + ctx.Provider;
            if (_defaultWarehouses.TryGetValue(cacheKey, out var cached))
            {
                ctx.OfficeCode = cached.OfficeCode;
                ctx.WarehouseCode = cached.WarehouseCode;
                return;
            }

            var query = _context.Set<WmsWarehouse>().AsNoTracking().Where(w => w.CompanyId == ctx.CompanyId && w.IsActive);
            if (ctx.Settings.WarehouseCode is { } settingWarehouse)
                query = query.Where(w => w.WarehouseCode == settingWarehouse);
            else if (ctx.Settings.OfficeCode is { } settingOffice)
                query = query.Where(w => w.OfficeCode == settingOffice);

            var warehouse = await query
                .OrderByDescending(w => w.IsDefault)
                .ThenBy(w => w.WarehouseCode)
                .FirstOrDefaultAsync(ct);

            if (warehouse is null || string.IsNullOrWhiteSpace(warehouse.OfficeCode) || string.IsNullOrWhiteSpace(warehouse.WarehouseCode))
                throw WmsErrors.OrderImportInvalidRequest(ctx.Settings.WarehouseCode is null && ctx.Settings.OfficeCode is null
                    ? "Şirkette aktif ofis/depo tanımlı değil; sipariş aktarılamaz (WmsOffices + WmsWarehouses)."
                    : $"Ayardaki ofis/depo şirkette aktif değil: {ctx.Settings.OfficeCode}/{ctx.Settings.WarehouseCode} (WmsOrderImportSettings).");

            ctx.OfficeCode = ctx.Settings.OfficeCode ?? warehouse.OfficeCode;
            ctx.WarehouseCode = warehouse.WarehouseCode;
            _defaultWarehouses[cacheKey] = (ctx.OfficeCode, ctx.WarehouseCode);
        }

        /// <summary>
        /// Sadeleştirilmiş sağlayıcı kodu → ExtensionDefinitions'taki kod. WmsOrders.ExtensionCode bu tabloya
        /// FK verdiği için tanımsız kod, FK hatası yerine anlaşılır hata ile durdurulur.
        /// </summary>
        private async Task EnsureExtensionCodesAsync(CancellationToken ct)
        {
            if (_extensionCodes is not null)
                return;

            var codes = await _context.ExtensionDefinitions.AsNoTracking().Select(e => e.Code).ToListAsync(ct);
            _extensionCodes = new Dictionary<string, string>();
            foreach (var code in codes)
                _extensionCodes.TryAdd(WmsImportText.NormalizeProvider(code), code.Trim());
        }

        /// <summary>Kod tablosundaki virgüllü anahtar kelime listesini eşleştirme biçiminde diziye çevirir.</summary>
        private static string[] SplitKeywords(string? keywords)
            => string.IsNullOrWhiteSpace(keywords)
                ? []
                : keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(WmsImportText.NormalizeKey)
                    .Where(k => k.Length > 0)
                    .ToArray();

        /// <summary>
        /// Sağlayıcının ham durumunun WmsOrderStatusMappings karşılığı. Satır yoksa ve ayarda otomatik
        /// açma kapalı değilse, hedef durum WmsOrderStatus.MatchKeywords ile bulunur (bulunamazsa ayardaki
        /// varsayılan durum) ve eşleme satırı <c>IsAutoCreated</c> ile açılır; sonraki siparişler onu kullanır.
        /// </summary>
        private async Task<WmsOrderStatusMapping?> ResolveStatusAsync(ImportContext ctx, string? sourceStatus, CancellationToken ct)
        {
            var status = WmsImportText.Trim(sourceStatus);
            if (status is null)
                return null;

            var key = ctx.Provider + "|" + status;
            if (_statusMappings!.TryGetValue(key, out var mapping))
                return mapping;

            if (!ctx.Settings.IsCreateMissingMapping)
            {
                ctx.Warn($"Durum eşlemesi yok (WmsOrderStatusMappings): {ctx.Provider}/{status}", WmsLogPhases.Mapping, WmsLogCodes.MappingMissing);
                return null;
            }

            var matched = MatchKeyword(_statusKeywords!, status, x => x.Keywords);
            var statusCode = matched == default ? ctx.Settings.DefaultOrderStatusCode : matched.StatusCode;

            mapping = new WmsOrderStatusMapping
            {
                Id = Guid.NewGuid(),
                SourceProvider = ctx.Provider,
                SourceStatus = WmsImportText.Truncate(status, 100)!,
                StatusCode = statusCode,
                IsAutoCreated = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            };
            AddPendingLookupRow(mapping);
            _statusMappings[key] = mapping;
            await FlushAsync(ct);

            ctx.Warn($"Durum eşlemesi yoktu, açıldı (WmsOrderStatusMappings): {ctx.Provider}/{status} → {statusCode}" +
                     (matched == default ? " (anahtar kelime eşleşmedi, varsayılan durum yazıldı)" : string.Empty),
                WmsLogPhases.Mapping, WmsLogCodes.MappingCreated);

            return mapping;
        }

        /// <summary>
        /// Ham değeri (ör. "READY_FOR_SHIPMENT") kod tablosundaki anahtar kelimelerle eşler.
        /// Yanlış eşleşmeyi azaltmak için en uzun eşleşen kelime kazanır ("return" ile "returned" gibi).
        /// </summary>
        private static T MatchKeyword<T>(List<T> candidates, string sourceValue, Func<T, string[]> keywordSelector)
        {
            var normalized = WmsImportText.NormalizeKey(sourceValue);
            if (normalized.Length == 0)
                return default!;

            T best = default!;
            var bestLength = 0;
            foreach (var candidate in candidates)
            {
                foreach (var keyword in keywordSelector(candidate))
                {
                    if (keyword.Length > bestLength && normalized.Contains(keyword, StringComparison.Ordinal))
                    {
                        best = candidate;
                        bestLength = keyword.Length;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Adresin kod tablosu karşılıklarını döner. Eksik kodlar <see cref="EnsureGeographyAsync"/>
        /// içinde açıldığı için burada yalnızca okuma yapılır.
        /// </summary>
        private (string? CountryCode, string? StateCode, string? CityCode, string? DistrictCode) ResolveGeography(
            ImportContext ctx, WmsImportAddress address)
        {
            var country = ResolveCountryCode(ctx, address);
            if (!_countries!.Contains(country))
            {
                ctx.Warn($"Ülke kodu WmsCountry'de yok: {country}", WmsLogPhases.Geography, WmsLogCodes.MappingMissing);
                return (null, null, null, null);
            }

            string? stateCode = null, cityCode = null, districtCode = null;
            var cityKey = WmsImportText.NormalizeKey(address.CityName);
            if (cityKey.Length > 0 && _cities!.TryGetValue(cityKey, out var city))
            {
                cityCode = city.CityCode;
                stateCode = city.StateCode;

                var districtKey = WmsImportText.NormalizeKey(address.DistrictName);
                if (districtKey.Length > 0)
                    _districts!.TryGetValue(cityCode + "|" + districtKey, out districtCode);
            }

            return (country, stateCode, cityCode, districtCode);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // COĞRAFYA KOD TABLOLARI (eksik ülke/il/ilçe açma)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Sipariş adreslerindeki ülke/il/ilçe kod tablolarında yoksa açar. Pazaryerleri il/ilçe adını
        /// seed'deki yazımla birebir göndermediği (ör. "Şanlıurfa", "Afyonkarahisar") ve yurt dışı
        /// adresleri hiç tanımlı olmadığı için eşleşmeyen adresler kodsuz bırakılmaz; deterministik
        /// kodla tabloya eklenir ve sonraki siparişler aynı kodu bulur.
        ///
        /// FK zinciri ülke → il grubu → il → ilçe olduğundan ve üretilen EF konfigürasyonlarında ilişki
        /// tanımı bulunmadığından her seviye bir üstü yazıldıktan sonra eklenir (<see cref="FlushAsync"/>).
        /// Yazma aktarımın transaction'ı içindedir; commit edilmezse önbellek bir sonraki denemede yenilenir.
        /// </summary>
        private async Task EnsureCodeTablesAsync(ImportContext ctx, CancellationToken ct)
        {
            await EnsureTaxOfficesAsync(ctx, ct);
            var addresses = new List<WmsImportAddress>(2);
            if (ctx.Request.ShippingAddress is not null)
                addresses.Add(ctx.Request.ShippingAddress);
            if (ctx.Request.BillingAddress is not null)
                addresses.Add(ctx.Request.BillingAddress);
            if (addresses.Count == 0)
                return;

            foreach (var address in addresses)
            {
                var country = ResolveCountryCode(ctx, address);
                if (!_countries!.Contains(country) && !ctx.Settings.IsCreateMissingGeography)
                {
                    // Otomatik açma kapalıysa adres kodsuz kalır; ülke olmadan il/ilçe de açılamaz.
                    ctx.Warn($"Ülke kodu WmsCountry'de yok ve otomatik açma kapalı: {country}", WmsLogPhases.Geography, WmsLogCodes.MappingMissing);
                    continue;
                }

                if (!_countries.Contains(country))
                {
                    AddGeographyRow(ctx, new WmsCountry { CountryCode = country, IsActive = true });
                    _countries.Add(country);
                    await FlushAsync(ct);
                    AddGeographyRow(ctx, new WmsCountryDesc { CountryCode = country, LangCode = TrLang, CountryDescription = country });
                    ctx.Warn($"Ülke kodu WmsCountry'de yoktu, açıldı: {country}", WmsLogPhases.Geography, WmsLogCodes.CodeTableRowCreated);
                }

                var cityName = WmsImportText.Trim(address.CityName);
                var cityKey = WmsImportText.NormalizeKey(cityName);
                if (cityKey.Length == 0)
                    continue;

                if (!_cities!.TryGetValue(cityKey, out var city))
                {
                    if (!ctx.Settings.IsCreateMissingGeography)
                    {
                        ctx.Warn($"İl WmsCity'de yok ve otomatik açma kapalı: {cityName}", WmsLogPhases.Geography, WmsLogCodes.MappingMissing);
                        continue;
                    }

                    city = await CreateCityAsync(ctx, country, cityName!, cityKey, address.StateName, ct);
                }

                var districtName = WmsImportText.Trim(address.DistrictName);
                var districtKey = WmsImportText.NormalizeKey(districtName);
                if (districtKey.Length == 0 || _districts!.ContainsKey(city.CityCode + "|" + districtKey))
                    continue;

                if (!ctx.Settings.IsCreateMissingGeography)
                {
                    ctx.Warn($"İlçe WmsDistrict'te yok ve otomatik açma kapalı: {cityName} / {districtName}", WmsLogPhases.Geography, WmsLogCodes.MappingMissing);
                    continue;
                }

                var districtCode = BuildCode(city.CityCode + ".", districtName!, 30, _districtCodes!);
                AddGeographyRow(ctx, new WmsDistrict { DistrictCode = districtCode, CityCode = city.CityCode, IsActive = true });
                _districtCodes!.Add(districtCode);
                _districts[city.CityCode + "|" + districtKey] = districtCode;
                await FlushAsync(ct);
                AddGeographyRow(ctx, new WmsDistrictDesc
                {
                    DistrictCode = districtCode,
                    LangCode = TrLang,
                    DistrictDescription = WmsImportText.Truncate(districtName, 100)!
                });
                ctx.Warn($"İlçe WmsDistrict'te yoktu, açıldı: {cityName} / {districtName} ({districtCode})", WmsLogPhases.Geography, WmsLogCodes.CodeTableRowCreated);
            }

            // Son seviyenin açıklama kayıtları bekliyor olabilir; adres yazımından önce tabloya inmeleri gerekir.
            await FlushAsync(ct);
        }

        /// <summary>
        /// İli (ve gerekiyorsa bağlı olduğu il grubunu) açar. Sağlayıcı bölge/eyalet göndermediğinde
        /// il grubu adı olarak ilin kendi adı kullanılır; WmsCity.StateCode zorunlu bir FK'dır.
        /// </summary>
        private async Task<(string CityCode, string StateCode)> CreateCityAsync(
            ImportContext ctx, string country, string cityName, string cityKey, string? stateName, CancellationToken ct)
        {
            var state = WmsImportText.Trim(stateName) ?? cityName;
            var stateKey = WmsImportText.NormalizeKey(state);
            if (!_states!.TryGetValue(stateKey, out var stateCode))
            {
                stateCode = BuildCode(country + ".", state, 10, _stateCodes!);
                AddGeographyRow(ctx, new WmsState { StateCode = stateCode, CountryCode = country, IsActive = true });
                _stateCodes!.Add(stateCode);
                _states[stateKey] = stateCode;
                await FlushAsync(ct);
                AddGeographyRow(ctx, new WmsStateDesc
                {
                    StateCode = stateCode,
                    LangCode = TrLang,
                    StateDescription = WmsImportText.Truncate(state, 100)!
                });
            }

            var cityCode = BuildCode(country + ".", cityName, 10, _cityCodes!);
            AddGeographyRow(ctx, new WmsCity { CityCode = cityCode, StateCode = stateCode, IsActive = true });
            _cityCodes!.Add(cityCode);
            _cities![cityKey] = (cityCode, stateCode);
            await FlushAsync(ct);
            AddGeographyRow(ctx, new WmsCityDesc
            {
                CityCode = cityCode,
                LangCode = TrLang,
                CityDescription = WmsImportText.Truncate(cityName, 100)!
            });
            ctx.Warn($"İl WmsCity'de yoktu, açıldı: {cityName} ({cityCode})", WmsLogPhases.Geography, WmsLogCodes.CodeTableRowCreated);

            return (cityCode, stateCode);
        }

        /// <summary>Ortak alanları doldurup kod tablosu satırını ekler.</summary>
        private void AddGeographyRow<TEntity>(ImportContext ctx, TEntity entity) where TEntity : WmsBaseEntity
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedUserId = ctx.UserId;
            entity.LastUpdatedUserId = ctx.UserId;
            entity.CreatedDate = ctx.Now;
            entity.UpdatedDate = ctx.Now;
            _context.Add(entity);
            _isLookupPending = true;
        }

        /// <summary>Adreste ülke kodu yoksa ayardaki varsayılan ülke kullanılır (kod alanı zorunlu FK zincirinin başıdır).</summary>
        private string ResolveCountryCode(ImportContext ctx, WmsImportAddress address)
        {
            var country = WmsImportText.Truncate(address.CountryCode, 10)?.ToUpperInvariant();
            if (country is not null)
                return country;

            var fallback = ctx.Settings.DefaultCountryCode;
            ctx.Warn($"Adreste ülke kodu yok; varsayılan ülke kullanıldı: {fallback}", WmsLogPhases.Geography);
            return fallback;
        }

        /// <summary>
        /// Addan deterministik kod üretir ("Şanlıurfa" → TR.SANLIU). Kısaltma yüzünden kod çakışırsa
        /// sonuna sıra numarası eklenir; böylece farklı iki ad aynı koda düşmez.
        /// </summary>
        private static string BuildCode(string prefix, string name, int maxLength, HashSet<string> usedCodes)
        {
            var key = WmsImportText.NormalizeKey(name);
            if (key.Length == 0)
                key = WmsImportText.ShortHash(name);

            // Ülke/il kodu uzunsa önek kısaltılır; üretilen kod hiçbir durumda kolon sınırını aşmaz.
            if (prefix.Length >= maxLength)
                prefix = prefix[..(maxLength - 1)];

            var bodyLength = maxLength - prefix.Length;
            var candidate = prefix + key[..Math.Min(key.Length, bodyLength)];
            if (!usedCodes.Contains(candidate))
                return candidate;

            for (var suffix = 2; suffix < 1000; suffix++)
            {
                var text = suffix.ToString(CultureInfo.InvariantCulture);
                var shortened = candidate[..Math.Min(candidate.Length, maxLength - text.Length)] + text;
                if (!usedCodes.Contains(shortened))
                    return shortened;
            }

            var hash = WmsImportText.ShortHash(name);
            return prefix + hash[..Math.Min(hash.Length, bodyLength)];
        }

        /// <summary>
        /// Adreslerdeki ve müşteri kartındaki vergi dairesi adını koda çevirir; katalogda yoksa açar.
        /// Vergi dairesi tabloda metin olarak tutulmaz, yalnızca TaxOfficeCode yazılır.
        /// </summary>
        private async Task EnsureTaxOfficesAsync(ImportContext ctx, CancellationToken ct)
        {
            var names = new[]
            {
                ctx.Request.Customer.TaxOffice,
                ctx.Request.ShippingAddress?.TaxOffice,
                ctx.Request.BillingAddress?.TaxOffice
            };

            var added = false;
            foreach (var name in names)
            {
                var trimmed = WmsImportText.Trim(name);
                var key = WmsImportText.NormalizeKey(trimmed);
                if (key.Length == 0 || _taxOffices!.ContainsKey(key))
                    continue;

                if (!ctx.Settings.IsCreateMissingGeography)
                {
                    ctx.Warn($"Vergi dairesi WmsTaxOffice'te yok ve otomatik açma kapalı: {trimmed}", WmsLogPhases.Geography, WmsLogCodes.MappingMissing);
                    continue;
                }

                var code = BuildCode("VD.", trimmed!, 20, _taxOfficeCodes!);
                AddGeographyRow(ctx, new WmsTaxOffice { TaxOfficeCode = code, IsActive = true });
                _taxOfficeCodes!.Add(code);
                _taxOffices[key] = code;
                await FlushAsync(ct);
                AddGeographyRow(ctx, new WmsTaxOfficeDesc
                {
                    TaxOfficeCode = code,
                    LangCode = TrLang,
                    TaxOfficeDescription = WmsImportText.Truncate(trimmed, 200)!
                });
                added = true;
                ctx.Warn($"Vergi dairesi WmsTaxOffice'te yoktu, açıldı: {trimmed} ({code})", WmsLogPhases.Geography, WmsLogCodes.CodeTableRowCreated);
            }

            if (added)
                await FlushAsync(ct);
        }

        /// <summary>Vergi dairesi adının kod karşılığı; ad boşsa null.</summary>
        private string? ResolveTaxOfficeCode(string? taxOfficeName)
        {
            var key = WmsImportText.NormalizeKey(taxOfficeName);
            return key.Length > 0 && _taxOffices!.TryGetValue(key, out var code) ? code : null;
        }

        /// <summary>Commit edilmemiş kod tablosu / eşleme yazımından sonra önbelleği düşürür.</summary>
        private void ResetPendingLookups()
        {
            _countries = null;
            _states = null;
            _cities = null;
            _districts = null;
            _stateCodes = null;
            _cityCodes = null;
            _districtCodes = null;
            _taxOffices = null;
            _taxOfficeCodes = null;
            _statusMappings = null;
            _paymentMappings = null;
            _paymentKeywords = null;
            _paymentMethodCodes = null;
            _statusKeywords = null;
            _deliveryMappings.Clear();
            _deliveryCompanyNames.Clear();
            _deliveryCompanyCodes.Clear();
            _isLookupPending = false;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // MÜŞTERİ: kart, açıklama, iletişim, adresler, varsayılanlar
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<CustomerRef> UpsertCustomerAsync(ImportContext ctx, CancellationToken ct)
        {
            var c = ctx.Request.Customer;
            var companyId = ctx.CompanyId;
            var customerTypeCode = ctx.Settings.CustomerTypeCode;
            var externalId = WmsImportText.Truncate(c.ExternalCustomerId, 100);
            var email = WmsImportText.NormalizeEmail(c.Email);
            var phoneKey = WmsImportText.NormalizePhone(c.Phone);
            var (firstName, lastName) = WmsImportText.SplitName(c.FirstName, c.LastName, c.FullName);
            var isCorporate = c.IsCorporate || !string.IsNullOrWhiteSpace(c.TaxNumber) || !string.IsNullOrWhiteSpace(c.CompanyName);

            var customers = _context.Set<WmsCustomer>();
            WmsCustomer? customer = null;

            // Eşleştirme kuralları mağaza ayarındadır: "her siparişte yeni müşteri" açıksa hiç aranmaz,
            // her sipariş kendi kartını açar.
            if (!ctx.Settings.IsNewCustomerPerOrder)
            {
                // 1) Sağlayıcı müşteri kimliği
                if (externalId is not null && ctx.Settings.IsMatchCustomerByExternalId)
                    customer = await customers.FirstOrDefaultAsync(x => x.CompanyId == companyId && x.SourceProvider == ctx.Provider && x.ExternalCustomerId == externalId, ct);

                // 2) E-posta / 3) telefon ile daha önce açılmış kart
                if (customer is null && email is not null && ctx.Settings.IsMatchCustomerByEmail)
                    customer = await FindCustomerByCommunicationAsync(companyId, WmsCommunicationType.Email, email, ct);
                if (customer is null && phoneKey is not null && ctx.Settings.IsMatchCustomerByPhone)
                    customer = await FindCustomerByCommunicationAsync(companyId, WmsCommunicationType.Mobile, phoneKey, ct);
            }

            if (customer is null)
            {
                var customerCode = await BuildCustomerCodeAsync(ctx, customerTypeCode, ct);
                customer = new WmsCustomer
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    CustomerTypeCode = customerTypeCode,
                    CustomerCode = customerCode,
                    OfficeCode = ctx.OfficeCode,
                    FirstName = WmsImportText.Truncate(firstName, 60),
                    LastName = WmsImportText.Truncate(lastName, 60),
                    IsIndividualAcc = !isCorporate,
                    TaxOfficeCode = ResolveTaxOfficeCode(c.TaxOffice),
                    TaxNumber = WmsImportText.Truncate(c.TaxNumber, 20),
                    IdentityNum = WmsImportText.Truncate(c.IdentityNumber, 20),
                    IsSubjectToEInvoice = false,
                    DataLanguageCode = WmsImportText.Truncate(c.LanguageCode, 10)?.ToUpperInvariant() ?? TrLang,
                    CurrencyCode = _currencies!.Contains(ctx.Request.CurrencyCode) ? ctx.Request.CurrencyCode.ToUpperInvariant() : ctx.Settings.DefaultCurrencyCode,
                    IsSendAdvertSMS = c.AcceptsMarketing ?? false,
                    IsSendAdvertMail = c.AcceptsMarketing ?? false,
                    SourceProvider = ctx.Provider,
                    ExternalCustomerId = externalId,
                    IsActive = true,
                    CreatedUserId = ctx.UserId,
                    LastUpdatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now,
                    UpdatedDate = ctx.Now
                };
                customers.Add(customer);
            }
            else if (ctx.Settings.IsUpdateCustomerFromSource)
            {
                // Sağlayıcıdan gelen dolu alanlar kartı tazeler; boş alanlar mevcut değeri ezmez.
                customer.FirstName = WmsImportText.Truncate(firstName, 60) ?? customer.FirstName;
                customer.LastName = WmsImportText.Truncate(lastName, 60) ?? customer.LastName;
                customer.TaxOfficeCode = ResolveTaxOfficeCode(c.TaxOffice) ?? customer.TaxOfficeCode;
                customer.TaxNumber = WmsImportText.Truncate(c.TaxNumber, 20) ?? customer.TaxNumber;
                customer.IdentityNum = WmsImportText.Truncate(c.IdentityNumber, 20) ?? customer.IdentityNum;
                if (isCorporate)
                    customer.IsIndividualAcc = false;
                if (c.AcceptsMarketing.HasValue)
                {
                    customer.IsSendAdvertSMS = c.AcceptsMarketing.Value;
                    customer.IsSendAdvertMail = c.AcceptsMarketing.Value;
                }
                if (customer.ExternalCustomerId is null && externalId is not null && customer.SourceProvider == ctx.Provider)
                    customer.ExternalCustomerId = externalId;
                customer.LastUpdatedUserId = ctx.UserId;
                customer.UpdatedDate = ctx.Now;
            }

            // Cari kartı; açıklama, iletişim ve adres kayıtlarının FK hedefi olduğu için önce yazılır.
            await FlushAsync(ct);

            var reference = new CustomerRef(customer.CustomerTypeCode, customer.CustomerCode);

            // Ünvan / görünen ad
            var displayName = WmsImportText.Truncate(isCorporate ? WmsImportText.FirstNonEmpty(c.CompanyName, c.FullName, WmsImportText.JoinName(firstName, lastName))
                                                                  : WmsImportText.FirstNonEmpty(WmsImportText.JoinName(firstName, lastName), c.FullName, c.CompanyName), 200);
            if (displayName is not null)
                await UpsertCustomerDescAsync(ctx, reference, displayName, ct);

            // İletişim
            Guid? emailId = email is null ? null : await UpsertCommunicationAsync(ctx, reference, WmsCommunicationType.Email, email, c.AcceptsMarketing ?? false, ct);
            Guid? mobileId = phoneKey is null ? null : await UpsertCommunicationAsync(ctx, reference, WmsCommunicationType.Mobile, phoneKey, c.AcceptsMarketing ?? false, ct);

            // Adresler (hash ile; farklı adres yeni satır açar, eskisi sipariş geçmişi için kalır)
            var shipping = ctx.Request.ShippingAddress;
            var billing = ctx.Request.BillingAddress ?? shipping;
            Guid? shippingId = shipping is null ? null : await UpsertCustomerAddressAsync(ctx, reference, WmsAddressType.Shipping, shipping, ct);
            Guid? billingId = billing is null ? null : await UpsertCustomerAddressAsync(ctx, reference, WmsAddressType.Billing, billing, ct);

            // Varsayılanlar adres/iletişim id'lerine FK ile bağlıdır; o satırlar önce yazılır.
            await FlushAsync(ct);
            await UpsertCustomerDefaultAsync(ctx, reference, shippingId, billingId, emailId, mobileId, ct);

            return reference with { ShippingAddressId = shippingId, BillingAddressId = billingId, DisplayName = displayName, Email = email, Phone = WmsImportText.Truncate(c.Phone, 50) };
        }

        private async Task<WmsCustomer?> FindCustomerByCommunicationAsync(Guid companyId, WmsCommunicationType type, string address, CancellationToken ct)
        {
            var code = (byte)type;
            var communication = await _context.Set<WmsCustomerCommunication>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.CommunicationTypeCode == code && x.CommAddress == address)
                .OrderByDescending(x => x.UpdatedDate)
                .FirstOrDefaultAsync(ct);
            if (communication is null)
                return null;

            return await _context.Set<WmsCustomer>()
                .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.CustomerTypeCode == communication.CustomerTypeCode && x.CustomerCode == communication.CustomerCode, ct);
        }

        /// <summary>
        /// Cari kodu: <c>1-{CustomerTypeCode}-{sıra}</c> (ör. 1-4-1, 1-4-2). Sıra numarası şirket ve
        /// müşteri tipi başına WmsCodeSequences'ten alınır; satır UPDLOCK ile kilitlendiği için
        /// eşzamanlı aktarımlar aynı kodu üretemez. Sağlayıcı kimliği koda karışmaz, kartta
        /// ExternalCustomerId alanında durur.
        /// </summary>
        private async Task<string> BuildCustomerCodeAsync(ImportContext ctx, byte customerTypeCode, CancellationToken ct)
        {
            var sequenceCode = "Customer-" + customerTypeCode.ToString(CultureInfo.InvariantCulture);
            var next = await NextSequenceNumberAsync(ctx, sequenceCode, ct);

            var code = string.Format(CultureInfo.InvariantCulture, "1-{0}-{1}", customerTypeCode, next);

            // Elle açılmış kartla çakışırsa sıra ilerletilir (kod şirket + tip içinde tekildir).
            while (await _context.Set<WmsCustomer>().AsNoTracking()
                       .AnyAsync(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customerTypeCode && x.CustomerCode == code, ct))
            {
                next = await NextSequenceNumberAsync(ctx, sequenceCode, ct);
                code = string.Format(CultureInfo.InvariantCulture, "1-{0}-{1}", customerTypeCode, next);
            }

            return code;
        }

        /// <summary>
        /// Kod üretecinden bir sonraki numarayı alır. Üreteç satırı yoksa açılır; numara aynı
        /// transaction içinde kilitlenerek artırıldığı için iki aktarım aynı numarayı alamaz.
        /// </summary>
        /// <summary>
        /// Sıra numarasını ortak üreteçten alır (aynı bağlam ve aynı transaction içinde çalışır).
        /// </summary>
        private Task<long> NextSequenceNumberAsync(ImportContext ctx, string sequenceCode, CancellationToken ct)
            => _codeSequenceService.NextNumberAsync(ctx.CompanyId, sequenceCode, ctx.UserId, ct);

        private async Task UpsertCustomerDescAsync(ImportContext ctx, CustomerRef customer, string description, CancellationToken ct)
        {
            var set = _context.Set<WmsCustomerDesc>();
            var desc = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode && x.LangCode == TrLang)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode && x.LangCode == TrLang, ct);

            if (desc is null)
            {
                set.Add(new WmsCustomerDesc
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    CustomerTypeCode = customer.CustomerTypeCode,
                    CustomerCode = customer.CustomerCode,
                    LangCode = TrLang,
                    CustomerDescription = description,
                    CreatedUserId = ctx.UserId,
                    LastUpdatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now,
                    UpdatedDate = ctx.Now
                });
            }
            else if (!string.Equals(desc.CustomerDescription, description, StringComparison.Ordinal))
            {
                desc.CustomerDescription = description;
                desc.LastUpdatedUserId = ctx.UserId;
                desc.UpdatedDate = ctx.Now;
            }
        }

        private async Task<Guid> UpsertCommunicationAsync(ImportContext ctx, CustomerRef customer, WmsCommunicationType type, string address, bool canSendAdvert, CancellationToken ct)
        {
            var code = (byte)type;
            var set = _context.Set<WmsCustomerCommunication>();
            var communication = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode && x.CommunicationTypeCode == code && x.CommAddress == address)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode && x.CommunicationTypeCode == code && x.CommAddress == address, ct);

            if (communication is not null)
            {
                if (canSendAdvert && !communication.CanSendAdvert)
                {
                    communication.CanSendAdvert = true;
                    communication.LastUpdatedUserId = ctx.UserId;
                    communication.UpdatedDate = ctx.Now;
                }
                return communication.Id;
            }

            communication = new WmsCustomerCommunication
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                CustomerTypeCode = customer.CustomerTypeCode,
                CustomerCode = customer.CustomerCode,
                CommunicationTypeCode = code,
                CommAddress = address,
                CanSendAdvert = canSendAdvert,
                IsConfirmed = false,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            };
            set.Add(communication);
            return communication.Id;
        }

        private async Task<Guid> UpsertCustomerAddressAsync(ImportContext ctx, CustomerRef customer, WmsAddressType type, WmsImportAddress address, CancellationToken ct)
        {
            var geo = ResolveGeography(ctx, address);
            var (firstName, lastName) = WmsImportText.SplitName(address.FirstName, address.LastName, address.FullName);
            var addressLine = WmsImportText.Truncate(address.AddressLine, 1000) ?? "-";
            var hash = WmsImportText.Sha256Hex(string.Join("|",
                WmsImportText.NormalizeKey(addressLine),
                WmsImportText.NormalizeKey(address.CityName),
                WmsImportText.NormalizeKey(address.DistrictName),
                WmsImportText.NormalizeKey(address.QuarterName),
                WmsImportText.NormalizeKey(address.PostalCode),
                WmsImportText.NormalizeKey(address.CountryCode),
                WmsImportText.NormalizeKey(firstName),
                WmsImportText.NormalizeKey(lastName),
                WmsImportText.NormalizeKey(address.CompanyName),
                WmsImportText.NormalizeKey(address.TaxNumber)));

            var typeCode = (byte)type;
            var set = _context.Set<WmsCustomerAddress>();
            var existing = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode && x.AddressTypeCode == typeCode && x.AddressHash == hash)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode && x.AddressTypeCode == typeCode && x.AddressHash == hash, ct);

            if (existing is not null)
            {
                // Aynı adres; yalnızca telefon gibi hash dışı alanlar tazelenir.
                existing.RecipientPhone = WmsImportText.Truncate(address.Phone, 50) ?? existing.RecipientPhone;
                existing.ZipCode = WmsImportText.Truncate(address.PostalCode, 20) ?? existing.ZipCode;
                existing.TaxOfficeCode = ResolveTaxOfficeCode(address.TaxOffice) ?? existing.TaxOfficeCode;
                return existing.Id;
            }

            var entity = new WmsCustomerAddress
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                CustomerTypeCode = customer.CustomerTypeCode,
                CustomerCode = customer.CustomerCode,
                AddressTypeCode = typeCode,
                ExternalAddressId = WmsImportText.Truncate(address.ExternalAddressId, 100),
                Address = addressLine,
                CountryCode = geo.CountryCode,
                StateCode = geo.StateCode,
                CityCode = geo.CityCode,
                DistrictCode = geo.DistrictCode,
                QuarterName = WmsImportText.Truncate(address.QuarterName, 200),
                ZipCode = WmsImportText.Truncate(address.PostalCode, 20),
                TaxOfficeCode = ResolveTaxOfficeCode(address.TaxOffice),
                TaxNumber = WmsImportText.Truncate(address.TaxNumber, 20),
                RecipientFirstName = WmsImportText.Truncate(firstName, 60),
                RecipientLastName = WmsImportText.Truncate(lastName, 60),
                RecipientCompanyName = WmsImportText.Truncate(address.CompanyName, 250),
                RecipientPhone = WmsImportText.Truncate(address.Phone, 50),
                AddressHash = hash,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            };
            set.Add(entity);
            return entity.Id;
        }

        private async Task UpsertCustomerDefaultAsync(ImportContext ctx, CustomerRef customer, Guid? shippingId, Guid? billingId, Guid? emailId, Guid? mobileId, CancellationToken ct)
        {
            var set = _context.Set<WmsCustomerDefault>();
            var entity = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CustomerTypeCode == customer.CustomerTypeCode && x.CustomerCode == customer.CustomerCode, ct);

            if (entity is null)
            {
                entity = new WmsCustomerDefault
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    CustomerTypeCode = customer.CustomerTypeCode,
                    CustomerCode = customer.CustomerCode,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(entity);
            }

            // Son siparişteki adres/iletişim müşterinin güncel tercihi sayılır.
            entity.ShippingAddressId = shippingId ?? entity.ShippingAddressId;
            entity.BillingAddressId = billingId ?? entity.BillingAddressId;
            entity.PostalAddressId = shippingId ?? billingId ?? entity.PostalAddressId;
            entity.CommunicationId = emailId ?? entity.CommunicationId;
            entity.EArchiveEMailCommunicationId = emailId ?? entity.EArchiveEMailCommunicationId;
            entity.PersonalMobileId = mobileId ?? entity.PersonalMobileId;
            entity.EArchiveMobileCommunicationId = mobileId ?? entity.EArchiveMobileCommunicationId;
            entity.LastUpdatedUserId = ctx.UserId;
            entity.UpdatedDate = ctx.Now;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // ÜRÜN: ürün kartı, açıklama, renk, beden, varyant, barkod
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Satırın ürününü çözer. Barkod WmsItemBarcodes'ta varsa katalog kaydı esas alınır (Nebim'den gelmiş olabilir);
        /// yoksa sağlayıcı verisinden ürün + renk + beden + varyant + barkod açılır.
        /// </summary>
        private async Task<ItemRef> ResolveItemAsync(ImportContext ctx, WmsImportLine line, CancellationToken ct)
        {
            if (line.IsServiceLine)
            {
                var serviceCode = ctx.Settings.ShippingFeeItemCode;
                await EnsureItemAsync(ctx, serviceCode, line.ProductName ?? "Kargo Ücreti", WmsItemTypeCode.Service, ct);
                await EnsureVariantAsync(ctx, serviceCode, null, null, ct);
                return new ItemRef(serviceCode, null, null);
            }

            var barcode = WmsImportText.Truncate(line.Barcode, 100);
            var barcodes = _context.Set<WmsItemBarcode>();
            if (barcode is not null)
            {
                var existing = barcodes.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.Barcode == barcode)
                    ?? await barcodes.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.Barcode == barcode, ct);
                if (existing is not null)
                    return new ItemRef(existing.ItemCode, existing.ColorCode, existing.ItemDim1Code);
            }

            // Katalogda yoksa ürün kartı açmak ayara bağlıdır; kapalıysa satır ürünsüz yazılır
            // (hizmet satırı bu kurala girmez, kargo ücreti kendi ürünüyle açılır).
            if (!ctx.Settings.IsCreateMissingItem)
            {
                ctx.Warn($"Ürün katalogda yok ve otomatik açma kapalı: {WmsImportText.FirstNonEmpty(barcode, line.StockCode, line.ProductName)}",
                    WmsLogPhases.Item, WmsLogCodes.ItemMissing);
                return new ItemRef(null, null, null);
            }

            var itemCode = WmsImportText.Truncate(WmsImportText.FirstNonEmpty(line.ModelCode, line.StockCode, barcode, line.ExternalProductId), 100);
            if (itemCode is null)
            {
                ctx.Warn($"Ürün kodu üretilemedi (barkod/stok kodu yok): {line.ProductName}", WmsLogPhases.Item, WmsLogCodes.ItemMissing);
                return new ItemRef(null, null, null);
            }

            var colorCode = WmsImportText.Truncate(line.ColorCode, 30) ?? WmsImportText.CodeFromName(line.ColorName, 30);
            var sizeCode = WmsImportText.CodeFromName(line.SizeName, 30);

            await EnsureItemAsync(ctx, itemCode, line.ProductName ?? itemCode, WmsItemTypeCode.Product, ct);
            if (colorCode is not null)
                await EnsureColorAsync(ctx, colorCode, line.ColorName ?? colorCode, ct);
            if (sizeCode is not null)
                await EnsureDim1Async(ctx, sizeCode, line.SizeName ?? sizeCode, ct);
            await EnsureVariantAsync(ctx, itemCode, colorCode, sizeCode, ct);

            if (barcode is not null)
            {
                var hasAnyBarcode = barcodes.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode)
                    || await barcodes.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode, ct);
                barcodes.Add(new WmsItemBarcode
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    Barcode = barcode,
                    BarcodeTypeCode = WmsImportText.BarcodeType(barcode),
                    ItemCode = itemCode,
                    ColorCode = colorCode,
                    ItemDim1Code = sizeCode,
                    Quantity = 1,
                    SourceProvider = ctx.Provider,
                    ExternalVariantId = WmsImportText.Truncate(line.ExternalProductId, 100),
                    IsDefault = !hasAnyBarcode,
                    CreatedUserId = ctx.UserId,
                    LastUpdatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now,
                    UpdatedDate = ctx.Now
                });
            }

            return new ItemRef(itemCode, colorCode, sizeCode);
        }

        private async Task EnsureItemAsync(ImportContext ctx, string itemCode, string description, WmsItemTypeCode type, CancellationToken ct)
        {
            var items = _context.Set<WmsItem>();
            var exists = items.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode)
                || await items.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode, ct);
            if (exists)
                return;

            items.Add(new WmsItem
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemTypeCode = (byte)type,
                ItemCode = itemCode,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
            await FlushAsync(ct);

            _context.Set<WmsItemDescription>().Add(new WmsItemDescription
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemCode = itemCode,
                LangCode = TrLang,
                ItemDescription = WmsImportText.Truncate(description, 500) ?? itemCode,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
        }

        private async Task EnsureColorAsync(ImportContext ctx, string colorCode, string description, CancellationToken ct)
        {
            var colors = _context.Set<WmsColor>();
            var exists = colors.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ColorCode == colorCode)
                || await colors.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ColorCode == colorCode, ct);
            if (exists)
                return;

            colors.Add(new WmsColor
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ColorCode = colorCode,
                SortOrder = 0,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
            await FlushAsync(ct);

            _context.Set<WmsColorDesc>().Add(new WmsColorDesc
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ColorCode = colorCode,
                LangCode = TrLang,
                ColorDescription = WmsImportText.Truncate(description, 200) ?? colorCode,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
        }

        private async Task EnsureDim1Async(ImportContext ctx, string dim1Code, string description, CancellationToken ct)
        {
            var dims = _context.Set<WmsItemDim1>();
            var exists = dims.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemDim1Code == dim1Code)
                || await dims.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemDim1Code == dim1Code, ct);
            if (exists)
                return;

            dims.Add(new WmsItemDim1
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemDim1Code = dim1Code,
                SortOrder = 0,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
            await FlushAsync(ct);

            _context.Set<WmsItemDim1Desc>().Add(new WmsItemDim1Desc
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemDim1Code = dim1Code,
                LangCode = TrLang,
                ItemDim1Description = WmsImportText.Truncate(description, 200) ?? dim1Code,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
        }

        private async Task EnsureVariantAsync(ImportContext ctx, string itemCode, string? colorCode, string? dim1Code, CancellationToken ct)
        {
            var variants = _context.Set<WmsItemVariant>();
            var exists = variants.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code)
                || await variants.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct);
            if (exists)
                return;

            variants.Add(new WmsItemVariant
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemCode = itemCode,
                ColorCode = colorCode,
                ItemDim1Code = dim1Code,
                UseInternet = true,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });

            // Barkod ve sipariş satırı varyanta FK ile bağlanır; varyant önce yazılır.
            await FlushAsync(ct);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SİPARİŞ BAŞLIĞI
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<(WmsOrder Order, bool IsCreated, bool IsStale)> UpsertOrderHeaderAsync(ImportContext ctx, CustomerRef customer, CancellationToken ct)
        {
            var r = ctx.Request;
            var orders = _context.Set<WmsOrder>();
            var order = await orders.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.ExtensionCode == ctx.ExtensionCode && x.SourceOrderKey == ctx.SourceOrderKey, ct);
            var isCreated = order is null;

            if (order is not null
                && r.SourceLastModifiedDate.HasValue
                && order.SourceLastModifiedDate.HasValue
                && r.SourceLastModifiedDate.Value < order.SourceLastModifiedDate.Value)
            {
                return (order, false, true);
            }

            var processCode = ResolveProcessCode(ctx);
            var orderTypeCode = ResolveOrderTypeCode(ctx);

            // Eksik eşleme satırı açılırken SaveChanges çalışır; bu yüzden sipariş bağlama eklenmeden
            // önce çözülür. Aksi halde henüz doldurulmamış sipariş satırı da yazılmaya çalışılır.
            var statusMapping = await ResolveStatusAsync(ctx, r.SourceStatus, ct);
            var paymentMapping = await ResolvePaymentMappingAsync(ctx, ct);

            if (order is null)
            {
                order = new WmsOrder
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    ProcessCode = processCode,
                    OrderTypeCode = orderTypeCode,
                    OrderNumber = await BuildOrderNumberAsync(ctx, processCode, ct),
                    ExtensionCode = ctx.ExtensionCode,
                    SourceOrderKey = WmsImportText.Truncate(ctx.SourceOrderKey, 100)!,
                    SyncSource = r.SyncSource,
                    StatusCode = (byte)WmsOrderStatusCode.New,
                    OfficeCode = ctx.OfficeCode,
                    WarehouseCode = ctx.WarehouseCode,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now,
                    LastUpdatedUserId = ctx.UserId,
                    UpdatedDate = ctx.Now
                };
                orders.Add(order);
            }

            var currency = r.CurrencyCode?.Trim().ToUpperInvariant();
            if (currency is null || !_currencies!.Contains(currency))
            {
                if (currency is not null)
                    ctx.Warn($"Para birimi WmsCurrency'de yok, ayardaki kod yazıldı: {currency} → {ctx.Settings.DefaultCurrencyCode}", WmsLogPhases.Order);
                currency = ctx.Settings.DefaultCurrencyCode;
            }
            if (currency != WmsDefaults.LocalCurrencyCode)
                ctx.Warn($"Dövizli sipariş ({currency}); kur bilgisi sağlayıcıdan gelmediği için ExchangeRate=1 yazıldı.", WmsLogPhases.Order);

            order.DocumentNumber = WmsImportText.Truncate(r.DocumentNumber, 100)!;
            order.OrderDate = DateOnly.FromDateTime(r.OrderDate);
            order.OrderTime = TimeOnly.FromDateTime(r.OrderDate);
            order.Description = r.CustomerNote;
            order.CustomerTypeCode = customer.CustomerTypeCode;
            order.CustomerCode = customer.CustomerCode;
            order.ShippingPostalAddressId = customer.ShippingAddressId ?? order.ShippingPostalAddressId;
            order.BillingPostalAddressId = customer.BillingAddressId ?? order.BillingPostalAddressId;
            order.IsCommercial = r.IsCommercial || !string.IsNullOrWhiteSpace(r.BillingAddress?.TaxNumber);
            order.Doc_CurrencyCode = currency;
            order.LocalCurrencyCode = WmsDefaults.LocalCurrencyCode;
            order.ExchangeRate = 1m;
            order.IsVatIncluded = true;
            order.IsSalesViaInternet = true;
            // Ödeme yöntemi ve tutarı WmsOrderPayments'ta; burada yalnızca kargonun tahsilatlı olup olmadığı durur.
            order.IsCashOnDelivery = r.IsCashOnDelivery || paymentMapping?.IsCashOnDelivery == true;
            order.ShipmentMethodCode = _shipmentMethods!.Contains(ctx.Settings.ShipmentMethodCode) ? ctx.Settings.ShipmentMethodCode : order.ShipmentMethodCode;
            order.CompanyExtensionId = r.CompanyExtensionId ?? order.CompanyExtensionId;
            order.ExternalOrderId = WmsImportText.Truncate(r.ExternalOrderId, 100) ?? order.ExternalOrderId;
            order.ExternalPackageId = WmsImportText.Truncate(r.ExternalPackageId, 100) ?? order.ExternalPackageId;
            order.SalesChannel = WmsImportText.Truncate(r.SalesChannel, 50) ?? order.SalesChannel;
            order.PayloadHash = ctx.PayloadHash;

            if (statusMapping is not null && order.StatusCode != statusMapping.StatusCode)
            {
                order.StatusCode = statusMapping.StatusCode;
                order.StatusDate = ctx.Now;
            }
            else if (isCreated)
            {
                order.StatusDate = ctx.Now;
            }
            order.IsCancelOrder = order.StatusCode == (byte)WmsOrderStatusCode.Cancelled;

            order.SourceLastModifiedDate = r.SourceLastModifiedDate ?? order.SourceLastModifiedDate;
            order.AgreedDeliveryDate = r.AgreedDeliveryDate ?? order.AgreedDeliveryDate;
            order.IsGiftBoxRequested = r.IsGiftBoxRequested;
            order.GiftMessage = WmsImportText.Truncate(r.GiftMessage, 1000);
            order.LastSyncedDate = ctx.Now;
            order.LastUpdatedUserId = ctx.UserId;
            order.UpdatedDate = ctx.Now;

            return (order, isCreated, false);
        }

        /// <summary>
        /// Sağlayıcının ham ödeme yönteminin WmsPaymentMethodMappings karşılığı. Satır yoksa ve otomatik
        /// açma açıksa hedef yöntem WmsPaymentMethod.MatchKeywords ile bulunur; hiçbiri tutmazsa ham
        /// değerden yeni bir ödeme yöntemi kodu açılır ve eşleme satırı yazılır.
        /// </summary>
        private async Task<WmsPaymentMethodMapping?> ResolvePaymentMappingAsync(ImportContext ctx, CancellationToken ct)
        {
            var paymentKey = WmsImportText.Trim(ctx.Request.SourcePaymentMethod);
            if (paymentKey is null)
                return null;

            var key = ctx.Provider + "|" + paymentKey;
            if (_paymentMappings!.TryGetValue(key, out var mapping))
                return mapping;

            if (!ctx.Settings.IsCreateMissingMapping)
            {
                ctx.Warn($"Ödeme yöntemi eşlemesi yok (WmsPaymentMethodMappings): {ctx.Provider}/{paymentKey}", WmsLogPhases.Mapping, WmsLogCodes.MappingMissing);
                return null;
            }

            var matched = MatchKeyword(_paymentKeywords!, paymentKey, x => x.Keywords);
            string paymentMethodCode;
            bool isCashOnDelivery;
            if (matched == default)
            {
                paymentMethodCode = await CreatePaymentMethodAsync(ctx, paymentKey, ct);
                isCashOnDelivery = false;
            }
            else
            {
                paymentMethodCode = matched.PaymentMethodCode;
                isCashOnDelivery = matched.IsCashOnDelivery;
            }

            mapping = new WmsPaymentMethodMapping
            {
                Id = Guid.NewGuid(),
                SourceProvider = ctx.Provider,
                SourcePaymentMethod = WmsImportText.Truncate(paymentKey, 100)!,
                PaymentMethodCode = paymentMethodCode,
                IsCashOnDelivery = isCashOnDelivery,
                IsAutoCreated = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            };
            AddPendingLookupRow(mapping);
            _paymentMappings[key] = mapping;
            await FlushAsync(ct);

            ctx.Warn($"Ödeme yöntemi eşlemesi yoktu, açıldı (WmsPaymentMethodMappings): {ctx.Provider}/{paymentKey} → {paymentMethodCode}",
                WmsLogPhases.Mapping, WmsLogCodes.MappingCreated);

            return mapping;
        }

        /// <summary>Anahtar kelimeyle eşleşmeyen ham ödeme yöntemi için yeni kod tablosu satırı açar.</summary>
        private async Task<string> CreatePaymentMethodAsync(ImportContext ctx, string sourcePaymentMethod, CancellationToken ct)
        {
            var code = BuildCode(string.Empty, sourcePaymentMethod, 20, _paymentMethodCodes!);
            AddPendingLookupRow(new WmsPaymentMethod { PaymentMethodCode = code, IsActive = true }, ctx);
            _paymentMethodCodes!.Add(code);
            _paymentKeywords!.Add((code, [], false));
            await FlushAsync(ct);

            AddPendingLookupRow(new WmsPaymentMethodDesc
            {
                PaymentMethodCode = code,
                LangCode = TrLang,
                PaymentMethodDescription = WmsImportText.Truncate(sourcePaymentMethod, 100)!
            }, ctx);
            await FlushAsync(ct);

            ctx.Warn($"Ödeme yöntemi WmsPaymentMethod'da yoktu, açıldı: {sourcePaymentMethod} ({code})",
                WmsLogPhases.Mapping, WmsLogCodes.CodeTableRowCreated);
            return code;
        }

        /// <summary>
        /// Kod tablosu / eşleme satırını aktarımın transaction'ında ekler. Transaction geri alınırsa
        /// bellekteki katalog DB ile tutarsız kalacağı için bir sonraki denemede yeniden okunur.
        /// </summary>
        private void AddPendingLookupRow<TEntity>(TEntity entity, ImportContext? ctx = null) where TEntity : WmsBaseEntity
        {
            if (ctx is not null)
            {
                entity.Id = Guid.NewGuid();
                entity.CreatedUserId = ctx.UserId;
                entity.LastUpdatedUserId = ctx.UserId;
                entity.CreatedDate = ctx.Now;
                entity.UpdatedDate = ctx.Now;
            }

            _context.Add(entity);
            _isLookupPending = true;
        }

        /// <summary>
        /// Siparişin ödeme satırı (WmsOrderPayments). Ödeme yöntemi sipariş başlığında tutulmaz.
        /// Sağlayıcılar tutar kırılımı vermediği için tek satır yazılır: tutar = satır toplamı + kargo ücreti.
        /// </summary>
        private async Task UpsertPaymentAsync(ImportContext ctx, WmsOrder order, CancellationToken ct)
        {
            var r = ctx.Request;
            var mapping = await ResolvePaymentMappingAsync(ctx, ct);
            if (mapping is null)
                return;

            var amount = r.Lines.Sum(l => (l.UnitPriceGross - l.UnitDiscount) * l.Quantity - l.OrderDiscountShare) + r.ShippingFee;

            var set = _context.Set<WmsOrderPayment>();
            var payment = set.Local.FirstOrDefault(x => x.OrderHeaderId == order.Id && x.SortOrder == 1)
                ?? await set.FirstOrDefaultAsync(x => x.OrderHeaderId == order.Id && x.SortOrder == 1, ct);

            if (payment is null)
            {
                payment = new WmsOrderPayment
                {
                    Id = Guid.NewGuid(),
                    OrderHeaderId = order.Id,
                    CompanyId = ctx.CompanyId,
                    SortOrder = 1,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(payment);
            }

            payment.PaymentMethodCode = mapping.PaymentMethodCode;
            payment.CurrencyCode = order.Doc_CurrencyCode;
            payment.Amount = WmsImportText.Round4(amount);
            payment.PaymentDate = r.OrderDate;
            payment.LastUpdatedUserId = ctx.UserId;
            payment.UpdatedDate = ctx.Now;
        }

        /// <summary>
        /// WMS sipariş numarası: <c>1-{ProcessCode}-{sıra}</c> (ör. 1-RSD-1, 1-RSD-2). Sıra numarası
        /// şirket ve süreç kodu başına <c>WmsCodeSequences</c>'ten kilitlenerek alınır; numara yalnızca
        /// sipariş ilk kez açılırken üretilir, aynı paket tekrar geldiğinde mevcut numara korunur.
        /// </summary>
        private async Task<string> BuildOrderNumberAsync(ImportContext ctx, string processCode, CancellationToken ct)
        {
            var sequenceCode = "Order-" + processCode;
            var orders = _context.Set<WmsOrder>();

            while (true)
            {
                var next = await NextSequenceNumberAsync(ctx, sequenceCode, ct);
                var candidate = string.Format(CultureInfo.InvariantCulture, "1-{0}-{1}", processCode, next);

                // Elle açılmış siparişle çakışırsa sıra ilerletilir (numara şirket içinde tekildir).
                if (!await orders.AsNoTracking().AnyAsync(x => x.CompanyId == ctx.CompanyId && x.OrderNumber == candidate, ct))
                    return candidate;
            }
        }

        /// <summary>Aktarılan siparişin süreç kodu (WmsProcess); ayardaki kod katalogda yoksa aktarım durur.</summary>
        private string ResolveProcessCode(ImportContext ctx)
        {
            var processCode = WmsImportText.Truncate(ctx.Settings.ProcessCode, 10)?.ToUpperInvariant();
            if (processCode is null || !_processCodes!.Contains(processCode))
                throw WmsErrors.OrderImportInvalidRequest($"Süreç kodu WmsProcess'te tanımlı değil: {ctx.Settings.ProcessCode} (WmsOrderImportSettings.ProcessCode).");

            return processCode;
        }

        /// <summary>Aktarılan siparişin türü (WmsOrderType); ayardaki tür katalogda yoksa aktarım durur.</summary>
        private byte ResolveOrderTypeCode(ImportContext ctx)
        {
            var orderTypeCode = ctx.Settings.OrderTypeCode;
            if (!_orderTypeCodes!.Contains(orderTypeCode))
                throw WmsErrors.OrderImportInvalidRequest($"Sipariş türü WmsOrderType'ta tanımlı değil: {orderTypeCode} (WmsOrderImportSettings.OrderTypeCode).");

            return orderTypeCode;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SİPARİŞ ADRES KOPYALARI
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task UpsertOrderAddressesAsync(ImportContext ctx, WmsOrder order, CancellationToken ct)
        {
            var shipping = ctx.Request.ShippingAddress;
            // Fatura adresi gelmezse teslimat adresi faturaya da yazılır; fatura/kargo çıktıları boş kalmasın.
            var billing = ctx.Request.BillingAddress ?? shipping;

            if (shipping is not null)
                await UpsertOrderAddressAsync(ctx, order, WmsAddressType.Shipping, shipping, ct);
            if (billing is not null)
                await UpsertOrderAddressAsync(ctx, order, WmsAddressType.Billing, billing, ct);
        }

        private async Task UpsertOrderAddressAsync(ImportContext ctx, WmsOrder order, WmsAddressType type, WmsImportAddress address, CancellationToken ct)
        {
            var typeCode = (byte)type;
            var set = _context.Set<WmsOrderPostalAddress>();
            var entity = set.Local.FirstOrDefault(x => x.OrderHeaderId == order.Id && x.AddressTypeCode == typeCode)
                ?? await set.FirstOrDefaultAsync(x => x.OrderHeaderId == order.Id && x.AddressTypeCode == typeCode, ct);

            if (entity is null)
            {
                entity = new WmsOrderPostalAddress
                {
                    Id = Guid.NewGuid(),
                    OrderHeaderId = order.Id,
                    AddressTypeCode = typeCode,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(entity);
            }

            var geo = ResolveGeography(ctx, address);
            var (firstName, lastName) = WmsImportText.SplitName(address.FirstName, address.LastName, address.FullName);

            entity.FirstName = WmsImportText.Truncate(firstName, 60);
            entity.LastName = WmsImportText.Truncate(lastName, 60);
            entity.CompanyName = WmsImportText.Truncate(address.CompanyName, 200);
            entity.Phone = WmsImportText.Truncate(address.Phone, 50);
            entity.Address = WmsImportText.Truncate(address.AddressLine, 1000) ?? "-";
            entity.CountryCode = geo.CountryCode;
            entity.StateCode = geo.StateCode;
            entity.CityCode = geo.CityCode;
            entity.DistrictCode = geo.DistrictCode;
            entity.QuarterName = WmsImportText.Truncate(address.QuarterName, 200);
            entity.ZipCode = WmsImportText.Truncate(address.PostalCode, 20);
            entity.TaxOfficeCode = ResolveTaxOfficeCode(address.TaxOffice);
            entity.TaxNumber = WmsImportText.Truncate(address.TaxNumber, 20);
            entity.IdentityNum = WmsImportText.Truncate(address.IdentityNumber ?? ctx.Request.Customer.IdentityNumber, 20);
            entity.LastUpdatedUserId = ctx.UserId;
            entity.UpdatedDate = ctx.Now;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SATIRLAR ve TUTARLAR
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<int> UpsertLinesAsync(ImportContext ctx, WmsOrder order, CancellationToken ct)
        {
            var r = ctx.Request;
            var lines = _context.Set<WmsOrderLine>();
            var existingLines = await lines.Where(x => x.OrderHeaderId == order.Id).ToListAsync(ct);
            var matched = new HashSet<Guid>();
            var nextSortOrder = existingLines.Count == 0 ? 1 : existingLines.Max(x => x.SortOrder) + 1;

            var incoming = new List<WmsImportLine>(r.Lines);
            if (r.ShippingFee > 0 && ctx.Settings.IsShippingFeeAsLine && !incoming.Any(l => l.IsServiceLine))
            {
                incoming.Add(new WmsImportLine(
                    ExternalLineId: "SHIPPING",
                    Barcode: null,
                    StockCode: ctx.Settings.ShippingFeeItemCode,
                    ProductName: "Kargo Ücreti",
                    Quantity: 1,
                    UnitPriceGross: r.ShippingFee,
                    VatRate: r.ShippingFeeVatRate > 0 ? r.ShippingFeeVatRate : ctx.Settings.ShippingFeeVatRate)
                { IsServiceLine = true, CurrencyCode = r.CurrencyCode });
            }

            var headerStatus = order.StatusCode;
            // Tutar kayıtları satır FK'sına bağlıdır; satırlar yazıldıktan sonra tek turda açılır.
            var pendingCurrencies = new List<(WmsOrderLine Line, WmsImportLine Import, string Currency)>();
            var count = 0;
            for (var i = 0; i < incoming.Count; i++)
            {
                var line = incoming[i];
                var externalLineId = WmsImportText.Truncate(line.ExternalLineId, 100);
                var barcode = WmsImportText.Truncate(line.Barcode, 100);

                // Eşleme: önce sağlayıcı satır id'si, yoksa barkod (+ sıra), yoksa sıra numarası.
                var existing = externalLineId is not null
                    ? existingLines.FirstOrDefault(x => x.ExternalLineId == externalLineId && !matched.Contains(x.Id))
                    : null;
                existing ??= barcode is not null
                    ? existingLines.FirstOrDefault(x => x.UsedBarcode == barcode && !matched.Contains(x.Id))
                    : null;
                existing ??= existingLines.FirstOrDefault(x => x.SortOrder == i + 1 && x.ExternalLineId is null && !matched.Contains(x.Id));

                var item = await ResolveItemAsync(ctx, line, ct);
                var lineStatus = await ResolveStatusAsync(ctx, line.SourceStatus, ct);
                var status = lineStatus?.StatusCode ?? headerStatus;
                var isCancelled = status == (byte)WmsOrderStatusCode.Cancelled;
                var cancelQuantity = Math.Min(line.Quantity, Math.Max(line.CancelledQuantity, isCancelled ? line.Quantity : 0));

                if (existing is null)
                {
                    existing = new WmsOrderLine
                    {
                        Id = Guid.NewGuid(),
                        OrderHeaderId = order.Id,
                        CompanyId = ctx.CompanyId,
                        SortOrder = nextSortOrder++,
                        ExternalLineId = externalLineId,
                        StatusCode = status,
                        CreatedUserId = ctx.UserId,
                        CreatedDate = ctx.Now
                    };
                    lines.Add(existing);
                    existingLines.Add(existing);
                }
                matched.Add(existing.Id);

                var currency = WmsImportText.Trim(line.CurrencyCode)?.ToUpperInvariant();
                if (currency is null || !_currencies!.Contains(currency))
                    currency = order.Doc_CurrencyCode;

                existing.ExternalLineId ??= externalLineId;
                existing.ItemCode = item.ItemCode ?? existing.ItemCode;
                existing.ColorCode = item.ItemCode is null ? existing.ColorCode : item.ColorCode;
                existing.ItemDim1Code = item.ItemCode is null ? existing.ItemDim1Code : item.ItemDim1Code;
                existing.UsedBarcode = barcode ?? existing.UsedBarcode;
                existing.StockCode = WmsImportText.Truncate(line.StockCode, 100) ?? existing.StockCode;
                existing.ExternalProductId = WmsImportText.Truncate(line.ExternalProductId, 100) ?? existing.ExternalProductId;
                // Ürün adı / renk / beden satırda tekrar edilmez; ürün kataloğunda (WmsItemDescriptions,
                // WmsColorDesc, WmsItemDim1Desc) ve varyantta (görsel) tutulur.
                existing.LineDescription = line.Description ?? existing.LineDescription;
                existing.Quantity = line.Quantity;
                if (cancelQuantity > existing.CancelQuantity)
                {
                    existing.CancelQuantity = cancelQuantity;
                    existing.CancelDate = ctx.Now;
                }
                existing.CancelReason = WmsImportText.Truncate(line.CancelReason, 500) ?? existing.CancelReason;
                existing.VatRate = ResolveVatRate(ctx, line);
                existing.Doc_CurrencyCode = order.Doc_CurrencyCode;
                existing.PriceCurrencyCode = currency;
                existing.PriceExchangeRate = 1m;
                existing.Price = WmsImportText.Round4(line.UnitPriceGross);
                existing.CommissionRate = line.CommissionRate ?? existing.CommissionRate;
                if (existing.StatusCode != status)
                    existing.StatusCode = status;
                existing.LastUpdatedUserId = ctx.UserId;
                existing.UpdatedDate = ctx.Now;

                pendingCurrencies.Add((existing, line, currency));
                count++;
            }

            await FlushAsync(ct);
            foreach (var (orderLine, importLine, currencyCode) in pendingCurrencies)
                await UpsertLineCurrencyAsync(ctx, orderLine, importLine, currencyCode, ct);

            foreach (var orphan in existingLines.Where(x => !matched.Contains(x.Id)))
                ctx.Warn($"Sağlayıcıdan gelmeyen mevcut satır korundu: SortOrder={orphan.SortOrder}, Barkod={orphan.UsedBarcode}", WmsLogPhases.Line);

            return count;
        }

        /// <summary>
        /// Satırın KDV oranı. Sağlayıcı oran vermezse veya geçerli aralığın (0-100) dışında bir değer
        /// gönderirse ayardaki varsayılan oran yazılır: hatalı oran hem tutarları bozar hem de
        /// DECIMAL(5,2) kolonuna sığmayıp aktarımı düşürür.
        /// </summary>
        private static decimal ResolveVatRate(ImportContext ctx, WmsImportLine line)
        {
            if (line.VatRate is > 0 and <= 100)
                return line.VatRate;

            if (line.VatRate is not 0)
                ctx.Warn($"Satır KDV oranı geçersiz ({line.VatRate}); ayardaki oran yazıldı: {ctx.Settings.DefaultVatRate}", WmsLogPhases.Line);

            return ctx.Settings.DefaultVatRate;
        }

        /// <summary>
        /// Satır tutarları KDV dahil birim fiyattan türetilir (pazaryeri fiyatları KDV dahildir).
        /// LDiscount satır indirimi, TDiscount sipariş geneli indirimden düşen pay; NetAmount ödenecek tutardır.
        /// </summary>
        private async Task UpsertLineCurrencyAsync(ImportContext ctx, WmsOrderLine orderLine, WmsImportLine line, string currency, CancellationToken ct)
        {
            var vatRate = orderLine.VatRate / 100m;
            var divisor = 1m + vatRate;

            var priceVI = WmsImportText.Round4(line.UnitPriceGross);
            var amountVI = WmsImportText.Round4(priceVI * line.Quantity);
            var lDiscountVI = WmsImportText.Round4(Math.Max(0m, line.UnitDiscount) * line.Quantity);
            var tDiscountVI = WmsImportText.Round4(Math.Max(0m, line.OrderDiscountShare));
            var netAmount = WmsImportText.Round4(Math.Max(0m, amountVI - lDiscountVI - tDiscountVI));
            var taxBase = WmsImportText.Round4(netAmount / divisor);

            var set = _context.Set<WmsOrderLineCurrency>();
            var entity = set.Local.FirstOrDefault(x => x.OrderLineId == orderLine.Id && x.CurrencyCode == currency)
                ?? await set.FirstOrDefaultAsync(x => x.OrderLineId == orderLine.Id && x.CurrencyCode == currency, ct);

            if (entity is null)
            {
                entity = new WmsOrderLineCurrency
                {
                    Id = Guid.NewGuid(),
                    OrderLineId = orderLine.Id,
                    CurrencyCode = currency,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(entity);
            }

            entity.ExchangeRate = 1m;
            entity.RelationCurrencyCode = WmsDefaults.LocalCurrencyCode;
            entity.PriceVI = priceVI;
            entity.AmountVI = amountVI;
            entity.Price = WmsImportText.Round4(priceVI / divisor);
            entity.Amount = WmsImportText.Round4(amountVI / divisor);
            entity.LDiscountVI = lDiscountVI;
            entity.LDiscount = WmsImportText.Round4(lDiscountVI / divisor);
            entity.TDiscountVI = tDiscountVI;
            entity.TDiscount = WmsImportText.Round4(tDiscountVI / divisor);
            entity.TaxBase = taxBase;
            entity.Pct = 0m;
            entity.Vat = WmsImportText.Round4(netAmount - taxBase);
            entity.VatDeduction = 0m;
            entity.NetAmount = netAmount;
            entity.LastUpdatedUserId = ctx.UserId;
            entity.UpdatedDate = ctx.Now;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // KARGO
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task UpsertCargoAsync(ImportContext ctx, WmsOrder order, CancellationToken ct)
        {
            var cargo = ctx.Request.Cargo;
            if (cargo is null || (cargo.ProviderName is null && cargo.TrackingNumber is null && cargo.TrackingLink is null))
                return;

            var providerName = WmsImportText.Truncate(cargo.ProviderName, 100);
            var trackingNumber = WmsImportText.Truncate(cargo.TrackingNumber, 100);
            var deliveryCompanyCode = providerName is null ? null : await ResolveDeliveryCompanyAsync(ctx, providerName, ct);

            var set = _context.Set<WmsOrderCargo>();
            var current = set.Local.FirstOrDefault(x => x.OrderHeaderId == order.Id && x.IsCurrent)
                ?? await set.FirstOrDefaultAsync(x => x.OrderHeaderId == order.Id && x.IsCurrent, ct);

            // Takip numarası değiştiyse eski gönderi geçmişte kalır, yeni satır geçerli olur.
            if (current is not null && current.CargoTrackingNumber is not null && trackingNumber is not null
                && !string.Equals(current.CargoTrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase))
            {
                current.IsCurrent = false;
                current.LastUpdatedUserId = ctx.UserId;
                current.UpdatedDate = ctx.Now;
                current = null;
            }

            if (current is null)
            {
                current = new WmsOrderCargo
                {
                    Id = Guid.NewGuid(),
                    OrderHeaderId = order.Id,
                    CompanyId = ctx.CompanyId,
                    IsCurrent = true,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(current);
            }

            current.DeliveryCompanyCode = deliveryCompanyCode ?? current.DeliveryCompanyCode;
            current.CargoTrackingNumber = trackingNumber ?? current.CargoTrackingNumber;
            current.CargoTrackingLink = WmsImportText.Truncate(cargo.TrackingLink, 1000) ?? current.CargoTrackingLink;
            current.CargoSenderNumber = WmsImportText.Truncate(cargo.SenderNumber, 100) ?? current.CargoSenderNumber;
            current.CargoDeci = cargo.Deci ?? current.CargoDeci;
            current.PackageCount = Math.Max(1, cargo.PackageCount);
            current.DeliveryType = WmsImportText.Truncate(cargo.DeliveryType, 50) ?? current.DeliveryType;
            current.IsFastDelivery = cargo.IsFastDelivery;
            current.EstimatedDeliveryStartDate = cargo.EstimatedDeliveryStartDate ?? current.EstimatedDeliveryStartDate;
            current.EstimatedDeliveryEndDate = cargo.EstimatedDeliveryEndDate ?? current.EstimatedDeliveryEndDate;
            current.ShippedDate = cargo.ShippedDate ?? current.ShippedDate;
            current.DeliveredDate = cargo.DeliveredDate ?? current.DeliveredDate;
            current.LastUpdatedUserId = ctx.UserId;
            current.UpdatedDate = ctx.Now;
        }

        /// <summary>
        /// Sağlayıcının kargo firması adının şirketteki kod karşılığı. Eşleme satırı yoksa ve otomatik açma
        /// açıksa ad, mevcut kargo firması açıklamalarıyla eşlenir; eşleşme yoksa addan yeni kargo firması
        /// kartı (+ açıklaması) açılır. Her iki durumda da eşleme satırı <c>IsAutoCreated</c> ile yazılır.
        /// </summary>
        private async Task<string?> ResolveDeliveryCompanyAsync(ImportContext ctx, string providerName, CancellationToken ct)
        {
            var key = ctx.Provider + "|" + providerName;
            if (_deliveryMappings[ctx.CompanyId].TryGetValue(key, out var mapped))
                return mapped;

            if (!ctx.Settings.IsCreateMissingMapping)
            {
                ctx.Warn($"Kargo firması eşlemesi yok (WmsDeliveryCompanyMappings): {ctx.Provider}/{providerName}",
                    WmsLogPhases.Cargo, WmsLogCodes.MappingMissing);
                return null;
            }

            var names = _deliveryCompanyNames[ctx.CompanyId];
            var nameKey = WmsImportText.NormalizeKey(providerName);
            if (!names.TryGetValue(nameKey, out var deliveryCompanyCode))
            {
                deliveryCompanyCode = BuildCode(string.Empty, providerName, 10, _deliveryCompanyCodes[ctx.CompanyId]);
                AddPendingLookupRow(new WmsDeliveryCompany
                {
                    CompanyId = ctx.CompanyId,
                    DeliveryCompanyCode = deliveryCompanyCode,
                    IsActive = true
                }, ctx);
                _deliveryCompanyCodes[ctx.CompanyId].Add(deliveryCompanyCode);
                names[nameKey] = deliveryCompanyCode;
                await FlushAsync(ct);

                AddPendingLookupRow(new WmsDeliveryCompanyDesc
                {
                    CompanyId = ctx.CompanyId,
                    DeliveryCompanyCode = deliveryCompanyCode,
                    LangCode = TrLang,
                    DeliveryCompanyDescription = WmsImportText.Truncate(providerName, 100)!
                }, ctx);
                await FlushAsync(ct);

                ctx.Warn($"Kargo firması WmsDeliveryCompany'de yoktu, açıldı: {providerName} ({deliveryCompanyCode})",
                    WmsLogPhases.Cargo, WmsLogCodes.CodeTableRowCreated);
            }

            AddPendingLookupRow(new WmsDeliveryCompanyMapping
            {
                CompanyId = ctx.CompanyId,
                SourceProvider = ctx.Provider,
                SourceCargoProviderName = WmsImportText.Truncate(providerName, 100)!,
                DeliveryCompanyCode = deliveryCompanyCode,
                IsAutoCreated = true
            }, ctx);
            _deliveryMappings[ctx.CompanyId][key] = deliveryCompanyCode;
            await FlushAsync(ct);

            ctx.Warn($"Kargo firması eşlemesi yoktu, açıldı (WmsDeliveryCompanyMappings): {ctx.Provider}/{providerName} → {deliveryCompanyCode}",
                WmsLogPhases.Cargo, WmsLogCodes.MappingCreated);

            return deliveryCompanyCode;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // GELEN KUTUSU
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task MarkInboxAsync(Guid inboxId, WmsInboxStatus status, string? errorMessage, CancellationToken ct)
        {
            var inbox = await _context.Set<WmsIntegrationInbox>().FindAsync([inboxId], ct);
            if (inbox is null)
                return;

            inbox.Status = (byte)status;
            inbox.ErrorMessage = errorMessage;
            inbox.ProcessedDate = DateTime.UtcNow;
            inbox.UpdatedDate = DateTime.UtcNow;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // İÇ TİPLER
        // ══════════════════════════════════════════════════════════════════════════════

        private sealed class ImportContext
        {
            public ImportContext(Guid companyId, string provider, string extensionCode, string sourceOrderKey, Guid userId,
                DateTime now, WmsOrderImportRequest request, string payloadHash, WmsResolvedOrderImportSettings settings, Guid inboxId)
            {
                CompanyId = companyId;
                Provider = provider;
                ExtensionCode = extensionCode;
                SourceOrderKey = sourceOrderKey;
                UserId = userId;
                Now = now;
                Request = request;
                PayloadHash = payloadHash;
                Settings = settings;
                InboxId = inboxId;
                Prefix = WmsImportText.ProviderPrefix(provider);
            }

            public Guid CompanyId { get; }

            /// <summary>Eşleştirme anahtarı olan sadeleştirilmiş sağlayıcı kodu ("ikas").</summary>
            public string Provider { get; }

            /// <summary>Tabloya yazılan kod: dbo.ExtensionDefinitions (Code) — FK hedefi.</summary>
            public string ExtensionCode { get; }

            public string Prefix { get; }
            public string SourceOrderKey { get; }
            public Guid UserId { get; }
            public DateTime Now { get; }
            public WmsOrderImportRequest Request { get; }
            public string PayloadHash { get; }
            public WmsResolvedOrderImportSettings Settings { get; }
            public Guid InboxId { get; }

            /// <summary>Belgenin ofis/deposu (ayardan veya şirketin varsayılan deposundan çözülür).</summary>
            public string OfficeCode { get; set; } = string.Empty;
            public string WarehouseCode { get; set; } = string.Empty;

            public List<string> Warnings { get; } = [];

            /// <summary>Günlüğe (dbo.WmsOperationLogs) yazılacak kayıtlar; uyarı listesiyle aynı sırayı taşır.</summary>
            public List<LogEntry> LogEntries { get; } = [];

            public void Warn(string message, string? phase = null, string? code = null, WmsLogSeverityCode severity = WmsLogSeverityCode.Warning)
            {
                if (Warnings.Contains(message))
                    return;

                Warnings.Add(message);
                LogEntries.Add(new LogEntry(message, phase, code ?? WmsLogCodes.Warning, severity));
            }

            public sealed record LogEntry(string Message, string? Phase, string Code, WmsLogSeverityCode Severity);
        }

        private sealed record CustomerRef(byte CustomerTypeCode, string CustomerCode)
        {
            public Guid? ShippingAddressId { get; init; }
            public Guid? BillingAddressId { get; init; }
            public string? DisplayName { get; init; }
            public string? Email { get; init; }
            public string? Phone { get; init; }
        }

        private sealed record ItemRef(string? ItemCode, string? ColorCode, string? ItemDim1Code);
    }
}
