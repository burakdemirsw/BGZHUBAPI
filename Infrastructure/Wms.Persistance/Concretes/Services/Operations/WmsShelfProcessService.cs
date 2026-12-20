using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Operations;
using Wms.Application.DTOs.Stock;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.Queries;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Operations
{
    /// <summary>
    /// <see cref="IWmsShelfProcessService"/> implementasyonu (Raf Takip panelindeki raf işlemi fişi: ecza-shelf-count-list / detail).
    /// </summary>
    /// <remarks>
    /// <para>Raf stoğu satır okutulunca değişir (Raf Takip'teki gibi tamamlanmamış fiş de stoğu değiştirmiştir): rafa ekleme
    /// "Depo stoğuna işle" açıksa depo stoğunu da artırır (sayım fazlası, CNT), kapalıysa depoda rafa konmamış ürünü rafa koyar;
    /// raftan çıkarma açıksa depo stoğunu da düşer, kapalıysa ürünü rafsız stoğa bırakır. Raflar arası transfer depo stoğuna
    /// dokunmaz. Satır silinince etkisi geri alınır.</para>
    /// <para>Sayım satırı stoğa dokunmaz; işlem tamamlanınca okutulan rafların stoğu sayıma eşitlenir (fark CNT hareketidir ya
    /// da "Depo stoğuna işle" kapalıysa rafsız stokla raf arasında taşınır). Komple sayımda sayılan rafın okutulmayan ürünleri
    /// sıfırlanır, ürün bazında sayımda yalnız okutulan ürünler eşitlenir.</para>
    /// <para>Depolar arası transferde (mağazalar arası, merkeze iade, mağaza sevki) satır ürünü raftan alıp rafsız stoğa koyar;
    /// tamamlanınca depo stoğu tek TRF hareketiyle hedef depoya geçer (hedefte rafsız stok olur, oradaki "Rafa Ürün Ekle" ile
    /// rafa konur).</para>
    /// <para>Aynı fişe aynı anda gelen iki okutma, fiş satırını kilitleyen güncellemeyle sırayla çalışır.</para>
    /// </remarks>
    internal sealed class WmsShelfProcessService : IWmsShelfProcessService
    {
        private const string SequenceCode = "ShelfProcess";
        private const int MaxList = 2000;
        private const int MaxLines = 5000;
        private const int MaxQuantity = 100_000;
        private const int DescriptionLength = 500;

        private readonly WmsDbContext _context;
        private readonly WmsOperationLookup _lookup;
        private readonly IWmsStockService _stockService;
        private readonly IWmsCodeSequenceService _codeSequenceService;

        public WmsShelfProcessService(WmsDbContext context, WmsOperationLookup lookup, IWmsStockService stockService,
            IWmsCodeSequenceService codeSequenceService)
        {
            _context = context;
            _lookup = lookup;
            _stockService = stockService;
            _codeSequenceService = codeSequenceService;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // OKUMA
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<IReadOnlyList<WmsShelfProcessWarehouseOption>> GetWarehousesAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var warehouses = await _context.Set<WmsWarehouse>().AsNoTracking()
                .Where(w => w.CompanyId == companyId && w.IsActive)
                .OrderByDescending(w => w.IsDefault).ThenBy(w => w.WarehouseCode)
                .Select(w => new { w.WarehouseCode, w.UseShelf, w.StoreCode, w.IsDefault })
                .ToListAsync(cancellationToken);
            var names = await _context.GetWarehouseDescriptionsAsync(companyId, warehouses.Select(w => w.WarehouseCode).ToList(), cancellationToken);
            return warehouses
                .Select(w => new WmsShelfProcessWarehouseOption(w.WarehouseCode, names.Describe(w.WarehouseCode) ?? w.WarehouseCode,
                    w.UseShelf, !string.IsNullOrEmpty(w.StoreCode), w.IsDefault))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<WmsShelfProcessListResponse> GetListAsync(WmsShelfProcessListRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var type = RequireType(request.ProcessCode);
            var lines = _context.Set<WmsShelfProcessLine>().AsNoTracking();
            var query = _context.Set<WmsShelfProcess>().AsNoTracking()
                .Where(p => p.CompanyId == request.CompanyId && p.ProcessCode == type.Code);

            // Tarihler Türkiye günüdür, kayıt UTC'dir
            if (request.StartDate is { } start)
            {
                var from = WmsTime.TurkeyToUtc(start.ToDateTime(TimeOnly.MinValue));
                query = query.Where(p => p.CreatedDate >= from);
            }
            if (request.EndDate is { } end)
            {
                var to = WmsTime.TurkeyToUtc(end.AddDays(1).ToDateTime(TimeOnly.MinValue));
                query = query.Where(p => p.CreatedDate < to);
            }
            var number = WmsOperationLookup.Clean(request.ProcessNumber, 50);
            if (number is not null)
                query = query.Where(p => p.ProcessNumber.Contains(number));
            if (request.IsCompleted is { } completed)
                query = query.Where(p => p.IsCompleted == completed);
            if (request.HasProduct is { } hasProduct)
                query = query.Where(p => lines.Any(l => l.ShelfProcessId == p.Id) == hasProduct);

            var total = await query.CountAsync(cancellationToken);
            var found = await query
                .OrderByDescending(p => p.CreatedDate)
                .Take(MaxList)
                .Select(p => new
                {
                    Process = p,
                    LineCount = lines.Count(l => l.ShelfProcessId == p.Id),
                    TotalQuantity = lines.Where(l => l.ShelfProcessId == p.Id).Sum(l => (int?)l.Quantity) ?? 0
                })
                .ToListAsync(cancellationToken);

            var rows = await ToRowsAsync(request.CompanyId, found.Select(f => (f.Process, f.LineCount, f.TotalQuantity)).ToList(), cancellationToken);
            return new WmsShelfProcessListResponse(rows, total);
        }

        /// <inheritdoc />
        public Task<string?> GetProcessCodeAsync(Guid companyId, Guid processId, CancellationToken cancellationToken = default) =>
            _context.Set<WmsShelfProcess>().AsNoTracking()
                .Where(p => p.CompanyId == companyId && p.Id == processId)
                .Select(p => (string?)p.ProcessCode)
                .FirstOrDefaultAsync(cancellationToken);

        /// <inheritdoc />
        public Task<WmsShelfProcessDetail> GetAsync(WmsShelfProcessGetRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            return BuildDetailAsync(request.CompanyId, request.Id, null, cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // BAŞLIK
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsShelfProcessDetail> SaveAsync(WmsShelfProcessSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var type = RequireType(request.ProcessCode);
            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            CheckScope(warehouse, type.FromWarehouses, "Depo");
            if (type.Kind != WmsShelfProcessKind.WarehouseTransfer && !warehouse.UseShelf)
                throw WmsErrors.ShelfProcessNoShelfInWarehouse(warehouse.WarehouseCode);

            WmsWarehouse? target = null;
            if (type.HasToWarehouse)
            {
                if (string.IsNullOrWhiteSpace(request.ToWarehouseCode))
                    throw WmsErrors.ShelfProcessInvalid("Hedef depo seçilmelidir.");
                target = await _lookup.GetWarehouseAsync(request.CompanyId, request.ToWarehouseCode, cancellationToken);
                if (target.WarehouseCode == warehouse.WarehouseCode)
                    throw WmsErrors.ShelfProcessInvalid("Hedef depo, çıkış deposundan farklı olmalıdır.");
                CheckScope(target, type.ToWarehouses, "Hedef depo");
            }

            var posts = type.AllowsStockToggle ? request.PostsWarehouseStock : type.PostsWarehouseStock;
            var description = WmsOperationLookup.Clean(request.Description, DescriptionLength);
            var internalDescription = WmsOperationLookup.Clean(request.InternalDescription, DescriptionLength);

            var id = await _lookup.InTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;
                if (request.Id is not { } existingId)
                {
                    var number = await _codeSequenceService.NextNumberAsync(request.CompanyId, SequenceCode, userId, ct);
                    var created = new WmsShelfProcess
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = request.CompanyId,
                        ProcessCode = type.Code,
                        ProcessNumber = $"1-RF-{number.ToString(CultureInfo.InvariantCulture)}",
                        OfficeCode = warehouse.OfficeCode,
                        WarehouseCode = warehouse.WarehouseCode,
                        ToOfficeCode = target?.OfficeCode,
                        ToWarehouseCode = target?.WarehouseCode,
                        Description = description,
                        InternalDescription = internalDescription,
                        PostsWarehouseStock = posts,
                        IsCompleted = false,
                        CreatedUserId = userId,
                        LastUpdatedUserId = userId,
                        CreatedDate = now,
                        UpdatedDate = now
                    };
                    _context.Add(created);
                    return created.Id;
                }

                var process = await LockAsync(request.CompanyId, existingId, userId, ct);
                if (process.ProcessCode != type.Code)
                    throw WmsErrors.ShelfProcessInvalid("Fiş bu işleme ait değil.");

                // Satırlar stoğa yazılmıştır: depo, hedef ve stok seçimi satır varken değişmez
                var changesStock = process.WarehouseCode != warehouse.WarehouseCode
                                   || process.ToWarehouseCode != target?.WarehouseCode
                                   || process.PostsWarehouseStock != posts;
                if (changesStock && await _context.Set<WmsShelfProcessLine>().AnyAsync(l => l.ShelfProcessId == process.Id, ct))
                    throw WmsErrors.ShelfProcessHasLines;

                process.OfficeCode = warehouse.OfficeCode;
                process.WarehouseCode = warehouse.WarehouseCode;
                process.ToOfficeCode = target?.OfficeCode;
                process.ToWarehouseCode = target?.WarehouseCode;
                process.PostsWarehouseStock = posts;
                process.Description = description;
                process.InternalDescription = internalDescription;
                return process.Id;
            }, cancellationToken);

            return await BuildDetailAsync(request.CompanyId, id, request.Id is null ? "İşlem oluşturuldu." : "Başlık kaydedildi.", cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SATIRLAR
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsShelfProcessDetail> AddLineAsync(WmsShelfProcessAddLineRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Quantity < 1 || request.Quantity > MaxQuantity)
                throw WmsErrors.ShelfProcessInvalid($"Miktar 1 ile {MaxQuantity.ToString("N0", Tr)} arasında olmalıdır.");
            var scanned = await _lookup.ResolveBarcodeAsync(request.CompanyId, request.Barcode, cancellationToken);
            // Koli barkodu içindeki adetle çarpılır
            var quantity = (long)request.Quantity * scanned.Multiplier;
            if (quantity > MaxQuantity)
                throw WmsErrors.ShelfProcessInvalid($"Miktar en çok {MaxQuantity.ToString("N0", Tr)} olabilir.");

            var message = await _lookup.InTransactionAsync(async ct =>
            {
                var process = await LockAsync(request.CompanyId, request.ProcessId, userId, ct);
                var type = RequireType(process.ProcessCode);
                if (type.OnlyWholeShelf)
                    throw WmsErrors.ShelfProcessInvalid("Bu işlemde ürün okutulmaz; raf okutulunca bütün ürünleri eklenir.");
                var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, process.WarehouseCode, ct);
                var (shelf, toShelf) = await ResolveShelvesAsync(type, warehouse, request.Shelf, request.ToShelf, ct);

                var effect = new LineEffect(shelf, toShelf, scanned.Key, scanned.Barcode, (int)quantity);
                var merged = await MergeLinesAsync(process, [effect], userId, ct);
                await ApplyAsync(process, type, [effect], reverse: false, userId, ct);
                return LineMessage(type, effect, merged[0]);
            }, cancellationToken);

            return await BuildDetailAsync(request.CompanyId, request.ProcessId, message, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsShelfProcessDetail> AddShelfAsync(WmsShelfProcessAddShelfRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var message = await _lookup.InTransactionAsync(async ct =>
            {
                var process = await LockAsync(request.CompanyId, request.ProcessId, userId, ct);
                var type = RequireType(process.ProcessCode);
                if (!type.AllowsWholeShelf)
                    throw WmsErrors.ShelfProcessInvalid("Bu işlemde raf toplu eklenmez; ürün okutulur.");
                var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, process.WarehouseCode, ct);
                var (shelf, toShelf) = await ResolveShelvesAsync(type, warehouse, request.Shelf, request.ToShelf, ct);

                var stock = await _lookup.GetShelfStockAsync(request.CompanyId, warehouse.WarehouseCode, null, shelf, ct);
                if (stock.Count == 0)
                    throw WmsErrors.ShelfProcessShelfEmpty(shelf!);

                var effects = stock
                    .OrderBy(s => s.Key.ItemCode, StringComparer.Ordinal)
                    .ThenBy(s => s.Key.ColorCode, StringComparer.Ordinal)
                    .ThenBy(s => s.Key.ItemDim1Code, StringComparer.Ordinal)
                    .Select(s => new LineEffect(shelf, toShelf, s.Key, null, s.Quantity))
                    .ToList();
                await MergeLinesAsync(process, effects, userId, ct);
                await ApplyAsync(process, type, effects, reverse: false, userId, ct);

                var total = effects.Sum(e => e.Quantity).ToString("N0", Tr);
                return type.Kind == WmsShelfProcessKind.ShelfTransfer
                    ? $"{shelf} rafındaki {effects.Count} ürün ({total} adet) {toShelf} rafına taşındı."
                    : $"{shelf} rafı boşaltıldı: {effects.Count} ürün, {total} adet.";
            }, cancellationToken);

            return await BuildDetailAsync(request.CompanyId, request.ProcessId, message, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsShelfProcessDetail> DeleteLineAsync(WmsShelfProcessLineRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _lookup.InTransactionAsync(async ct =>
            {
                var process = await LockAsync(request.CompanyId, request.ProcessId, userId, ct);
                var type = RequireType(process.ProcessCode);
                var line = await _context.Set<WmsShelfProcessLine>()
                               .FirstOrDefaultAsync(l => l.Id == request.LineId && l.ShelfProcessId == process.Id, ct)
                           ?? throw WmsErrors.ShelfProcessLineNotFound;

                // Satırın stoğa etkisi geri alınır (rafa konan geri alınır, raftan alınan rafa döner)
                await ApplyAsync(process, type, [EffectOf(line)], reverse: true, userId, ct);
                _context.Remove(line);
                return true;
            }, cancellationToken);

            return await BuildDetailAsync(request.CompanyId, request.ProcessId, "Satır silindi.", cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TAMAMLAMA
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsShelfProcessDetail> CompleteAsync(WmsShelfProcessCompleteRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var message = await _lookup.InTransactionAsync(async ct =>
            {
                var process = await LockAsync(request.CompanyId, request.ProcessId, userId, ct);
                var type = RequireType(process.ProcessCode);
                var lines = await _context.Set<WmsShelfProcessLine>().AsNoTracking()
                    .Where(l => l.ShelfProcessId == process.Id)
                    .ToListAsync(ct);
                if (lines.Count == 0)
                    throw WmsErrors.ShelfProcessNoLines;

                // Fiş stok hareketinden önce kapanır: hareket kendi kaydını yaparken fişin değişikliği de yazılır
                process.IsCompleted = true;
                process.CompletedDate = DateTime.UtcNow;
                process.CompletedUserId = userId;

                return type.Kind switch
                {
                    WmsShelfProcessKind.Count => await CompleteCountAsync(process, type, lines, userId, ct),
                    WmsShelfProcessKind.WarehouseTransfer => await CompleteTransferAsync(process, lines, userId, ct),
                    _ => "İşlem tamamlandı."
                };
            }, cancellationToken);

            return await BuildDetailAsync(request.CompanyId, request.ProcessId, message, cancellationToken);
        }

        /// <summary>Okutulan rafların stoğunu sayıma eşitler.</summary>
        private async Task<string> CompleteCountAsync(WmsShelfProcess process, WmsShelfProcessType type, List<WmsShelfProcessLine> lines,
            Guid userId, CancellationToken ct)
        {
            var counted = lines
                .GroupBy(l => (Shelf: l.ShelfCode!, Key: KeyOf(l)))
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
            var shelves = counted.Keys.Select(k => k.Shelf).Distinct(StringComparer.Ordinal).ToList();
            var current = await GetShelfBalancesAsync(process.CompanyId, process.WarehouseCode, shelves, ct);

            // Komple sayımda rafta olup okutulmayan ürün sıfırlanır; ürün bazında sayımda yalnız okutulanlar eşitlenir
            var keys = type.CountsWholeShelf ? counted.Keys.Union(current.Keys).ToList() : counted.Keys.ToList();
            var diffs = keys
                .Select(k => (Shelf: k.Shelf, k.Key, Diff: counted.GetValueOrDefault(k) - current.GetValueOrDefault(k)))
                .Where(d => d.Diff != 0)
                .OrderBy(d => d.Shelf, StringComparer.Ordinal)
                .ThenBy(d => d.Key.ItemCode, StringComparer.Ordinal)
                .ThenBy(d => d.Key.ColorCode, StringComparer.Ordinal)
                .ThenBy(d => d.Key.ItemDim1Code, StringComparer.Ordinal)
                .ToList();
            if (diffs.Count == 0)
                return "İşlem tamamlandı: sayım raf stoğuyla aynı, fark yok.";

            if (process.PostsWarehouseStock)
            {
                await PostAsync(process, WmsStockProcessCodes.Count, diffs.Select(d =>
                    StockLine(d.Diff > 0 ? WmsStockTransType.In : WmsStockTransType.Out, process.WarehouseCode,
                        new LineEffect(d.Shelf, null, d.Key, null, Math.Abs(d.Diff)), d.Shelf)), userId, ct);
            }
            else
            {
                await MoveAsync(process, diffs.Select(d =>
                    MoveLine(new LineEffect(d.Shelf, null, d.Key, null, Math.Abs(d.Diff)),
                        from: d.Diff > 0 ? null : d.Shelf, to: d.Diff > 0 ? d.Shelf : null)), userId, ct);
            }

            var plus = diffs.Where(d => d.Diff > 0).Sum(d => d.Diff).ToString("N0", Tr);
            var minus = diffs.Where(d => d.Diff < 0).Sum(d => -d.Diff).ToString("N0", Tr);
            return $"İşlem tamamlandı: {diffs.Count} üründe fark stoğa işlendi (+{plus} / -{minus} adet).";
        }

        /// <summary>Raftan alınan ürünlerin depo stoğunu hedef depoya geçirir.</summary>
        private async Task<string> CompleteTransferAsync(WmsShelfProcess process, List<WmsShelfProcessLine> lines, Guid userId, CancellationToken ct)
        {
            var toWarehouse = process.ToWarehouseCode
                              ?? throw WmsErrors.ShelfProcessInvalid("Hedef depo seçilmemiş; başlıkta hedef depoyu seçip kaydedin.");
            var totals = lines
                .GroupBy(KeyOf)
                .Select(g => new LineEffect(null, null, g.Key, null, g.Sum(l => l.Quantity)))
                .OrderBy(e => e.Key.ItemCode, StringComparer.Ordinal)
                .ThenBy(e => e.Key.ColorCode, StringComparer.Ordinal)
                .ThenBy(e => e.Key.ItemDim1Code, StringComparer.Ordinal)
                .ToList();

            var postLines = totals.SelectMany(e => new[]
            {
                StockLine(WmsStockTransType.Out, process.WarehouseCode, e, null),
                StockLine(WmsStockTransType.In, toWarehouse, e, null) with { FromWarehouseCode = process.WarehouseCode }
            });
            await PostAsync(process, WmsStockProcessCodes.Transfer, postLines, userId, ct);

            var names = await _context.GetWarehouseDescriptionsAsync(process.CompanyId, [toWarehouse], ct);
            return $"İşlem tamamlandı: {totals.Sum(e => e.Quantity).ToString("N0", Tr)} adet ürün {names.Describe(toWarehouse) ?? toWarehouse} deposuna aktarıldı.";
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>Satırın ya da toplu eklemenin stoğa etkisi.</summary>
        private sealed record LineEffect(string? ShelfCode, string? ToShelfCode, WmsItemKey Key, string? Barcode, int Quantity);

        private static WmsItemKey KeyOf(WmsShelfProcessLine line) => new(line.ItemCode, line.ColorCode, line.ItemDim1Code);

        private static LineEffect EffectOf(WmsShelfProcessLine line) =>
            new(line.ShelfCode, line.ToShelfCode, KeyOf(line), line.Barcode, line.Quantity);

        private static WmsShelfProcessType RequireType(string? code) =>
            WmsShelfProcessCatalog.Find(code) ?? throw WmsErrors.ShelfProcessUnknownCode(code?.Trim() ?? string.Empty);

        /// <summary>Mağaza işlemlerinde depo mağazaya bağlı olmalı, merkeze iadede hedef merkez depo olmalı.</summary>
        private static void CheckScope(WmsWarehouse warehouse, WmsShelfProcessWarehouseScope scope, string label)
        {
            var isStore = !string.IsNullOrEmpty(warehouse.StoreCode);
            if (scope == WmsShelfProcessWarehouseScope.Store && !isStore)
                throw WmsErrors.ShelfProcessInvalid($"{label} bir mağaza deposu olmalıdır.");
            if (scope == WmsShelfProcessWarehouseScope.Office && isStore)
                throw WmsErrors.ShelfProcessInvalid($"{label} merkez depo olmalıdır (mağazaya bağlı olmayan depo).");
        }

        /// <summary>
        /// Fişin satırını kilitleyip okur: aynı fişe gelen eşzamanlı okutmalar sırayla çalışır. Tamamlanan fiş değişmez.
        /// </summary>
        private async Task<WmsShelfProcess> LockAsync(Guid companyId, Guid processId, Guid userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var affected = await _context.Set<WmsShelfProcess>()
                .Where(p => p.CompanyId == companyId && p.Id == processId)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(p => p.UpdatedDate, now)
                    .SetProperty(p => p.LastUpdatedUserId, userId), ct);
            if (affected == 0)
                throw WmsErrors.ShelfProcessNotFound;

            var process = await _context.Set<WmsShelfProcess>().FirstAsync(p => p.Id == processId, ct);
            if (process.IsCompleted)
                throw WmsErrors.ShelfProcessCompleted;
            return process;
        }

        /// <summary>Okutulan raf (rafsız depodan transferde raf yok) ve raflar arası transferde hedef raf.</summary>
        private async Task<(string? Shelf, string? ToShelf)> ResolveShelvesAsync(WmsShelfProcessType type, WmsWarehouse warehouse,
            string? shelfText, string? toShelfText, CancellationToken ct)
        {
            string? shelf = null;
            if (warehouse.UseShelf)
                shelf = (await _lookup.GetShelfAsync(warehouse.CompanyId, warehouse.WarehouseCode, shelfText, ct)).ShelfCode;
            else if (type.Kind != WmsShelfProcessKind.WarehouseTransfer)
                throw WmsErrors.ShelfProcessNoShelfInWarehouse(warehouse.WarehouseCode);

            string? toShelf = null;
            if (type.HasToShelf)
            {
                if (string.IsNullOrWhiteSpace(toShelfText))
                    throw WmsErrors.ShelfProcessInvalid("Hedef raf okutulmalıdır.");
                toShelf = (await _lookup.GetShelfAsync(warehouse.CompanyId, warehouse.WarehouseCode, toShelfText, ct)).ShelfCode;
                if (toShelf == shelf)
                    throw WmsErrors.ShelfProcessInvalid("Hedef raf, ürünün alındığı raftan farklı olmalıdır.");
            }

            return (shelf, toShelf);
        }

        /// <summary>
        /// Satırları ekler; aynı raf + hedef raf + varyant satırı varsa adedi artar. Dönen liste her etkinin satırdaki son adedidir.
        /// </summary>
        private async Task<List<int>> MergeLinesAsync(WmsShelfProcess process, IReadOnlyList<LineEffect> effects, Guid userId, CancellationToken ct)
        {
            var itemCodes = effects.Select(e => e.Key.ItemCode).Distinct().ToList();
            var existing = await _context.Set<WmsShelfProcessLine>()
                .Where(l => l.ShelfProcessId == process.Id && itemCodes.Contains(l.ItemCode))
                .ToListAsync(ct);
            var lineCount = await _context.Set<WmsShelfProcessLine>().CountAsync(l => l.ShelfProcessId == process.Id, ct);

            var now = DateTime.UtcNow;
            var result = new List<int>(effects.Count);
            foreach (var effect in effects)
            {
                var line = existing.FirstOrDefault(l => l.ShelfCode == effect.ShelfCode && l.ToShelfCode == effect.ToShelfCode
                                                        && KeyOf(l) == effect.Key);
                if (line is null)
                {
                    if (++lineCount > MaxLines)
                        throw WmsErrors.ShelfProcessInvalid($"Bir fişte en çok {MaxLines.ToString("N0", Tr)} satır olabilir; yeni işlem açın.");
                    line = new WmsShelfProcessLine
                    {
                        Id = Guid.NewGuid(),
                        ShelfProcessId = process.Id,
                        CompanyId = process.CompanyId,
                        ShelfCode = effect.ShelfCode,
                        ToShelfCode = effect.ToShelfCode,
                        ItemCode = effect.Key.ItemCode,
                        ColorCode = effect.Key.ColorCode,
                        ItemDim1Code = effect.Key.ItemDim1Code,
                        Barcode = effect.Barcode,
                        Quantity = 0,
                        CreatedUserId = userId,
                        CreatedDate = now
                    };
                    _context.Add(line);
                    existing.Add(line);
                }

                if (line.Quantity + effect.Quantity > MaxQuantity)
                    throw WmsErrors.ShelfProcessInvalid($"Bir satırın miktarı en çok {MaxQuantity.ToString("N0", Tr)} olabilir.");
                line.Quantity += effect.Quantity;
                line.Barcode ??= effect.Barcode;
                line.LastUpdatedUserId = userId;
                line.UpdatedDate = now;
                result.Add(line.Quantity);
            }

            return result;
        }

        /// <summary>Satırın stoğa etkisi; <paramref name="reverse"/> silinen satırın etkisini geri alır. Sayım satırı stoğa dokunmaz.</summary>
        private async Task ApplyAsync(WmsShelfProcess process, WmsShelfProcessType type, IReadOnlyList<LineEffect> effects, bool reverse,
            Guid userId, CancellationToken ct)
        {
            switch (type.Kind)
            {
                case WmsShelfProcessKind.ShelfIn:
                case WmsShelfProcessKind.ShelfOut:
                {
                    var putOnShelf = (type.Kind == WmsShelfProcessKind.ShelfIn) != reverse;
                    if (process.PostsWarehouseStock)
                    {
                        // Depo stoğu da değişir (sayım fazlası / eksiği)
                        await PostAsync(process, WmsStockProcessCodes.Count, effects.Select(e =>
                            StockLine(putOnShelf ? WmsStockTransType.In : WmsStockTransType.Out, process.WarehouseCode, e, e.ShelfCode)), userId, ct);
                    }
                    else
                    {
                        // Yalnız raf: rafsız stoktan rafa ya da raftan rafsız stoğa
                        await MoveAsync(process, effects.Select(e =>
                            MoveLine(e, from: putOnShelf ? null : e.ShelfCode, to: putOnShelf ? e.ShelfCode : null)), userId, ct);
                    }
                    return;
                }
                case WmsShelfProcessKind.ShelfTransfer:
                    await MoveAsync(process, effects.Select(e =>
                        MoveLine(e, from: reverse ? e.ToShelfCode : e.ShelfCode, to: reverse ? e.ShelfCode : e.ToShelfCode)), userId, ct);
                    return;
                case WmsShelfProcessKind.WarehouseTransfer:
                {
                    // Raftan alınan ürün tamamlanana kadar çıkış deposunun rafsız stoğunda bekler
                    var shelved = effects.Where(e => e.ShelfCode is not null).ToList();
                    if (shelved.Count > 0)
                        await MoveAsync(process, shelved.Select(e =>
                            MoveLine(e, from: reverse ? null : e.ShelfCode, to: reverse ? e.ShelfCode : null)), userId, ct);
                    return;
                }
                case WmsShelfProcessKind.Count:
                default:
                    return;
            }
        }

        private async Task PostAsync(WmsShelfProcess process, string stockProcessCode, IEnumerable<WmsStockPostLine> lines, Guid userId,
            CancellationToken ct)
        {
            var list = lines.ToList();
            if (list.Count == 0)
                return;
            await _stockService.PostAsync(
                new WmsStockPostRequest(process.CompanyId, stockProcessCode, WmsApplicationCodes.ShelfProcess, process.Id, list)
                {
                    DocumentNumber = process.ProcessNumber,
                    ShelfReferenceType = WmsShelfReferenceType.ShelfProcess
                }, userId, ct);
        }

        private async Task MoveAsync(WmsShelfProcess process, IEnumerable<WmsShelfMoveLine> lines, Guid userId, CancellationToken ct)
        {
            var list = lines.ToList();
            if (list.Count == 0)
                return;
            await _stockService.MoveOnShelvesAsync(
                new WmsShelfMoveRequest(process.CompanyId, process.WarehouseCode, list)
                {
                    ReferenceType = WmsShelfReferenceType.ShelfProcess,
                    ReferenceId = process.Id,
                    Note = process.ProcessNumber
                }, userId, ct);
        }

        private static WmsStockPostLine StockLine(WmsStockTransType direction, string warehouseCode, LineEffect effect, string? shelfCode) =>
            new(direction, warehouseCode, effect.Key.ItemCode, effect.Quantity)
            {
                ColorCode = effect.Key.ColorCode,
                ItemDim1Code = effect.Key.ItemDim1Code,
                ShelfCode = shelfCode,
                Barcode = effect.Barcode
            };

        private static WmsShelfMoveLine MoveLine(LineEffect effect, string? from, string? to) =>
            new(effect.Key.ItemCode, effect.Quantity)
            {
                FromShelfCode = from,
                ToShelfCode = to,
                ColorCode = effect.Key.ColorCode,
                ItemDim1Code = effect.Key.ItemDim1Code,
                Barcode = effect.Barcode
            };

        /// <summary>Rafların ürün başına stoğu (sıfır olmayanlar; eksiye düşmüş raf da sayıma eşitlenir).</summary>
        private async Task<Dictionary<(string Shelf, WmsItemKey Key), int>> GetShelfBalancesAsync(Guid companyId, string warehouseCode,
            IReadOnlyCollection<string> shelves, CancellationToken ct)
        {
            var rows = await _context.Set<WmsShelfStock>().AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.WarehouseCode == warehouseCode && shelves.Contains(s.ShelfCode))
                .GroupBy(s => new { s.ShelfCode, s.ItemCode, s.ColorCode, s.ItemDim1Code })
                .Select(g => new { g.Key.ShelfCode, g.Key.ItemCode, g.Key.ColorCode, g.Key.ItemDim1Code, Quantity = g.Sum(s => s.In_Quantity - s.Out_Quantity) })
                .ToListAsync(ct);
            return rows
                .Where(r => r.Quantity != 0)
                .ToDictionary(r => (r.ShelfCode, new WmsItemKey(r.ItemCode, r.ColorCode, r.ItemDim1Code)), r => (int)r.Quantity);
        }

        private static string LineMessage(WmsShelfProcessType type, LineEffect effect, int lineQuantity)
        {
            var quantity = effect.Quantity.ToString("N0", Tr);
            var label = effect.Key.Label;
            return type.Kind switch
            {
                WmsShelfProcessKind.ShelfIn => $"{label}: {quantity} adet {effect.ShelfCode} rafına eklendi.",
                WmsShelfProcessKind.ShelfOut => $"{label}: {quantity} adet {effect.ShelfCode} rafından çıkarıldı.",
                WmsShelfProcessKind.ShelfTransfer => $"{label}: {quantity} adet {effect.ShelfCode} → {effect.ToShelfCode} taşındı.",
                WmsShelfProcessKind.Count => $"{label}: {effect.ShelfCode} rafında sayılan {lineQuantity.ToString("N0", Tr)} adet.",
                _ => effect.ShelfCode is null
                    ? $"{label}: {quantity} adet eklendi."
                    : $"{label}: {quantity} adet {effect.ShelfCode} rafından alındı."
            };
        }

        private async Task<List<WmsShelfProcessRow>> ToRowsAsync(Guid companyId,
            IReadOnlyList<(WmsShelfProcess Process, int LineCount, int TotalQuantity)> items, CancellationToken ct)
        {
            if (items.Count == 0)
                return [];
            var warehouses = await _context.GetWarehouseDescriptionsAsync(companyId,
                WmsDescriptionLookups.DistinctCodes(items.SelectMany(i => new[] { i.Process.WarehouseCode, i.Process.ToWarehouseCode })), ct);
            var users = await _context.GetUserNamesAsync(items.Select(i => i.Process.CreatedUserId).Distinct().ToList(), ct);
            return items.Select(i => new WmsShelfProcessRow(
                    i.Process.Id,
                    i.Process.ProcessCode,
                    i.Process.ProcessNumber,
                    i.Process.WarehouseCode,
                    warehouses.Describe(i.Process.WarehouseCode),
                    i.Process.ToWarehouseCode,
                    warehouses.Describe(i.Process.ToWarehouseCode),
                    i.Process.Description,
                    i.Process.InternalDescription,
                    i.Process.PostsWarehouseStock,
                    i.Process.IsCompleted,
                    i.LineCount,
                    i.TotalQuantity,
                    users.Describe(i.Process.CreatedUserId),
                    i.Process.CreatedDate,
                    i.Process.CompletedDate))
                .ToList();
        }

        private async Task<WmsShelfProcessDetail> BuildDetailAsync(Guid companyId, Guid processId, string? message, CancellationToken ct)
        {
            var process = await _context.Set<WmsShelfProcess>().AsNoTracking()
                              .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.Id == processId, ct)
                          ?? throw WmsErrors.ShelfProcessNotFound;
            var lines = await _context.Set<WmsShelfProcessLine>().AsNoTracking()
                .Where(l => l.ShelfProcessId == processId)
                .OrderByDescending(l => l.UpdatedDate).ThenBy(l => l.ShelfCode).ThenBy(l => l.ItemCode)
                .ToListAsync(ct);
            var items = await _lookup.DescribeAsync(companyId, lines.Select(KeyOf), ct);
            var row = (await ToRowsAsync(companyId, [(process, lines.Count, lines.Sum(l => l.Quantity))], ct))[0];

            string? completedUser = null;
            if (process.CompletedUserId is { } completedUserId)
                completedUser = (await _context.GetUserNamesAsync([completedUserId], ct)).Describe(completedUserId);

            var views = lines
                .Select(l => new WmsShelfProcessLineView(l.Id, l.ShelfCode, l.ToShelfCode, items[KeyOf(l)], l.Barcode, l.Quantity, l.UpdatedDate))
                .ToList();
            return new WmsShelfProcessDetail(row, views, completedUser) { Message = message };
        }
    }
}
