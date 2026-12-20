using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.DTOs.OperationLog;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.Items;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>
    /// Normalize edilmiş ürün kartını WMS katalog tablolarına açar. Bir kart ürün, açıklama, renk, beden,
    /// varyant ve barkod tablolarına yayıldığı ve hepsi tek transaction'da kalması gerektiği için
    /// repository yerine doğrudan <see cref="WmsDbContext"/> kullanır (sipariş aktarımıyla aynı gerekçe).
    ///
    /// Eşleştirme: barkod katalogda (WmsItemBarcodes) varsa o varyant esas alınır, taşınmaz; barkodu olmayan
    /// varyantlar kartın ürün koduna açılır. Görseller WmsItemImages'a yazılır. Sitenin fiyatı varyant bazında SATIS (ödenen)
    /// ve LISTE (indirimsiz) fiyat tiplerine yazılır; yalnız değiştiğinde bugünün tarihiyle satır açılır. Stok yazılmaz.
    /// Kartın sonucu (aktarıldı / uyarıyla / aktarılamadı) <see cref="WmsItemTransferRecorder"/> ile Ürün Aktarımları'na yazılır.
    /// </summary>
    public sealed class WmsItemImportService : IWmsItemImportService
    {
        private const int MaxBarcodeLength = 100;
        private const int MaxItemCodeLength = 100;
        private const int MaxDimCodeLength = 30;

        private readonly WmsDbContext _context;
        private readonly IWmsSystemUserProvider _systemUserProvider;
        private readonly IWmsOperationLogService _logService;
        private readonly WmsItemTransferRecorder _transferRecorder;
        private readonly ILogger<WmsItemImportService> _logger;

        // Sadeleştirilmiş sağlayıcı kodu → dbo.ExtensionDefinitions'taki kod (günlük tablosunun FK hedefi).
        private Dictionary<string, string>? _extensionCodes;

        // Sitenin fiyatının yazıldığı fiyat tipleri (kod → para birimi; yalnız aktifler) ve tanımlı para birimleri; ilk fiyatlı kartta okunur.
        private SitePriceSetup? _sitePriceSetup;

        public WmsItemImportService(
            WmsDbContext context,
            IWmsSystemUserProvider systemUserProvider,
            IWmsOperationLogService logService,
            WmsItemTransferRecorder transferRecorder,
            ILogger<WmsItemImportService> logger)
        {
            _context = context;
            _systemUserProvider = systemUserProvider;
            _logService = logService;
            _transferRecorder = transferRecorder;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<WmsItemImportResult> ImportAsync(Guid companyId, WmsItemImportRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            Validate(request);

            // Audit kolonları NOT NULL: oturum kullanıcısı yoksa sistem kullanıcısı yazılır.
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);
            var provider = WmsImportText.NormalizeProvider(request.SourceProvider);
            var externalId = request.ExternalProductId.Trim();
            var extensionCode = await ResolveExtensionCodeAsync(provider, cancellationToken);
            var priceSetup = request.Variants.Any(v => v.SalePrice is not null || v.ListPrice is not null)
                ? await LoadSitePriceSetupAsync(companyId, ownerId, cancellationToken)
                : null;

            // EnableRetryOnFailure açık olduğu için kullanıcı transaction'ı execution strategy içinde açılmalıdır.
            var strategy = _context.Database.CreateExecutionStrategy();
            try
            {
                var (result, warnings) = await strategy.ExecuteAsync(async ct =>
                {
                    _context.ChangeTracker.Clear();
                    await using var transaction = await _context.Database.BeginTransactionAsync(ct);

                    var ctx = new ItemImportContext(new WmsCatalogStamp(companyId, ownerId, DateTime.UtcNow), provider, externalId, request);
                    var imported = await ImportCardAsync(ctx, priceSetup, ct);

                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                    return (imported, ctx.Warnings);
                }, cancellationToken);

                _logger.LogInformation("WMS ürün aktarıldı. Company={CompanyId}, Provider={Provider}, Key={Key}, ItemCode={ItemCode}, Created={Created}",
                    companyId, provider, externalId, result.ItemCode, result.IsCreated);

                // Uyarılar commit'ten sonra günlüğe geçer: tabloya düşen kayıt kalıcı olan durumu anlatır.
                if (warnings.Count > 0)
                {
                    await _logService.WriteRangeAsync(
                        warnings.Select(w => BuildLogEntry(companyId, extensionCode, externalId, WmsLogSeverityCode.Warning, w, WmsLogCodes.Warning)).ToList(),
                        ownerId, cancellationToken);
                }

                // Ürün Aktarımları ekranı: ürünün son aktarımı (yazılamazsa aktarım etkilenmez).
                await _transferRecorder.RecordSuccessAsync(companyId, ownerId, provider, request, result, cancellationToken);
                return result;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "WMS ürün aktarımı başarısız. Company={CompanyId}, Provider={Provider}, Key={Key}", companyId, provider, externalId);
                _context.ChangeTracker.Clear();

                // Hata izi aktarımın transaction'ından bağımsız yazılır; rollback sonrası da kalır.
                await _logService.WriteAsync(
                    BuildLogEntry(companyId, extensionCode, externalId, WmsLogSeverityCode.Error, ex.Message, WmsLogCodes.ImportFailed) with { Detail = ex.ToString() },
                    ownerId, cancellationToken);
                await _transferRecorder.RecordFailureAsync(companyId, ownerId, provider, request, ex.Message, cancellationToken);
                throw;
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // KART
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<WmsItemImportResult> ImportCardAsync(ItemImportContext ctx, SitePriceSetup? priceSetup, CancellationToken ct)
        {
            var request = ctx.Request;
            var mappedBarcodes = await LoadMappedBarcodesAsync(ctx, ct);

            // Kartın barkodlarından biri katalogdaysa (Nebim'den ya da siparişten açılmış olabilir) o ürün kodu esastır.
            var mappedItemCodes = mappedBarcodes.Values
                .GroupBy(b => b.ItemCode, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .ToList();
            if (mappedItemCodes.Count > 1)
                ctx.Warn($"Kartın varyantları katalogda farklı ürünlere bağlı ({string.Join(", ", mappedItemCodes)}); barkodlar taşınmadı.");

            var itemCode = mappedItemCodes.FirstOrDefault()
                ?? WmsImportText.Truncate(request.ItemCode.Trim(), MaxItemCodeLength)!;

            var isCreated = await WmsItemCatalogWriter.EnsureItemAsync(_context, ctx.Stamp, itemCode, request.Name, WmsItemTypeCode.Product, ct);
            if (isCreated && !request.IsActive)
                (await WmsItemCatalogWriter.FindItemAsync(_context, ctx.Stamp.CompanyId, itemCode, ct))!.IsActive = false;
            else if (!isCreated && request.IsUpdateExisting)
                await RefreshItemAsync(ctx, itemCode, ct);

            var touchedVariants = new HashSet<Guid>();
            var variantImages = new List<(WmsItemVariant Variant, List<string> ImageUrls)>();
            var variantPrices = new List<(WmsItemVariant Variant, WmsImportItemVariant Source)>();
            var createdVariantCount = 0;
            var createdBarcodeCount = 0;

            foreach (var source in request.Variants)
            {
                var barcodes = NormalizeBarcodes(source.Barcodes);
                var mapped = barcodes.Select(b => mappedBarcodes.GetValueOrDefault(b)).FirstOrDefault(b => b is not null);

                var (variant, isVariantCreated) = mapped is not null
                    ? await WmsItemCatalogWriter.EnsureVariantAsync(_context, ctx.Stamp, mapped.ItemCode, mapped.ColorCode, mapped.ItemDim1Code, ct)
                    : await EnsureSourceVariantAsync(ctx, itemCode, source, ct);

                if (isVariantCreated)
                    createdVariantCount++;
                touchedVariants.Add(variant.Id);
                ApplyVariantFields(ctx, variant, source, isVariantCreated);
                variantImages.Add((variant, source.ImageUrls));
                variantPrices.Add((variant, source));

                createdBarcodeCount += await AddBarcodesAsync(ctx, variant, source, barcodes, mappedBarcodes, ct);
            }

            await WriteImagesAsync(ctx, variantImages, ct);
            if (priceSetup is not null)
                await WritePricesAsync(ctx, priceSetup, variantPrices, ct);

            return new WmsItemImportResult(ctx.Provider, ctx.ExternalId, itemCode, isCreated, false,
                touchedVariants.Count, createdVariantCount, createdBarcodeCount, null, ctx.Warnings);
        }

        /// <summary>Mevcut kartın aktifliğini ve Türkçe adını sağlayıcı verisiyle tazeler.</summary>
        private async Task RefreshItemAsync(ItemImportContext ctx, string itemCode, CancellationToken ct)
        {
            var item = await WmsItemCatalogWriter.FindItemAsync(_context, ctx.Stamp.CompanyId, itemCode, ct);
            if (item is not null && item.IsActive != ctx.Request.IsActive)
            {
                item.IsActive = ctx.Request.IsActive;
                Touch(ctx, item);
            }

            var name = WmsImportText.Truncate(ctx.Request.Name, 500) ?? itemCode;
            var description = await _context.Set<WmsItemDescription>()
                .FirstOrDefaultAsync(x => x.CompanyId == ctx.Stamp.CompanyId && x.ItemCode == itemCode && x.LangCode == WmsDefaults.LangCode, ct);

            if (description is null)
            {
                _context.Set<WmsItemDescription>().Add(new WmsItemDescription
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.Stamp.CompanyId,
                    ItemCode = itemCode,
                    LangCode = WmsDefaults.LangCode,
                    ItemDescription = name,
                    CreatedUserId = ctx.Stamp.UserId,
                    LastUpdatedUserId = ctx.Stamp.UserId,
                    CreatedDate = ctx.Stamp.Now,
                    UpdatedDate = ctx.Stamp.Now
                });
            }
            else if (!string.Equals(description.ItemDescription, name, StringComparison.Ordinal))
            {
                description.ItemDescription = name;
                Touch(ctx, description);
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // VARYANT ve BARKOD
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Katalogda barkodu olmayan varyantı kartın ürün koduna, renk/beden adından üretilen kodla açar.</summary>
        private async Task<(WmsItemVariant Variant, bool IsCreated)> EnsureSourceVariantAsync(
            ItemImportContext ctx, string itemCode, WmsImportItemVariant source, CancellationToken ct)
        {
            var colorCode = WmsImportText.Truncate(WmsImportText.Trim(source.ColorCode), MaxDimCodeLength)
                ?? WmsImportText.CodeFromName(source.ColorName, MaxDimCodeLength);
            var sizeCode = WmsImportText.CodeFromName(source.SizeName, MaxDimCodeLength);

            if (colorCode is not null)
                await WmsItemCatalogWriter.EnsureColorAsync(_context, ctx.Stamp, colorCode, source.ColorName ?? colorCode, ct);
            if (sizeCode is not null)
                await WmsItemCatalogWriter.EnsureDim1Async(_context, ctx.Stamp, sizeCode, source.SizeName ?? sizeCode, ct);

            return await WmsItemCatalogWriter.EnsureVariantAsync(_context, ctx.Stamp, itemCode, colorCode, sizeCode, ct);
        }

        private static void ApplyVariantFields(ItemImportContext ctx, WmsItemVariant variant, WmsImportItemVariant source, bool isCreated)
        {
            if (variant.IsActive == source.IsActive || !(isCreated || ctx.Request.IsUpdateExisting))
                return;

            variant.IsActive = source.IsActive;
            if (!isCreated)
                Touch(ctx, variant);
        }

        /// <summary>
        /// Varyant görsellerini WmsItemImages'a yazar. Sağlayıcılar görseli çoğunlukla renge bağlar: aynı renkteki
        /// tüm bedenler aynı listeyi taşıyorsa görseller beden boş (rengin tümü) tek kez yazılır, beden başına kopya açılmaz.
        /// Güncelleme kapalıysa yalnızca görseli olmayan kombinasyon doldurulur.
        /// </summary>
        private async Task WriteImagesAsync(ItemImportContext ctx, List<(WmsItemVariant Variant, List<string> ImageUrls)> variantImages, CancellationToken ct)
        {
            var groups = variantImages
                .Where(x => x.ImageUrls.Count > 0)
                .DistinctBy(x => x.Variant.Id)
                .GroupBy(x => (x.Variant.ItemCode, x.Variant.ColorCode));

            foreach (var group in groups)
            {
                var first = group.First().ImageUrls;
                if (group.All(x => x.ImageUrls.SequenceEqual(first, StringComparer.Ordinal)))
                {
                    await WmsItemCatalogWriter.SyncImagesAsync(_context, ctx.Stamp, group.Key.ItemCode, group.Key.ColorCode, null,
                        first, ctx.Request.IsUpdateExisting, ctx.Provider, ct);
                    continue;
                }

                foreach (var (variant, imageUrls) in group)
                {
                    await WmsItemCatalogWriter.SyncImagesAsync(_context, ctx.Stamp, variant.ItemCode, variant.ColorCode, variant.ItemDim1Code,
                        imageUrls, ctx.Request.IsUpdateExisting, ctx.Provider, ct);
                }
            }
        }

        /// <summary>
        /// Sitenin fiyatını varyant bazında SATIS ve LISTE fiyat tiplerine yazar. Fiyat değişmediyse satır açılmaz; değiştiyse bugünün
        /// tarihiyle yeni satır açılır (fiyat geçmişi korunur). Güncelleme kapalıysa yalnız fiyatı olmayan varyanta yazılır. Tanımlı
        /// olmayan para birimindeki fiyat yazılmaz, uyarı olarak döner.
        /// </summary>
        private async Task WritePricesAsync(ItemImportContext ctx, SitePriceSetup setup,
            List<(WmsItemVariant Variant, WmsImportItemVariant Source)> variantPrices, CancellationToken ct)
        {
            var today = WmsItemWrite.TurkeyToday();
            var skippedCurrencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (variant, source) in variantPrices.DistinctBy(x => x.Variant.Id))
            {
                foreach (var (code, price) in new[] { (WmsItemDefaults.SalePriceCode, source.SalePrice), (WmsItemDefaults.ListPriceCode, source.ListPrice) })
                {
                    if (price is not > 0 || !setup.PriceTypes.TryGetValue(code, out var typeCurrency))
                        continue;

                    var currency = NormalizeCurrency(source.CurrencyCode) ?? typeCurrency;
                    if (!setup.Currencies.Contains(currency))
                    {
                        if (skippedCurrencies.Add(currency))
                            ctx.Warn($"Fiyatın para birimi '{currency}' tanımlı değil; fiyat yazılmadı.");
                        continue;
                    }

                    await WmsItemPriceWriter.WriteIfChangedAsync(_context, ctx.Stamp, variant.ItemCode, code, variant.ColorCode, variant.ItemDim1Code,
                        today, currency, price.Value, ct, ctx.Request.IsUpdateExisting);
                }
            }
        }

        private static string? NormalizeCurrency(string? currency)
        {
            var code = WmsImportText.Trim(currency)?.ToUpperInvariant();
            return code is "TL" or "YTL" ? WmsItemDefaults.DefaultCurrency : code;
        }

        /// <summary>
        /// Fiyat tiplerini (SATIS / LISTE) ilk fiyatlı kartta bir kez hazırlar: firmada hiç fiyat tipi yoksa açılır. Kart transaction'ının
        /// dışında yazılır, kart geri alınsa da tipler kalır; okunan bilgi servis ömrü boyunca saklanır.
        /// </summary>
        private async Task<SitePriceSetup> LoadSitePriceSetupAsync(Guid companyId, Guid ownerId, CancellationToken ct)
        {
            if (_sitePriceSetup is not null)
                return _sitePriceSetup;

            _context.ChangeTracker.Clear();
            try
            {
                await WmsItemDefaults.EnsurePriceTypesAsync(_context, new WmsCatalogStamp(companyId, ownerId, DateTime.UtcNow), ct);
            }
            catch (DbUpdateException ex)
            {
                // Aynı anda başka bir aktarım tipleri açmış olabilir; okunan tablo yine doğrudur.
                _logger.LogWarning(ex, "WMS fiyat tipleri açılamadı. Company={CompanyId}", companyId);
                _context.ChangeTracker.Clear();
            }

            var codes = new[] { WmsItemDefaults.SalePriceCode, WmsItemDefaults.ListPriceCode };
            var priceTypes = await _context.Set<WmsBasePrice>().AsNoTracking()
                .Where(p => codes.Contains(p.BasePriceCode) && p.IsActive)
                .ToDictionaryAsync(p => p.BasePriceCode, p => p.CurrencyCode, StringComparer.OrdinalIgnoreCase, ct);
            var currencies = await _context.Set<WmsCurrency>().AsNoTracking().Select(c => c.CurrencyCode).ToListAsync(ct);

            return _sitePriceSetup = new SitePriceSetup(priceTypes, new HashSet<string>(currencies, StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Varyantın katalogda olmayan barkodlarını ekler. Başka bir varyanta bağlı barkod taşınmaz (UNIQUE
        /// CompanyId + Barcode), uyarı olarak döner. Eklenen barkod sayısını döndürür.
        /// </summary>
        private async Task<int> AddBarcodesAsync(ItemImportContext ctx, WmsItemVariant variant, WmsImportItemVariant source,
            List<string> barcodes, Dictionary<string, WmsItemBarcode> mappedBarcodes, CancellationToken ct)
        {
            var externalVariantId = WmsImportText.Truncate(WmsImportText.Trim(source.ExternalVariantId), 100);
            var created = 0;

            foreach (var barcode in barcodes)
            {
                if (mappedBarcodes.TryGetValue(barcode, out var existing))
                {
                    if (!IsSameVariant(existing, variant))
                    {
                        ctx.Warn($"Barkod '{barcode}' katalogda başka bir varyanta bağlı ({existing.ItemCode} / {existing.ColorCode ?? "-"} / {existing.ItemDim1Code ?? "-"}); taşınmadı.");
                    }
                    else if (existing.ExternalVariantId is null && externalVariantId is not null)
                    {
                        existing.ExternalVariantId = externalVariantId;
                        existing.SourceProvider ??= ctx.Provider;
                        Touch(ctx, existing);
                    }

                    continue;
                }

                var entity = new WmsItemBarcode
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.Stamp.CompanyId,
                    Barcode = barcode,
                    BarcodeTypeCode = WmsImportText.BarcodeType(barcode),
                    ItemCode = variant.ItemCode,
                    ColorCode = variant.ColorCode,
                    ItemDim1Code = variant.ItemDim1Code,
                    Quantity = 1,
                    SourceProvider = ctx.Provider,
                    ExternalVariantId = externalVariantId,
                    IsDefault = !await HasAnyBarcodeAsync(ctx, variant.ItemCode, ct),
                    CreatedUserId = ctx.Stamp.UserId,
                    LastUpdatedUserId = ctx.Stamp.UserId,
                    CreatedDate = ctx.Stamp.Now,
                    UpdatedDate = ctx.Stamp.Now
                };
                _context.Set<WmsItemBarcode>().Add(entity);

                // Aynı kartta tekrar eden barkod ikinci kez eklenmesin.
                mappedBarcodes[barcode] = entity;
                created++;
            }

            return created;
        }

        private async Task<Dictionary<string, WmsItemBarcode>> LoadMappedBarcodesAsync(ItemImportContext ctx, CancellationToken ct)
        {
            var all = ctx.Request.Variants.SelectMany(v => NormalizeBarcodes(v.Barcodes)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (all.Count == 0)
                return new Dictionary<string, WmsItemBarcode>(StringComparer.OrdinalIgnoreCase);

            var companyId = ctx.Stamp.CompanyId;
            var rows = await _context.Set<WmsItemBarcode>()
                .Where(x => x.CompanyId == companyId && all.Contains(x.Barcode))
                .ToListAsync(ct);

            return rows
                .GroupBy(x => x.Barcode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        }

        private async Task<bool> HasAnyBarcodeAsync(ItemImportContext ctx, string itemCode, CancellationToken ct)
        {
            var barcodes = _context.Set<WmsItemBarcode>();
            var companyId = ctx.Stamp.CompanyId;
            return barcodes.Local.Any(x => x.CompanyId == companyId && x.ItemCode == itemCode)
                || await barcodes.AnyAsync(x => x.CompanyId == companyId && x.ItemCode == itemCode, ct);
        }

        private static bool IsSameVariant(WmsItemBarcode barcode, WmsItemVariant variant) =>
            string.Equals(barcode.ItemCode, variant.ItemCode, StringComparison.OrdinalIgnoreCase)
            && string.Equals(barcode.ColorCode, variant.ColorCode, StringComparison.OrdinalIgnoreCase)
            && string.Equals(barcode.ItemDim1Code, variant.ItemDim1Code, StringComparison.OrdinalIgnoreCase);

        private static List<string> NormalizeBarcodes(IEnumerable<string>? barcodes) =>
            (barcodes ?? [])
                .Select(b => WmsImportText.Truncate(WmsImportText.Trim(b), MaxBarcodeLength))
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        private static void Validate(WmsItemImportRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (string.IsNullOrWhiteSpace(request.SourceProvider))
                throw WmsErrors.ItemImportInvalidRequest("SourceProvider zorunludur.");
            if (string.IsNullOrWhiteSpace(request.ExternalProductId))
                throw WmsErrors.ItemImportInvalidRequest("ExternalProductId zorunludur.");
            if (string.IsNullOrWhiteSpace(request.ItemCode))
                throw WmsErrors.ItemImportInvalidRequest("ItemCode zorunludur.");
            if (request.Variants is null)
                throw WmsErrors.ItemImportInvalidRequest("Variants zorunludur.");
        }

        private static void Touch(ItemImportContext ctx, Wms.Domain.Entities.Common.WmsBaseEntity entity)
        {
            entity.LastUpdatedUserId = ctx.Stamp.UserId;
            entity.UpdatedDate = ctx.Stamp.Now;
        }

        private async Task<string?> ResolveExtensionCodeAsync(string provider, CancellationToken ct)
        {
            if (_extensionCodes is null)
            {
                var codes = await _context.ExtensionDefinitions.AsNoTracking().Select(e => e.Code).ToListAsync(ct);
                _extensionCodes = new Dictionary<string, string>();
                foreach (var code in codes)
                    _extensionCodes.TryAdd(WmsImportText.NormalizeProvider(code), code.Trim());
            }

            return _extensionCodes.GetValueOrDefault(provider);
        }

        private static WmsOperationLogEntry BuildLogEntry(Guid companyId, string? extensionCode, string externalId,
            WmsLogSeverityCode severity, string message, string code) =>
            new(
                CompanyId: companyId,
                ModuleCode: WmsLogModules.Product,
                SeverityCode: (byte)severity,
                Message: message,
                Phase: WmsLogPhases.Item,
                Code: code,
                ExtensionCode: extensionCode,
                ExternalReference: externalId);

        private sealed record SitePriceSetup(Dictionary<string, string> PriceTypes, HashSet<string> Currencies);

        private sealed class ItemImportContext
        {
            public ItemImportContext(WmsCatalogStamp stamp, string provider, string externalId, WmsItemImportRequest request)
            {
                Stamp = stamp;
                Provider = provider;
                ExternalId = externalId;
                Request = request;
            }

            public WmsCatalogStamp Stamp { get; }

            /// <summary>Sadeleştirilmiş sağlayıcı kodu ("ticimax"); barkodun SourceProvider'ına yazılır.</summary>
            public string Provider { get; }

            public string ExternalId { get; }
            public WmsItemImportRequest Request { get; }
            public List<string> Warnings { get; } = [];

            public void Warn(string message)
            {
                if (!Warnings.Contains(message))
                    Warnings.Add(message);
            }
        }
    }
}
