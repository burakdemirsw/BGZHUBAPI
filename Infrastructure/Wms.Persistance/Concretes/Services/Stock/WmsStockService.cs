using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Stock;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Stock
{
    /// <summary>
    /// <see cref="IWmsStockService"/> implementasyonu. Anlık stok satırları ham sorguyla <c>UPDLOCK, HOLDLOCK</c> altında okunup
    /// değiştirilir (bkz. <see cref="WmsCodeSequenceService"/>): aynı ürüne aynı anda gelen iki çıkış sırayla çalışır, ikincisi
    /// birincinin düştüğü stoğu görür. Satır yoksa aralık kilidi aynı satırın iki kez açılmasını önler. Kilitler hep aynı sırayla
    /// alınır (depo, ürün, renk, beden, parti, raf), iki hareket birbirini beklemez.
    /// </summary>
    /// <remarks>
    /// Stok üç yerde durur ve birlikte değişir: hareket kaydı (WmsStock, WmsShelfTransactions), depo stoğu (WmsWarehouseStock) ve
    /// raf stoğu (WmsShelfStock). Raflı depoda rafa konmamış mal da depo stoğundadır: rafsız stok = depo stoğu − rafların toplamı.
    /// Raf belirtmeden depodan çıkış ve rafa yerleştirme rafsız stoktan düşer; böylece raftaki ürün toplanmadan sevk edilemez.
    /// İstisna Depo İşlemleri fişleridir (<see cref="WmsStockPostRequest.WarehouseOnly"/>): yalnız depo stoğu değişir, çıkış depo
    /// stoğunun tamamına bakar, raflar değişmez.
    /// </remarks>
    public sealed class WmsStockService : IWmsStockService
    {
        private readonly WmsDbContext _context;
        private readonly IWmsSystemUserProvider _systemUserProvider;

        public WmsStockService(WmsDbContext context, IWmsSystemUserProvider systemUserProvider)
        {
            _context = context;
            _systemUserProvider = systemUserProvider;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // DEPO HAREKETİ
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsStockPostResult> PostAsync(WmsStockPostRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var processCode = Required(request.ProcessCode, nameof(request.ProcessCode), 10);
            var applicationCode = Required(request.ApplicationCode, nameof(request.ApplicationCode), 10);
            var documentNumber = Optional(request.DocumentNumber, nameof(request.DocumentNumber), 100);
            var currAccCode = Optional(request.CurrAccCode, nameof(request.CurrAccCode), 30);
            var innerProcessCode = Optional(request.InnerProcessCode, nameof(request.InnerProcessCode), 10);
            if ((currAccCode is null) != (request.CurrAccTypeCode is null))
                throw WmsErrors.StockInvalidRequest("cari tipi ve cari kodu birlikte verilmelidir.");
            if (request.Lines is not { Count: > 0 })
                throw WmsErrors.StockInvalidRequest("en az bir satır gerekir.");

            var lines = request.Lines.Select(NormalizeLine).ToList();
            if (request.WarehouseOnly && lines.Any(l => l.ShelfCode is not null))
                throw WmsErrors.StockInvalidRequest("yalnız depo stoğunu değiştiren harekette raf verilemez.");
            var isCount = processCode == WmsStockProcessCodes.Count;
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);

            return await RunInTransactionAsync(async (added, ct) =>
            {
                var warehouseCodes = lines.Select(l => l.WarehouseCode)
                    .Concat(lines.Where(l => l.FromWarehouseCode is not null).Select(l => l.FromWarehouseCode!))
                    .ToList();
                var warehouses = await LoadWarehousesAsync(request.CompanyId, warehouseCodes, ct);
                await EnsureShelvesAsync(request.CompanyId, warehouses,
                    lines.Where(l => l.ShelfCode is not null).Select(l => (l.WarehouseCode, l.ShelfCode!)), ct);
                var itemTypes = await LoadItemTypesAsync(request.CompanyId, lines.Select(l => l.Key.ItemCode), ct);

                var now = DateTime.UtcNow;
                var operation = WmsTime.UtcToTurkey(now);
                var document = request.DocumentDate ?? operation;
                var stockIds = new List<Guid>();
                var shelfIds = new List<Guid>();

                // Kilit sırası sabit: iki hareket aynı ürünleri ters sırayla kilitleyip birbirini beklemesin.
                foreach (var line in lines.OrderBy(l => l.WarehouseCode, StringComparer.Ordinal)
                             .ThenBy(l => l.Key.ItemCode, StringComparer.Ordinal)
                             .ThenBy(l => l.Key.ColorCode, StringComparer.Ordinal)
                             .ThenBy(l => l.Key.ItemDim1Code, StringComparer.Ordinal)
                             .ThenBy(l => l.Key.BatchCode, StringComparer.Ordinal)
                             .ThenBy(l => l.ShelfCode, StringComparer.Ordinal))
                {
                    var warehouse = warehouses[line.WarehouseCode];
                    var isIn = line.Direction == WmsStockTransType.In;
                    var check = !isIn && !warehouse.PermitNegativeStock;

                    // Raf verilmeyen çıkış rafsız stoktan düşer (raftaki ürün önce raftan alınmalı); yalnız depo stoğunu
                    // değiştiren hareket (WarehouseOnly) depo stoğunun tamamına bakar.
                    var unshelvedOnly = check && line.ShelfCode is null && warehouse.UseShelf && !request.WarehouseOnly;
                    var available = await ChangeWarehouseStockAsync(request.CompanyId, warehouse, line.Key, itemTypes[line.Key.ItemCode],
                        isIn ? line.Quantity : 0, isIn ? 0 : line.Quantity, check, unshelvedOnly, ownerId, now, ct);
                    if (available is { } warehouseAvailable)
                        throw WmsErrors.StockInsufficient(line.Key.Label, $"{warehouse.WarehouseCode} deposunda", warehouseAvailable, line.Quantity);

                    if (line.ShelfCode is { } shelfCode)
                    {
                        var shelfAvailable = await ChangeShelfStockAsync(request.CompanyId, warehouse, shelfCode, line.Key,
                            isIn ? line.Quantity : 0, isIn ? 0 : line.Quantity, check, isCount, ownerId, now, ct);
                        if (shelfAvailable is { } shelfLeft)
                            throw WmsErrors.StockInsufficient(line.Key.Label, $"{shelfCode} rafında", shelfLeft, line.Quantity);

                        var shelfTransaction = NewShelfTransaction(request.CompanyId, warehouse, line.Key, line.Quantity, line.Barcode,
                            isCount ? WmsShelfMovementType.Count : isIn ? WmsShelfMovementType.In : WmsShelfMovementType.Out,
                            fromShelf: isIn ? null : shelfCode, toShelf: isIn ? shelfCode : null,
                            request.ShelfReferenceType, request.ApplicationId, userId, ownerId, now);
                        shelfTransaction.Note = Truncate(line.LineDescription, 500);
                        added.Add(_context.Add(shelfTransaction).Entity);
                        shelfIds.Add(shelfTransaction.Id);
                    }

                    var from = line.FromWarehouseCode is { } fromCode ? warehouses[fromCode] : null;
                    var stock = new WmsStock
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = request.CompanyId,
                        TransTypeCode = (byte)line.Direction,
                        ProcessCode = processCode,
                        IsReturn = request.IsReturn,
                        DocumentDate = DateOnly.FromDateTime(document),
                        DocumentTime = TimeOnly.FromDateTime(document),
                        DocumentNumber = documentNumber,
                        OperationDate = DateOnly.FromDateTime(operation),
                        OperationTime = TimeOnly.FromDateTime(operation),
                        ItemTypeCode = itemTypes[line.Key.ItemCode],
                        ItemCode = line.Key.ItemCode,
                        ColorCode = line.Key.ColorCode,
                        ItemDim1Code = line.Key.ItemDim1Code,
                        BatchCode = line.Key.BatchCode,
                        CurrAccTypeCode = request.CurrAccTypeCode,
                        CurrAccCode = currAccCode,
                        OfficeCode = warehouse.OfficeCode,
                        WarehouseCode = warehouse.WarehouseCode,
                        StoreCode = warehouse.StoreCode,
                        FromOfficeCode = from?.OfficeCode,
                        FromWarehouseCode = from?.WarehouseCode,
                        FromStoreCode = from?.StoreCode,
                        In_Quantity = isIn ? line.Quantity : 0,
                        Out_Quantity = isIn ? 0 : line.Quantity,
                        ApplicationCode = applicationCode,
                        ApplicationId = request.ApplicationId,
                        InnerProcessCode = innerProcessCode,
                        LineDescription = line.LineDescription,
                        CreatedUserId = ownerId,
                        LastUpdatedUserId = ownerId,
                        CreatedDate = now,
                        UpdatedDate = now
                    };
                    added.Add(_context.Add(stock).Entity);
                    stockIds.Add(stock.Id);
                }

                await _context.SaveChangesAsync(ct);
                return new WmsStockPostResult(stockIds, shelfIds);
            }, cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // RAF HAREKETİ (depo stoğu değişmez)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsStockPostResult> MoveOnShelvesAsync(WmsShelfMoveRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var warehouseCode = Required(request.WarehouseCode, nameof(request.WarehouseCode), 30);
            var note = Optional(request.Note, nameof(request.Note), 500);
            if (request.Lines is not { Count: > 0 })
                throw WmsErrors.StockInvalidRequest("en az bir satır gerekir.");

            var lines = request.Lines.Select(NormalizeShelfLine).ToList();
            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);

            return await RunInTransactionAsync(async (added, ct) =>
            {
                var warehouses = await LoadWarehousesAsync(request.CompanyId, [warehouseCode], ct);
                var warehouse = warehouses[warehouseCode];
                await EnsureShelvesAsync(request.CompanyId, warehouses,
                    lines.SelectMany(l => new[] { l.FromShelfCode, l.ToShelfCode }).OfType<string>().Select(s => (warehouseCode, s)), ct);
                var itemTypes = await LoadItemTypesAsync(request.CompanyId, lines.Select(l => l.Key.ItemCode), ct);

                var now = DateTime.UtcNow;
                var check = !warehouse.PermitNegativeStock;
                var shelfIds = new List<Guid>();

                foreach (var line in lines.OrderBy(l => l.Key.ItemCode, StringComparer.Ordinal)
                             .ThenBy(l => l.Key.ColorCode, StringComparer.Ordinal)
                             .ThenBy(l => l.Key.ItemDim1Code, StringComparer.Ordinal)
                             .ThenBy(l => l.Key.BatchCode, StringComparer.Ordinal)
                             .ThenBy(l => l.FromShelfCode ?? l.ToShelfCode, StringComparer.Ordinal))
                {
                    if (line.FromShelfCode is { } fromShelf)
                    {
                        var available = await ChangeShelfStockAsync(request.CompanyId, warehouse, fromShelf, line.Key, 0, line.Quantity, check,
                            isCount: false, ownerId, now, ct);
                        if (available is { } left)
                            throw WmsErrors.StockInsufficient(line.Key.Label, $"{fromShelf} rafında", left, line.Quantity);
                    }
                    else if (check)
                    {
                        // Rafa yerleştirme: depoda olup henüz rafa konmamış maldan yapılır. Depo stoğu değişmez; satır yalnız kilitlenir.
                        var available = await ChangeWarehouseStockAsync(request.CompanyId, warehouse, line.Key, itemTypes[line.Key.ItemCode],
                            0, line.Quantity, check: true, unshelvedOnly: true, ownerId, now, ct, readOnly: true);
                        if (available is { } left)
                            throw WmsErrors.StockInsufficient(line.Key.Label, $"{warehouse.WarehouseCode} deposunda rafa konmamış olarak", left, line.Quantity);
                    }

                    if (line.ToShelfCode is { } toShelf)
                        await ChangeShelfStockAsync(request.CompanyId, warehouse, toShelf, line.Key, line.Quantity, 0, check: false,
                            isCount: false, ownerId, now, ct);

                    var movementType = line.FromShelfCode is null ? WmsShelfMovementType.In
                        : line.ToShelfCode is null ? WmsShelfMovementType.Out
                        : WmsShelfMovementType.Transfer;
                    var shelfTransaction = NewShelfTransaction(request.CompanyId, warehouse, line.Key, line.Quantity, line.Barcode, movementType,
                        line.FromShelfCode, line.ToShelfCode, request.ReferenceType, request.ReferenceId, userId, ownerId, now);
                    shelfTransaction.PickingId = request.PickingId;
                    shelfTransaction.PickingLineId = line.PickingLineId;
                    shelfTransaction.BasketCode = line.BasketCode;
                    shelfTransaction.Note = note;
                    added.Add(_context.Add(shelfTransaction).Entity);
                    shelfIds.Add(shelfTransaction.Id);
                }

                await _context.SaveChangesAsync(ct);
                return new WmsStockPostResult([], shelfIds);
            }, cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // ANLIK STOK (kilitli ham sorgu)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Depo stoğu satırını kilitleyip değiştirir; satır yoksa açar. Stok yetmezse hiçbir şey yazmaz ve eldeki adedi döner,
        /// yazdıysa <c>null</c> döner. <c>unshelvedOnly</c>: eldeki adet depo stoğundan rafların toplamı düşülerek hesaplanır
        /// (rafsız stok). <c>readOnly</c>: yalnız kilitleyip bakar, yazmaz (rafa yerleştirmede depo stoğu değişmez).
        /// </summary>
        private async Task<int?> ChangeWarehouseStockAsync(Guid companyId, WmsWarehouse warehouse, StockKey key, byte itemTypeCode,
            int inQuantity, int outQuantity, bool check, bool unshelvedOnly, Guid userId, DateTime now, CancellationToken ct, bool readOnly = false)
        {
            var table = _context.Set<WmsWarehouseStock>().EntityType.GetTableName();
            var shelfTable = _context.Set<WmsShelfStock>().EntityType.GetTableName();
            const string match = @"CompanyId = @company AND WarehouseCode = @warehouse AND ItemCode = @item
                AND EXISTS (SELECT ColorCode, ItemDim1Code, BatchCode INTERSECT SELECT @color, @dim1, @batch)";

            var sql = $@"
SET NOCOUNT ON;
DECLARE @balance INT, @shelved INT = 0;
SELECT @balance = In_Quantity - Out_Quantity FROM dbo.[{table}] WITH (UPDLOCK, HOLDLOCK) WHERE {match};
IF @unshelvedOnly = 1
    SELECT @shelved = ISNULL(SUM(In_Quantity - Out_Quantity), 0) FROM dbo.[{shelfTable}] WITH (UPDLOCK, HOLDLOCK) WHERE {match};
SET @available = ISNULL(@balance, 0) - @shelved;
IF @check = 1 AND @out > 0 AND @available < @out
    SET @ok = 0;
ELSE
BEGIN
    SET @ok = 1;
    IF @readOnly = 0
    BEGIN
        IF @balance IS NULL
            INSERT INTO dbo.[{table}] (Id, CompanyId, OfficeCode, WarehouseCode, ItemTypeCode, ItemCode, ColorCode, ItemDim1Code, BatchCode,
                                       In_Quantity, Out_Quantity, LastMovementDate, CreatedUserId, CreatedDate, LastUpdatedUserId, UpdatedDate)
            VALUES (NEWID(), @company, @office, @warehouse, @itemType, @item, @color, @dim1, @batch,
                    @in, @out, @now, @user, @now, @user, @now);
        ELSE
            UPDATE dbo.[{table}]
               SET In_Quantity = In_Quantity + @in, Out_Quantity = Out_Quantity + @out, ItemTypeCode = ISNULL(ItemTypeCode, @itemType),
                   LastMovementDate = @now, LastUpdatedUserId = @user, UpdatedDate = @now
             WHERE {match};
    END
END";

            var ok = Output("@ok", SqlDbType.Bit);
            var available = Output("@available", SqlDbType.Int);
            await _context.Database.ExecuteSqlRawAsync(sql,
            [
                .. KeyParameters(companyId, warehouse, key),
                new SqlParameter("@itemType", SqlDbType.TinyInt) { Value = itemTypeCode },
                new SqlParameter("@in", SqlDbType.Int) { Value = inQuantity },
                new SqlParameter("@out", SqlDbType.Int) { Value = outQuantity },
                new SqlParameter("@check", SqlDbType.Bit) { Value = check },
                new SqlParameter("@unshelvedOnly", SqlDbType.Bit) { Value = unshelvedOnly },
                new SqlParameter("@readOnly", SqlDbType.Bit) { Value = readOnly },
                new SqlParameter("@user", SqlDbType.UniqueIdentifier) { Value = userId },
                new SqlParameter("@now", SqlDbType.DateTime2) { Value = now },
                ok,
                available
            ], ct);

            return ok.Value is true ? null : Math.Max(0, available.Value is int value ? value : 0);
        }

        /// <summary>Raf stoğu satırını kilitleyip değiştirir; dönüş <see cref="ChangeWarehouseStockAsync"/> ile aynıdır.</summary>
        private async Task<int?> ChangeShelfStockAsync(Guid companyId, WmsWarehouse warehouse, string shelfCode, StockKey key,
            int inQuantity, int outQuantity, bool check, bool isCount, Guid userId, DateTime now, CancellationToken ct)
        {
            var table = _context.Set<WmsShelfStock>().EntityType.GetTableName();
            const string match = @"CompanyId = @company AND WarehouseCode = @warehouse AND ShelfCode = @shelf AND ItemCode = @item
                AND EXISTS (SELECT ColorCode, ItemDim1Code, BatchCode INTERSECT SELECT @color, @dim1, @batch)";

            var sql = $@"
SET NOCOUNT ON;
DECLARE @balance INT;
SELECT @balance = In_Quantity - Out_Quantity FROM dbo.[{table}] WITH (UPDLOCK, HOLDLOCK) WHERE {match};
SET @available = ISNULL(@balance, 0);
IF @check = 1 AND @out > 0 AND @available < @out
    SET @ok = 0;
ELSE
BEGIN
    SET @ok = 1;
    IF @balance IS NULL
        INSERT INTO dbo.[{table}] (Id, CompanyId, OfficeCode, WarehouseCode, StoreCode, ShelfCode, ItemCode, ColorCode, ItemDim1Code, BatchCode,
                                   In_Quantity, Out_Quantity, LastMovementDate, LastCountDate, CreatedUserId, CreatedDate, LastUpdatedUserId, UpdatedDate)
        VALUES (NEWID(), @company, @office, @warehouse, @store, @shelf, @item, @color, @dim1, @batch,
                @in, @out, @now, CASE WHEN @isCount = 1 THEN @now END, @user, @now, @user, @now);
    ELSE
        UPDATE dbo.[{table}]
           SET In_Quantity = In_Quantity + @in, Out_Quantity = Out_Quantity + @out, LastMovementDate = @now,
               LastCountDate = CASE WHEN @isCount = 1 THEN @now ELSE LastCountDate END,
               LastUpdatedUserId = @user, UpdatedDate = @now
         WHERE {match};
END";

            var ok = Output("@ok", SqlDbType.Bit);
            var available = Output("@available", SqlDbType.Int);
            await _context.Database.ExecuteSqlRawAsync(sql,
            [
                .. KeyParameters(companyId, warehouse, key),
                Text("@shelf", shelfCode, 50),
                Text("@store", warehouse.StoreCode, 30),
                new SqlParameter("@in", SqlDbType.Int) { Value = inQuantity },
                new SqlParameter("@out", SqlDbType.Int) { Value = outQuantity },
                new SqlParameter("@check", SqlDbType.Bit) { Value = check },
                new SqlParameter("@isCount", SqlDbType.Bit) { Value = isCount },
                new SqlParameter("@user", SqlDbType.UniqueIdentifier) { Value = userId },
                new SqlParameter("@now", SqlDbType.DateTime2) { Value = now },
                ok,
                available
            ], ct);

            return ok.Value is true ? null : Math.Max(0, available.Value is int value ? value : 0);
        }

        private static IEnumerable<SqlParameter> KeyParameters(Guid companyId, WmsWarehouse warehouse, StockKey key) =>
        [
            new SqlParameter("@company", SqlDbType.UniqueIdentifier) { Value = companyId },
            Text("@office", warehouse.OfficeCode, 30),
            Text("@warehouse", warehouse.WarehouseCode, 30),
            Text("@item", key.ItemCode, 100),
            Text("@color", key.ColorCode, 30),
            Text("@dim1", key.ItemDim1Code, 30),
            Text("@batch", key.BatchCode, 20)
        ];

        private static SqlParameter Text(string name, string? value, int size)
            => new(name, SqlDbType.NVarChar, size) { Value = (object?)value ?? DBNull.Value };

        private static SqlParameter Output(string name, SqlDbType type)
            => new(name, type) { Direction = ParameterDirection.Output };

        // ══════════════════════════════════════════════════════════════════════════════
        // İŞLEM, TANIMLAR, DOĞRULAMA
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Çağıranın açık işlemi varsa onun içinde çalışır (belge ile stok birlikte yazılır ya da birlikte geri alınır). Yoksa
        /// kendi işlemini açar; bağlantı hatasında baştan dener (EnableRetryOnFailure), önceki denemenin eklediği kayıtlar atılır.
        /// </summary>
        private async Task<WmsStockPostResult> RunInTransactionAsync(
            Func<List<object>, CancellationToken, Task<WmsStockPostResult>> work, CancellationToken cancellationToken)
        {
            var added = new List<object>();
            if (_context.Database.CurrentTransaction is not null)
            {
                try
                {
                    return await work(added, cancellationToken);
                }
                catch
                {
                    Detach(added);
                    throw;
                }
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async ct =>
            {
                Detach(added);
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                try
                {
                    var result = await work(added, ct);
                    await transaction.CommitAsync(ct);
                    added.Clear();
                    return result;
                }
                catch
                {
                    Detach(added);
                    throw;
                }
            }, cancellationToken);
        }

        private void Detach(List<object> added)
        {
            foreach (var entity in added)
                _context.Entry(entity).State = EntityState.Detached;
            added.Clear();
        }

        private async Task<Dictionary<string, WmsWarehouse>> LoadWarehousesAsync(Guid companyId, IEnumerable<string> codes, CancellationToken ct)
        {
            var distinct = codes.Distinct(StringComparer.Ordinal).ToList();
            var warehouses = (await _context.Set<WmsWarehouse>().AsNoTracking()
                    .Where(w => w.CompanyId == companyId && w.IsActive && distinct.Contains(w.WarehouseCode))
                    .ToListAsync(ct))
                .GroupBy(w => w.WarehouseCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var code in distinct)
            {
                if (!warehouses.ContainsKey(code))
                    throw WmsErrors.StockWarehouseNotFound(code);
            }

            return warehouses;
        }

        private async Task EnsureShelvesAsync(Guid companyId, Dictionary<string, WmsWarehouse> warehouses,
            IEnumerable<(string WarehouseCode, string ShelfCode)> shelves, CancellationToken ct)
        {
            var wanted = shelves.Distinct().ToList();
            if (wanted.Count == 0)
                return;

            foreach (var (warehouseCode, _) in wanted)
            {
                if (!warehouses[warehouseCode].UseShelf)
                    throw WmsErrors.StockInvalidRequest($"'{warehouseCode}' deposu raflı çalışmıyor; raf verilemez.");
            }

            var warehouseCodes = wanted.Select(s => s.WarehouseCode).Distinct().ToList();
            var shelfCodes = wanted.Select(s => s.ShelfCode).Distinct().ToList();
            var existing = (await _context.Set<WmsShelf>().AsNoTracking()
                    .Where(s => s.CompanyId == companyId && s.IsActive && warehouseCodes.Contains(s.WarehouseCode) && shelfCodes.Contains(s.ShelfCode))
                    .Select(s => new { s.WarehouseCode, s.ShelfCode })
                    .ToListAsync(ct))
                .Select(s => (s.WarehouseCode.ToUpperInvariant(), s.ShelfCode.ToUpperInvariant()))
                .ToHashSet();

            foreach (var (warehouseCode, shelfCode) in wanted)
            {
                if (!existing.Contains((warehouseCode.ToUpperInvariant(), shelfCode.ToUpperInvariant())))
                    throw WmsErrors.StockShelfNotFound(warehouseCode, shelfCode);
            }
        }

        /// <summary>Ürünün tipi hareket kaydına ve depo stoğuna yazılır; tanımlı olmayan ürünün hareketi yazılmaz.</summary>
        private async Task<Dictionary<string, byte>> LoadItemTypesAsync(Guid companyId, IEnumerable<string> itemCodes, CancellationToken ct)
        {
            var distinct = itemCodes.Distinct(StringComparer.Ordinal).ToList();
            var items = (await _context.Set<WmsItem>().AsNoTracking()
                    .Where(i => i.CompanyId == companyId && distinct.Contains(i.ItemCode))
                    .Select(i => new { i.ItemCode, i.ItemTypeCode })
                    .ToListAsync(ct))
                .GroupBy(i => i.ItemCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().ItemTypeCode, StringComparer.OrdinalIgnoreCase);

            foreach (var code in distinct)
            {
                if (!items.ContainsKey(code))
                    throw WmsErrors.StockInvalidRequest($"'{code}' ürünü tanımlı değil.");
            }

            return items;
        }

        private static WmsShelfTransaction NewShelfTransaction(Guid companyId, WmsWarehouse warehouse, StockKey key, int quantity, string? barcode,
            WmsShelfMovementType movementType, string? fromShelf, string? toShelf, WmsShelfReferenceType? referenceType, Guid? referenceId,
            Guid? userId, Guid ownerId, DateTime now) => new()
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            OfficeCode = warehouse.OfficeCode,
            WarehouseCode = warehouse.WarehouseCode,
            MovementType = (byte)movementType,
            FromShelfCode = fromShelf,
            ToShelfCode = toShelf,
            Barcode = barcode,
            ItemCode = key.ItemCode,
            ColorCode = key.ColorCode,
            ItemDim1Code = key.ItemDim1Code,
            BatchCode = key.BatchCode,
            Quantity = quantity,
            ReferenceType = referenceType is { } type ? (byte)type : null,
            ReferenceId = referenceId,
            UserId = userId,
            MovementDate = now,
            CreatedUserId = ownerId,
            LastUpdatedUserId = ownerId,
            CreatedDate = now,
            UpdatedDate = now
        };

        private static PostLine NormalizeLine(WmsStockPostLine line, int index)
        {
            ArgumentNullException.ThrowIfNull(line);
            var label = $"{index + 1}. satır";
            if (line.Direction is not (WmsStockTransType.In or WmsStockTransType.Out))
                throw WmsErrors.StockInvalidRequest($"{label}: yön giriş ya da çıkış olmalıdır.");
            if (line.Quantity <= 0)
                throw WmsErrors.StockInvalidRequest($"{label}: adet sıfırdan büyük olmalıdır.");

            var fromWarehouse = Optional(line.FromWarehouseCode, $"{label} çıkış deposu", 30);
            if (fromWarehouse is not null && line.Direction != WmsStockTransType.In)
                throw WmsErrors.StockInvalidRequest($"{label}: çıkış deposu yalnız transferin giriş satırında verilir.");

            return new PostLine(
                line.Direction,
                Required(line.WarehouseCode, $"{label} depo", 30),
                NormalizeKey(line.ItemCode, line.ColorCode, line.ItemDim1Code, line.BatchCode, label),
                line.Quantity,
                Optional(line.ShelfCode, $"{label} raf", 50),
                Optional(line.Barcode, $"{label} barkod", 100),
                fromWarehouse,
                string.IsNullOrWhiteSpace(line.LineDescription) ? null : line.LineDescription.Trim());
        }

        private static ShelfLine NormalizeShelfLine(WmsShelfMoveLine line, int index)
        {
            ArgumentNullException.ThrowIfNull(line);
            var label = $"{index + 1}. satır";
            if (line.Quantity <= 0)
                throw WmsErrors.StockInvalidRequest($"{label}: adet sıfırdan büyük olmalıdır.");

            var from = Optional(line.FromShelfCode, $"{label} çıkış rafı", 50);
            var to = Optional(line.ToShelfCode, $"{label} giriş rafı", 50);
            if (from is null && to is null)
                throw WmsErrors.StockInvalidRequest($"{label}: çıkış ya da giriş rafı verilmelidir.");
            if (from is not null && string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
                throw WmsErrors.StockInvalidRequest($"{label}: çıkış ve giriş rafı aynı olamaz.");

            return new ShelfLine(
                NormalizeKey(line.ItemCode, line.ColorCode, line.ItemDim1Code, line.BatchCode, label),
                line.Quantity,
                from,
                to,
                Optional(line.Barcode, $"{label} barkod", 100),
                Optional(line.BasketCode, $"{label} sepet", 50),
                line.PickingLineId);
        }

        private static StockKey NormalizeKey(string? itemCode, string? colorCode, string? itemDim1Code, string? batchCode, string label) => new(
            Required(itemCode, $"{label} ürün", 100),
            Optional(colorCode, $"{label} renk", 30),
            Optional(itemDim1Code, $"{label} beden", 30),
            Optional(batchCode, $"{label} parti", 20));

        private static string Required(string? value, string field, int maxLength)
            => Optional(value, field, maxLength) ?? throw WmsErrors.StockInvalidRequest($"{field} zorunludur.");

        /// <summary>Boş değer <c>null</c> olur: anlık stok satırı boş metin ile <c>null</c>'ı ayrı saymasın.</summary>
        private static string? Optional(string? value, string field, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            return trimmed.Length <= maxLength
                ? trimmed
                : throw WmsErrors.StockInvalidRequest($"{field} en fazla {maxLength} karakter olabilir.");
        }

        private static string? Truncate(string? value, int maxLength)
            => value is null || value.Length <= maxLength ? value : value[..maxLength];

        private sealed record StockKey(string ItemCode, string? ColorCode, string? ItemDim1Code, string? BatchCode)
        {
            /// <summary>Hata mesajında ürün: kod / renk / beden.</summary>
            public string Label => string.Join(" / ", new[] { ItemCode, ColorCode, ItemDim1Code }.Where(p => p is not null));
        }

        private sealed record PostLine(
            WmsStockTransType Direction,
            string WarehouseCode,
            StockKey Key,
            int Quantity,
            string? ShelfCode,
            string? Barcode,
            string? FromWarehouseCode,
            string? LineDescription);

        private sealed record ShelfLine(
            StockKey Key,
            int Quantity,
            string? FromShelfCode,
            string? ToShelfCode,
            string? Barcode,
            string? BasketCode,
            Guid? PickingLineId);
    }
}
