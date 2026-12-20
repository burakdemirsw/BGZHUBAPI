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
    /// <see cref="IWmsInnerDocumentService"/> implementasyonu (Nebim iç fişi: depoya giriş, depodan çıkış, depolar arası transfer).
    /// </summary>
    /// <remarks>
    /// <para>Fiş taslak tutulmaz: kaydedilince tamamlanır. Numara (<c>1-{işlem tipi}-{sıra}</c>, sıra işlem tipi başına), başlık,
    /// satırlar ve stok hareketleri tek veritabanı işlemindedir; stok yetmeyen satır olursa fiş de numara da geri alınır.</para>
    /// <para>Stok hareketinin türü transferde TRF, girişte / çıkışta INN'dir; fişin işlem tipi (CI, CO, SCRAP…) hareketin
    /// <c>InnerProcessCode</c>'unda kalır. Raf, fiş satırında değil raf hareketindedir (Nebim'deki gibi fiş depo seviyesindedir):
    /// raf hareketi fişe <c>ReferenceId = InnerHeaderId</c> ile bağlıdır.</para>
    /// <para>Seçilebilen işlem tipleri tablodan gelir (WmsInnerProcess: türü tutan, stoğu değiştiren, aktif). Set birleştirme /
    /// çözme ürünün kendisini değiştirdiği için bu fişle yapılmaz.</para>
    /// </remarks>
    internal sealed class WmsInnerDocumentService : IWmsInnerDocumentService
    {
        private const string Lang = WmsDefaults.LangCode;
        private const string SequencePrefix = "Inner-";
        private const int MaxLines = 500;
        private const int MaxQuantity = 100_000;
        private const int MaxList = 500;
        private const int MaxSearchResults = 20;
        private const int DefaultListDays = 90;

        /// <summary>Set (takım) birleştirme / çözme: ürünü değiştirir, düz stok hareketi değildir; kendi ekranı yazılınca açılır.</summary>
        private static readonly HashSet<string> UnsupportedProcessCodes = new(StringComparer.OrdinalIgnoreCase) { "LINK", "ULINK" };

        private readonly WmsDbContext _context;
        private readonly WmsOperationLookup _lookup;
        private readonly IWmsStockService _stockService;
        private readonly IWmsCodeSequenceService _codeSequenceService;

        public WmsInnerDocumentService(WmsDbContext context, WmsOperationLookup lookup, IWmsStockService stockService,
            IWmsCodeSequenceService codeSequenceService)
        {
            _context = context;
            _lookup = lookup;
            _stockService = stockService;
            _codeSequenceService = codeSequenceService;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TANIMLAR VE ÜRÜN ARAMA
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<IReadOnlyList<WmsInnerWarehouseOption>> GetWarehousesAsync(WmsInnerWarehousesRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var warehouses = await _context.Set<WmsWarehouse>().AsNoTracking()
                .Where(w => w.CompanyId == request.CompanyId && w.IsActive)
                .OrderByDescending(w => w.IsDefault).ThenBy(w => w.WarehouseCode)
                .Select(w => new { w.WarehouseCode, w.UseShelf, w.IsDefault })
                .ToListAsync(cancellationToken);
            // Depo adı ortak haritadan (adın durduğu yer orada değişir)
            var names = await _context.GetWarehouseDescriptionsAsync(request.CompanyId,
                warehouses.Select(w => w.WarehouseCode).ToList(), cancellationToken);
            return warehouses
                .Select(w => new WmsInnerWarehouseOption(w.WarehouseCode, names.Describe(w.WarehouseCode) ?? w.WarehouseCode, w.UseShelf, w.IsDefault))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<WmsInnerProcessOption>> GetProcessesAsync(WmsInnerProcessesRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var transType = RequireTransType(request.TransType);
            var codes = (await _context.Set<WmsInnerProcess>().AsNoTracking()
                    .Where(p => p.TransTypeCode == (byte)transType && p.IsStockAffecting && p.IsActive)
                    .Select(p => p.InnerProcessCode)
                    .ToListAsync(cancellationToken))
                .Where(c => !UnsupportedProcessCodes.Contains(c))
                .OrderBy(c => c, StringComparer.Ordinal)
                .ToList();
            var names = await GetProcessDescriptionsAsync(codes, cancellationToken);
            return codes.Select(c => new WmsInnerProcessOption(c, names.Describe(c) ?? c)).ToList();
        }

        /// <inheritdoc />
        public async Task<WmsInnerItemFindResponse> FindItemAsync(WmsInnerItemFindRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            var text = WmsOperationLookup.Clean(request.Text, 101)
                       ?? throw WmsErrors.InnerDocumentInvalidRequest("Barkod, ürün kodu ya da ürün adı yazılmalıdır.");
            if (text.Length > 100)
                throw WmsErrors.InnerDocumentInvalidRequest("Aranan metin en çok 100 karakter olabilir.");

            // 1) Barkod: tek varyant (koli barkodunda içindeki adet)
            var barcode = await _context.Set<WmsItemBarcode>().AsNoTracking()
                .FirstOrDefaultAsync(b => b.CompanyId == request.CompanyId && b.Barcode == text, cancellationToken);
            if (barcode is not null)
            {
                var key = new WmsItemKey(barcode.ItemCode, barcode.ColorCode, barcode.ItemDim1Code);
                return new WmsInnerItemFindResponse(WmsInnerItemMatch.Barcode, Math.Max(barcode.Quantity, 1),
                    await GetStocksAsync(request.CompanyId, warehouse, [key], cancellationToken), []);
            }

            // 2) Ürün kodu: bütün varyantları (varyantı olmayan ürün renksiz / bedensiz tek satır)
            var itemCode = await _context.Set<WmsItem>().AsNoTracking()
                .Where(i => i.CompanyId == request.CompanyId && i.ItemCode == text)
                .Select(i => i.ItemCode)
                .FirstOrDefaultAsync(cancellationToken);
            if (itemCode is not null)
            {
                var keys = await GetVariantKeysAsync(request.CompanyId, itemCode, cancellationToken);
                return new WmsInnerItemFindResponse(WmsInnerItemMatch.ItemCode, 1,
                    await GetStocksAsync(request.CompanyId, warehouse, keys, cancellationToken), []);
            }

            // 3) Arama: kodunda ya da Türkçe adında geçen ürünler
            var byCode = await _context.Set<WmsItem>().AsNoTracking()
                .Where(i => i.CompanyId == request.CompanyId && i.ItemCode.Contains(text))
                .OrderBy(i => i.ItemCode)
                .Select(i => i.ItemCode)
                .Take(MaxSearchResults)
                .ToListAsync(cancellationToken);
            var byName = await _context.Set<WmsItemDescription>().AsNoTracking()
                .Where(d => d.CompanyId == request.CompanyId && d.LangCode == Lang && d.ItemDescription.Contains(text))
                .OrderBy(d => d.ItemCode)
                .Select(d => d.ItemCode)
                .Take(MaxSearchResults)
                .ToListAsync(cancellationToken);
            var found = byCode.Concat(byName).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxSearchResults).ToList();
            if (found.Count == 0)
                throw WmsErrors.InnerItemNotFound(text);

            var described = await _lookup.DescribeAsync(request.CompanyId, found.Select(c => new WmsItemKey(c, null, null)), cancellationToken);
            return new WmsInnerItemFindResponse(WmsInnerItemMatch.Search, 1, [],
                found.Select(c => described[new WmsItemKey(c, null, null)])
                    .Select(i => new WmsInnerItemOption(i.ItemCode, i.ItemDescription, i.ImageUrl))
                    .ToList());
        }

        /// <summary>Ürünün aktif varyantları renk, sonra beden sırasıyla (bedenin tanımdaki sırası); varyantı yoksa tek satır.</summary>
        private async Task<List<WmsItemKey>> GetVariantKeysAsync(Guid companyId, string itemCode, CancellationToken ct)
        {
            var variants = await _context.Set<WmsItemVariant>().AsNoTracking()
                .Where(v => v.CompanyId == companyId && v.ItemCode == itemCode && v.IsActive)
                .Select(v => new { v.ColorCode, v.ItemDim1Code })
                .ToListAsync(ct);
            if (variants.Count == 0)
                return [new WmsItemKey(itemCode, null, null)];

            var dimCodes = WmsDescriptionLookups.DistinctCodes(variants.Select(v => v.ItemDim1Code));
            var dimOrder = (await _context.Set<WmsItemDim1>().AsNoTracking()
                    .Where(d => d.CompanyId == companyId && dimCodes.Contains(d.ItemDim1Code))
                    .Select(d => new { d.ItemDim1Code, d.SortOrder })
                    .ToListAsync(ct))
                .GroupBy(d => d.ItemDim1Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().SortOrder, StringComparer.OrdinalIgnoreCase);

            return variants
                .OrderBy(v => v.ColorCode, StringComparer.Ordinal)
                .ThenBy(v => v.ItemDim1Code is not null && dimOrder.TryGetValue(v.ItemDim1Code, out var order) ? order : int.MaxValue)
                .ThenBy(v => v.ItemDim1Code, StringComparer.Ordinal)
                .Select(v => new WmsItemKey(itemCode, v.ColorCode, v.ItemDim1Code))
                .ToList();
        }

        /// <summary>Varyantların depodaki stoğu ve rafa konmamış kısmı.</summary>
        private async Task<List<WmsInnerVariantStock>> GetStocksAsync(Guid companyId, WmsWarehouse warehouse, IReadOnlyList<WmsItemKey> keys,
            CancellationToken ct)
        {
            var itemCodes = keys.Select(k => k.ItemCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var balances = await _context.Set<WmsWarehouseStock>().AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.WarehouseCode == warehouse.WarehouseCode && itemCodes.Contains(s.ItemCode))
                .GroupBy(s => new { s.ItemCode, s.ColorCode, s.ItemDim1Code })
                .Select(g => new { g.Key.ItemCode, g.Key.ColorCode, g.Key.ItemDim1Code, Quantity = g.Sum(s => s.In_Quantity - s.Out_Quantity) })
                .ToListAsync(ct);
            var shelved = warehouse.UseShelf
                ? await _lookup.GetShelfStockAsync(companyId, warehouse.WarehouseCode, itemCodes, null, ct)
                : [];
            var items = await _lookup.DescribeAsync(companyId, keys, ct);

            return keys.Select(key =>
            {
                var quantity = balances.Where(b => SameKey(key, b.ItemCode, b.ColorCode, b.ItemDim1Code)).Sum(b => b.Quantity);
                var onShelves = shelved.Where(s => SameKey(key, s.Key.ItemCode, s.Key.ColorCode, s.Key.ItemDim1Code)).Sum(s => s.Quantity);
                return new WmsInnerVariantStock(items[key], quantity, warehouse.UseShelf ? Math.Max(quantity - onShelves, 0) : quantity);
            }).ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // LİSTE VE DETAY
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<IReadOnlyList<WmsInnerDocumentSummary>> GetListAsync(WmsInnerDocumentListRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var transType = RequireTransType(request.TransType);
            var from = request.FromDate ?? Today().AddDays(-DefaultListDays);

            var query = _context.Set<WmsInnerHeader>().AsNoTracking()
                .Where(h => h.CompanyId == request.CompanyId && h.TransTypeCode == (byte)transType && h.DocumentDate >= from);
            var warehouseCode = WmsOperationLookup.Clean(request.WarehouseCode, 30);
            if (warehouseCode is not null)
                query = query.Where(h => h.WarehouseCode == warehouseCode || h.ToWarehouseCode == warehouseCode);

            var headers = await query.OrderByDescending(h => h.CreatedDate).Take(MaxList).ToListAsync(cancellationToken);
            return await SummarizeAsync(request.CompanyId, headers, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsInnerDocumentDetail> GetDetailAsync(WmsInnerDocumentActionRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var header = await _context.Set<WmsInnerHeader>().AsNoTracking()
                             .FirstOrDefaultAsync(h => h.Id == request.InnerHeaderId && h.CompanyId == request.CompanyId, cancellationToken)
                         ?? throw WmsErrors.InnerDocumentNotFound;
            if (request.TransType is { } transType && header.TransTypeCode != (byte)transType)
                throw WmsErrors.InnerDocumentNotFound;

            var lines = await _context.Set<WmsInnerLine>().AsNoTracking()
                .Where(l => l.InnerHeaderId == header.Id && l.CompanyId == request.CompanyId)
                .OrderBy(l => l.SortOrder)
                .ToListAsync(cancellationToken);
            var moves = await _context.Set<WmsShelfTransaction>().AsNoTracking()
                .Where(t => t.CompanyId == request.CompanyId && t.ReferenceId == header.Id)
                .OrderBy(t => t.MovementDate)
                .ToListAsync(cancellationToken);

            var keys = lines.Select(l => new WmsItemKey(l.ItemCode, l.ColorCode, l.ItemDim1Code))
                .Concat(moves.Select(m => new WmsItemKey(m.ItemCode, m.ColorCode, m.ItemDim1Code)));
            var items = await _lookup.DescribeAsync(request.CompanyId, keys, cancellationToken);
            var summary = (await SummarizeAsync(request.CompanyId, [header], cancellationToken))[0];

            return new WmsInnerDocumentDetail(
                summary,
                lines.Select(l => new WmsInnerDocumentLineView(l.SortOrder, items[new WmsItemKey(l.ItemCode, l.ColorCode, l.ItemDim1Code)],
                    l.Quantity, l.UsedBarcode, l.LineDescription)).ToList(),
                moves.Select(m => new WmsInnerShelfMovement(items[new WmsItemKey(m.ItemCode, m.ColorCode, m.ItemDim1Code)], m.WarehouseCode,
                    m.FromShelfCode, m.ToShelfCode, m.Quantity)).ToList());
        }

        private async Task<List<WmsInnerDocumentSummary>> SummarizeAsync(Guid companyId, IReadOnlyList<WmsInnerHeader> headers, CancellationToken ct)
        {
            if (headers.Count == 0)
                return [];

            var ids = headers.Select(h => h.Id).ToList();
            var totals = (await _context.Set<WmsInnerLine>().AsNoTracking()
                    .Where(l => l.CompanyId == companyId && ids.Contains(l.InnerHeaderId))
                    .GroupBy(l => l.InnerHeaderId)
                    .Select(g => new { Id = g.Key, Lines = g.Count(), Quantity = g.Sum(l => l.Quantity) })
                    .ToListAsync(ct))
                .ToDictionary(t => t.Id);
            var processes = await GetProcessDescriptionsAsync(WmsDescriptionLookups.DistinctCodes(headers.Select(h => h.InnerProcessCode)), ct);
            var warehouses = await _context.GetWarehouseDescriptionsAsync(companyId,
                WmsDescriptionLookups.DistinctCodes(headers.SelectMany(h => new[] { h.WarehouseCode, h.ToWarehouseCode })), ct);
            var users = await _context.GetUserNamesAsync(headers.Select(h => h.CreatedUserId).Distinct().ToList(), ct);

            return headers.Select(h =>
            {
                var total = totals.GetValueOrDefault(h.Id);
                return new WmsInnerDocumentSummary(
                    h.Id,
                    h.InnerNumber,
                    (WmsInnerTransType)h.TransTypeCode,
                    h.InnerProcessCode,
                    processes.Describe(h.InnerProcessCode),
                    (WmsInnerStatus)h.Status,
                    h.DocumentDate,
                    h.WarehouseCode,
                    warehouses.Describe(h.WarehouseCode),
                    h.ToWarehouseCode,
                    warehouses.Describe(h.ToWarehouseCode),
                    h.Description,
                    total?.Lines ?? 0,
                    total?.Quantity ?? 0,
                    users.Describe(h.CreatedUserId),
                    h.CreatedDate);
            }).ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // FİŞ KAYDI (STOĞA YAZAR)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsInnerDocumentDetail> CreateAsync(WmsInnerDocumentCreateRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var transType = RequireTransType(request.TransType);
            var isTransfer = transType == WmsInnerTransType.Transfer;
            if (request.Lines is not { Count: > 0 })
                throw WmsErrors.InnerDocumentInvalidRequest("Fişe en az bir ürün eklenmelidir.");
            if (request.Lines.Count > MaxLines)
                throw WmsErrors.InnerDocumentInvalidRequest($"Bir fişte en çok {MaxLines} satır olur.");

            var processCode = await RequireProcessAsync(transType, request.InnerProcessCode, cancellationToken);
            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            WmsWarehouse? toWarehouse = null;
            if (isTransfer)
            {
                if (string.IsNullOrWhiteSpace(request.ToWarehouseCode))
                    throw WmsErrors.InnerDocumentInvalidRequest("Giriş deposu seçilmelidir.");
                toWarehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.ToWarehouseCode, cancellationToken);
                if (string.Equals(toWarehouse.WarehouseCode, warehouse.WarehouseCode, StringComparison.OrdinalIgnoreCase))
                    throw WmsErrors.InnerDocumentInvalidRequest("Çıkış ve giriş deposu aynı olamaz.");
            }

            var today = Today();
            var documentDate = request.DocumentDate ?? today;
            if (documentDate > today)
                throw WmsErrors.InnerDocumentInvalidRequest("Fiş tarihi ileri bir gün olamaz.");
            var description = WmsOperationLookup.Clean(request.Description, 500);

            var lines = await NormalizeLinesAsync(request, warehouse, toWarehouse, cancellationToken);
            var itemTypes = await ValidateItemsAsync(request.CompanyId, lines, cancellationToken);

            var headerId = await _lookup.InTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;
                var operation = WmsTime.UtcToTurkey(now);
                var number = await _codeSequenceService.NextNumberAsync(request.CompanyId, SequencePrefix + processCode, userId, ct);

                var header = new WmsInnerHeader
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    TransTypeCode = (byte)transType,
                    InnerProcessCode = processCode,
                    InnerNumber = string.Format(CultureInfo.InvariantCulture, "1-{0}-{1}", processCode, number),
                    Status = (byte)WmsInnerStatus.Completed,
                    DocumentDate = documentDate,
                    OperationDate = DateOnly.FromDateTime(operation),
                    OperationTime = TimeOnly.FromDateTime(operation),
                    Description = description,
                    OfficeCode = warehouse.OfficeCode,
                    WarehouseCode = warehouse.WarehouseCode,
                    StoreCode = warehouse.StoreCode,
                    ToOfficeCode = toWarehouse?.OfficeCode,
                    ToWarehouseCode = toWarehouse?.WarehouseCode,
                    ToStoreCode = toWarehouse?.StoreCode,
                    CompletedDate = now,
                    // Transfer tek adımdır: giriş deposu malı aynı anda teslim almış sayılır.
                    TransferApprovedDate = isTransfer ? now : null,
                    TransferApprovedByUserId = isTransfer ? userId : null,
                    ApplicationCode = WmsApplicationCodes.Manual,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                _context.Add(header);
                // Satırların yabancı anahtarı başlığadır; modelde ilişki tanımlı olmadığından başlık önce yazılır.
                await _context.SaveChangesAsync(ct);

                for (var i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    _context.Add(new WmsInnerLine
                    {
                        Id = Guid.NewGuid(),
                        InnerHeaderId = header.Id,
                        CompanyId = request.CompanyId,
                        SortOrder = i + 1,
                        ItemTypeCode = itemTypes[line.Key.ItemCode],
                        ItemCode = line.Key.ItemCode,
                        ColorCode = line.Key.ColorCode,
                        ItemDim1Code = line.Key.ItemDim1Code,
                        UsedBarcode = line.Barcode,
                        Quantity = line.Quantity,
                        CostPrice = 0,
                        CostAmount = 0,
                        LineDescription = line.LineDescription,
                        CreatedUserId = userId,
                        LastUpdatedUserId = userId,
                        CreatedDate = now,
                        UpdatedDate = now
                    });
                }

                await _stockService.PostAsync(
                    new WmsStockPostRequest(request.CompanyId, isTransfer ? WmsStockProcessCodes.Transfer : WmsStockProcessCodes.Inner,
                        WmsApplicationCodes.Inner, header.Id, BuildStockLines(transType, warehouse, toWarehouse, lines))
                    {
                        DocumentNumber = header.InnerNumber,
                        DocumentDate = documentDate.ToDateTime(TimeOnly.FromDateTime(operation)),
                        InnerProcessCode = processCode,
                        ShelfReferenceType = WmsShelfReferenceType.Manual
                    },
                    userId, ct);

                return header.Id;
            }, cancellationToken);

            return await GetDetailAsync(new WmsInnerDocumentActionRequest(request.CompanyId, headerId), cancellationToken);
        }

        /// <summary>
        /// Giriş: depoya giriş (raf verilmişse rafa). Çıkış: depodan çıkış (raf verilmişse raftan, verilmemişse rafa konmamış stoktan).
        /// Transfer: çıkış deposundan çıkış + giriş deposuna çıkış depolu giriş.
        /// </summary>
        private static List<WmsStockPostLine> BuildStockLines(WmsInnerTransType transType, WmsWarehouse warehouse, WmsWarehouse? toWarehouse,
            IReadOnlyList<DocumentLine> lines)
        {
            var result = new List<WmsStockPostLine>(lines.Count * 2);
            foreach (var line in lines)
            {
                switch (transType)
                {
                    case WmsInnerTransType.In:
                        result.Add(StockLine(WmsStockTransType.In, warehouse.WarehouseCode, line, line.ShelfCode, fromWarehouseCode: null));
                        break;
                    case WmsInnerTransType.Out:
                        result.Add(StockLine(WmsStockTransType.Out, warehouse.WarehouseCode, line, line.ShelfCode, fromWarehouseCode: null));
                        break;
                    default:
                        var target = toWarehouse ?? throw WmsErrors.InnerDocumentInvalidRequest("Giriş deposu seçilmelidir.");
                        result.Add(StockLine(WmsStockTransType.Out, warehouse.WarehouseCode, line, line.ShelfCode, fromWarehouseCode: null));
                        result.Add(StockLine(WmsStockTransType.In, target.WarehouseCode, line, line.ToShelfCode, warehouse.WarehouseCode));
                        break;
                }
            }

            return result;
        }

        private static WmsStockPostLine StockLine(WmsStockTransType direction, string warehouseCode, DocumentLine line, string? shelfCode,
            string? fromWarehouseCode) => new(direction, warehouseCode, line.Key.ItemCode, line.Quantity)
        {
            ColorCode = line.Key.ColorCode,
            ItemDim1Code = line.Key.ItemDim1Code,
            ShelfCode = shelfCode,
            Barcode = line.Barcode,
            FromWarehouseCode = fromWarehouseCode,
            LineDescription = line.LineDescription
        };

        /// <summary>Satırları doğrular; raf kodu ya da barkodu deponun raf koduna çevrilir.</summary>
        private async Task<List<DocumentLine>> NormalizeLinesAsync(WmsInnerDocumentCreateRequest request, WmsWarehouse warehouse,
            WmsWarehouse? toWarehouse, CancellationToken ct)
        {
            var shelves = new Dictionary<(string Warehouse, string Shelf), string>();
            var result = new List<DocumentLine>(request.Lines.Count);
            for (var i = 0; i < request.Lines.Count; i++)
            {
                var line = request.Lines[i] ?? throw WmsErrors.InnerDocumentInvalidRequest($"{i + 1}. satır boş.");
                var label = $"{i + 1}. satır";
                if (line.Quantity is <= 0 or > MaxQuantity)
                    throw WmsErrors.InnerDocumentInvalidRequest($"{label}: adet 1 ile {MaxQuantity} arasında olmalıdır.");
                var itemCode = WmsOperationLookup.Clean(line.ItemCode, 101);
                if (itemCode is null || itemCode.Length > 100)
                    throw WmsErrors.InnerDocumentInvalidRequest($"{label}: ürün seçilmelidir.");

                var shelf = await ResolveShelfAsync(request.CompanyId, warehouse, line.ShelfCode, label, shelves, ct);
                var toShelf = toWarehouse is null ? null : await ResolveShelfAsync(request.CompanyId, toWarehouse, line.ToShelfCode, label, shelves, ct);

                result.Add(new DocumentLine(
                    new WmsItemKey(itemCode, WmsOperationLookup.Clean(line.ColorCode, 30), WmsOperationLookup.Clean(line.ItemDim1Code, 30)),
                    line.Quantity,
                    WmsOperationLookup.Clean(line.Barcode, 100),
                    shelf,
                    toShelf,
                    WmsOperationLookup.Clean(line.LineDescription, 500)));
            }

            return result;
        }

        private async Task<string?> ResolveShelfAsync(Guid companyId, WmsWarehouse warehouse, string? value, string label,
            Dictionary<(string Warehouse, string Shelf), string> cache, CancellationToken ct)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text))
                return null;
            if (!warehouse.UseShelf)
                throw WmsErrors.InnerDocumentInvalidRequest($"{label}: {warehouse.WarehouseCode} deposunda raf kullanılmıyor; raf boş bırakılmalıdır.");

            var cacheKey = (warehouse.WarehouseCode, text.ToUpperInvariant());
            if (!cache.TryGetValue(cacheKey, out var shelfCode))
            {
                shelfCode = (await _lookup.GetShelfAsync(companyId, warehouse.WarehouseCode, text, ct)).ShelfCode;
                cache[cacheKey] = shelfCode;
            }

            return shelfCode;
        }

        /// <summary>
        /// Ürünler tanımlı olmalı; varyantı olan üründe renk / beden onun varyantlarından biri, varyantı olmayanda boş olmalıdır.
        /// Kodlar tanımdaki yazılışına çevrilir. Dönüş: ürün tipi (fiş satırına yazılır).
        /// </summary>
        private async Task<Dictionary<string, byte>> ValidateItemsAsync(Guid companyId, List<DocumentLine> lines, CancellationToken ct)
        {
            var codes = lines.Select(l => l.Key.ItemCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var items = (await _context.Set<WmsItem>().AsNoTracking()
                    .Where(i => i.CompanyId == companyId && codes.Contains(i.ItemCode))
                    .Select(i => new { i.ItemCode, i.ItemTypeCode })
                    .ToListAsync(ct))
                .GroupBy(i => i.ItemCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var variants = (await _context.Set<WmsItemVariant>().AsNoTracking()
                    .Where(v => v.CompanyId == companyId && codes.Contains(v.ItemCode))
                    .Select(v => new { v.ItemCode, v.ColorCode, v.ItemDim1Code })
                    .ToListAsync(ct))
                .ToLookup(v => v.ItemCode, StringComparer.OrdinalIgnoreCase);

            for (var i = 0; i < lines.Count; i++)
            {
                var key = lines[i].Key;
                if (!items.TryGetValue(key.ItemCode, out var item))
                    throw WmsErrors.InnerItemNotFound(key.ItemCode);

                var itemVariants = variants[key.ItemCode].ToList();
                WmsItemKey canonical;
                if (itemVariants.Count == 0)
                {
                    if (key.ColorCode is not null || key.ItemDim1Code is not null)
                        throw WmsErrors.InnerVariantNotFound(key.Label);
                    canonical = new WmsItemKey(item.ItemCode, null, null);
                }
                else
                {
                    var variant = itemVariants.FirstOrDefault(v => WmsDescriptionLookups.SameCode(v.ColorCode, key.ColorCode)
                                                                   && WmsDescriptionLookups.SameCode(v.ItemDim1Code, key.ItemDim1Code))
                                  ?? throw WmsErrors.InnerVariantNotFound(key.Label);
                    canonical = new WmsItemKey(item.ItemCode, variant.ColorCode, variant.ItemDim1Code);
                }

                lines[i] = lines[i] with { Key = canonical };
            }

            return items.Values.ToDictionary(i => i.ItemCode, i => i.ItemTypeCode, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>İşlem tipi fişin türünü tutmalı, stoğu değiştirmeli ve aktif olmalıdır; tanımdaki yazılışı döner.</summary>
        private async Task<string> RequireProcessAsync(WmsInnerTransType transType, string? code, CancellationToken ct)
        {
            var value = code?.Trim();
            if (string.IsNullOrEmpty(value))
                throw WmsErrors.InnerDocumentInvalidRequest("İşlem tipi seçilmelidir.");
            if (UnsupportedProcessCodes.Contains(value))
                throw WmsErrors.InnerProcessUnavailable(value);

            return await _context.Set<WmsInnerProcess>().AsNoTracking()
                       .Where(p => p.InnerProcessCode == value && p.TransTypeCode == (byte)transType && p.IsStockAffecting && p.IsActive)
                       .Select(p => p.InnerProcessCode)
                       .FirstOrDefaultAsync(ct)
                   ?? throw WmsErrors.InnerProcessUnavailable(value);
        }

        private async Task<Dictionary<string, string>> GetProcessDescriptionsAsync(IReadOnlyCollection<string> codes, CancellationToken ct)
        {
            if (codes.Count == 0)
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return (await _context.Set<WmsInnerProcessDesc>().AsNoTracking()
                    .Where(d => d.LangCode == Lang && codes.Contains(d.InnerProcessCode))
                    .Select(d => new { d.InnerProcessCode, d.InnerProcessDescription })
                    .ToListAsync(ct))
                .GroupBy(d => d.InnerProcessCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().InnerProcessDescription, StringComparer.OrdinalIgnoreCase);
        }

        private static WmsInnerTransType RequireTransType(WmsInnerTransType transType) =>
            Enum.IsDefined(transType) ? transType : throw WmsErrors.InnerDocumentInvalidRequest("Fiş türü geçersiz.");

        private static DateOnly Today() => DateOnly.FromDateTime(WmsTime.UtcToTurkey(DateTime.UtcNow));

        private static bool SameKey(WmsItemKey key, string itemCode, string? colorCode, string? itemDim1Code) =>
            string.Equals(key.ItemCode, itemCode, StringComparison.OrdinalIgnoreCase)
            && WmsDescriptionLookups.SameCode(key.ColorCode, colorCode)
            && WmsDescriptionLookups.SameCode(key.ItemDim1Code, itemDim1Code);

        private sealed record DocumentLine(WmsItemKey Key, int Quantity, string? Barcode, string? ShelfCode, string? ToShelfCode, string? LineDescription);
    }
}
