using System;
using System.Collections.Generic;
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
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Operations
{
    /// <summary>
    /// <see cref="IWmsShelfOperationService"/> implementasyonu. Raf Takip'teki belge akışı (raf okut → ürün okut → bitir) burada
    /// belgesiz yürür: her okutma stok motoruna hemen yazılır, hareketin kaydı WmsShelfTransactions'tır (elle işlem).
    /// </summary>
    internal sealed class WmsShelfOperationService : IWmsShelfOperationService
    {
        private const int MaxQuantity = 100_000;
        private const int MaxBulkShelves = 5_000;

        private readonly WmsDbContext _context;
        private readonly WmsOperationLookup _lookup;
        private readonly IWmsStockService _stockService;

        public WmsShelfOperationService(WmsDbContext context, WmsOperationLookup lookup, IWmsStockService stockService)
        {
            _context = context;
            _lookup = lookup;
            _stockService = stockService;
        }

        /// <inheritdoc />
        public async Task<WmsShelfLookupResponse> GetShelfAsync(WmsShelfLookupRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            var shelf = await _lookup.GetShelfAsync(request.CompanyId, warehouse.WarehouseCode, request.Shelf, cancellationToken);
            var stock = await _lookup.GetShelfStockAsync(request.CompanyId, warehouse.WarehouseCode, null, shelf.ShelfCode, cancellationToken);
            var items = await _lookup.DescribeAsync(request.CompanyId, stock.Select(s => s.Key), cancellationToken);

            return new WmsShelfLookupResponse(shelf.ShelfCode, shelf.ShelfBarcode, shelf.ShelfDescription, shelf.Zone, shelf.PickSequence,
                stock.OrderBy(s => s.Key.ItemCode, StringComparer.Ordinal).ThenBy(s => s.Key.ColorCode).ThenBy(s => s.Key.ItemDim1Code)
                    .Select(s => new WmsShelfItemQuantity(items[s.Key], s.Quantity))
                    .ToList());
        }

        /// <inheritdoc />
        public async Task<WmsItemLocateResponse> LocateItemAsync(WmsItemLocateRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            var scanned = await _lookup.ResolveBarcodeAsync(request.CompanyId, request.Barcode, cancellationToken);
            var key = scanned.Key;
            string[] itemCodes = [key.ItemCode];

            var warehouseQuantity = await _context.Set<WmsWarehouseStock>().AsNoTracking()
                .Where(s => s.CompanyId == request.CompanyId && s.WarehouseCode == warehouse.WarehouseCode && s.ItemCode == key.ItemCode
                            && s.ColorCode == key.ColorCode && s.ItemDim1Code == key.ItemDim1Code)
                .SumAsync(s => (int?)(s.In_Quantity - s.Out_Quantity), cancellationToken) ?? 0;
            var shelves = (await _lookup.GetShelfStockAsync(request.CompanyId, warehouse.WarehouseCode, itemCodes, null, cancellationToken))
                .Where(s => s.Key == key).ToList();
            var reserved = (await _lookup.GetReservedAsync(request.CompanyId, warehouse.WarehouseCode, itemCodes, null, cancellationToken))
                .Where(r => r.Key == key).Sum(r => r.Quantity);
            var order = await _lookup.GetShelfOrderAsync(request.CompanyId, warehouse.WarehouseCode, shelves.Select(s => s.ShelfCode).ToList(), cancellationToken);
            var item = (await _lookup.DescribeAsync(request.CompanyId, [key], cancellationToken))[key];

            var shelfViews = shelves
                .Select(s => new WmsItemShelfQuantity(s.ShelfCode, order.GetValueOrDefault(s.ShelfCode).Zone, order.GetValueOrDefault(s.ShelfCode).PickSequence, s.Quantity))
                .OrderBy(s => s.PickSequence ?? int.MaxValue).ThenBy(s => s.ShelfCode, StringComparer.Ordinal)
                .ToList();
            return new WmsItemLocateResponse(item, warehouseQuantity, Math.Max(warehouseQuantity - shelves.Sum(s => s.Quantity), 0), reserved, shelfViews);
        }

        /// <inheritdoc />
        public async Task<WmsShelfOperationResult> ExecuteAsync(WmsShelfOperationRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!Enum.IsDefined(request.Kind))
                throw WmsErrors.OperationInvalidRequest("İşlem seçilmelidir.");
            if (request.Quantity is <= 0 or > MaxQuantity)
                throw WmsErrors.OperationInvalidRequest($"Adet 1 ile {MaxQuantity} arasında olmalıdır.");

            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            if (!warehouse.UseShelf)
                throw WmsErrors.OperationInvalidRequest($"{warehouse.WarehouseCode} deposunda raf kullanılmıyor (Depolar ekranında açılır).");

            var shelf = await _lookup.GetShelfAsync(request.CompanyId, warehouse.WarehouseCode, request.Shelf, cancellationToken);
            WmsShelf? toShelf = null;
            if (request.Kind == WmsShelfOperationKind.Transfer)
            {
                toShelf = await _lookup.GetShelfAsync(request.CompanyId, warehouse.WarehouseCode, request.ToShelf, cancellationToken);
                if (toShelf.ShelfCode == shelf.ShelfCode)
                    throw WmsErrors.OperationInvalidRequest("Çıkış ve giriş rafı aynı olamaz.");
            }

            var scanned = await _lookup.ResolveBarcodeAsync(request.CompanyId, request.Barcode, cancellationToken);
            var key = scanned.Key;
            var quantity = checked(request.Quantity * scanned.Multiplier);
            var note = WmsOperationLookup.Clean(request.Note, 500);

            switch (request.Kind)
            {
                case WmsShelfOperationKind.PutAway:
                case WmsShelfOperationKind.Transfer:
                    await _stockService.MoveOnShelvesAsync(
                        new WmsShelfMoveRequest(request.CompanyId, warehouse.WarehouseCode,
                        [
                            new WmsShelfMoveLine(key.ItemCode, quantity)
                            {
                                ColorCode = key.ColorCode,
                                ItemDim1Code = key.ItemDim1Code,
                                Barcode = scanned.Barcode,
                                FromShelfCode = toShelf is null ? null : shelf.ShelfCode,
                                ToShelfCode = toShelf?.ShelfCode ?? shelf.ShelfCode
                            }
                        ]) { ReferenceType = WmsShelfReferenceType.Manual, Note = note },
                        userId, cancellationToken);
                    break;

                default:
                    // Rafa ekleme / raftan çıkarma depo stoğunu da değiştirir: sayım farkı olarak yazılır.
                    var direction = request.Kind == WmsShelfOperationKind.Add ? WmsStockTransType.In : WmsStockTransType.Out;
                    await _stockService.PostAsync(
                        new WmsStockPostRequest(request.CompanyId, WmsStockProcessCodes.Count, WmsApplicationCodes.Manual, null,
                        [
                            new WmsStockPostLine(direction, warehouse.WarehouseCode, key.ItemCode, quantity)
                            {
                                ColorCode = key.ColorCode,
                                ItemDim1Code = key.ItemDim1Code,
                                ShelfCode = shelf.ShelfCode,
                                Barcode = scanned.Barcode,
                                LineDescription = note
                            }
                        ]) { ShelfReferenceType = WmsShelfReferenceType.Manual },
                        userId, cancellationToken);
                    break;
            }

            var after = (await _lookup.GetShelfStockAsync(request.CompanyId, warehouse.WarehouseCode, [key.ItemCode], null, cancellationToken))
                .Where(s => s.Key == key)
                .ToDictionary(s => s.ShelfCode, s => s.Quantity, StringComparer.Ordinal);
            var item = (await _lookup.DescribeAsync(request.CompanyId, [key], cancellationToken))[key];

            return new WmsShelfOperationResult(request.Kind, item, quantity, shelf.ShelfCode, after.GetValueOrDefault(shelf.ShelfCode),
                toShelf?.ShelfCode, toShelf is null ? null : after.GetValueOrDefault(toShelf.ShelfCode));
        }

        /// <inheritdoc />
        public async Task<WmsBulkShelfResult> CreateShelvesAsync(WmsBulkShelfRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Shelves is not { Count: > 0 })
                throw WmsErrors.OperationInvalidRequest("En az bir raf gerekir.");
            if (request.Shelves.Count > MaxBulkShelves)
                throw WmsErrors.OperationInvalidRequest($"Bir seferde en çok {MaxBulkShelves} raf açılır.");

            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            var lines = request.Shelves
                .Select(s => (Line: s, Code: WmsOperationLookup.Clean(s.ShelfCode, 51), Barcode: WmsOperationLookup.Clean(s.ShelfBarcode, 101)))
                .ToList();
            var invalid = lines.FirstOrDefault(l => l.Code is null || l.Code.Length > 50 || l.Barcode is { Length: > 100 });
            if (invalid != default)
                throw WmsErrors.OperationInvalidRequest($"Raf kodu boş olamaz, en çok 50 karakterdir: '{invalid.Line.ShelfCode}'.");

            var shelves = _context.Set<WmsShelf>();
            var existingCodes = (await shelves.AsNoTracking()
                    .Where(s => s.CompanyId == request.CompanyId && s.WarehouseCode == warehouse.WarehouseCode)
                    .Select(s => s.ShelfCode).ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var requestedBarcodes = lines.Select(l => l.Barcode ?? l.Code!).Distinct().ToList();
            var usedBarcodes = (await shelves.AsNoTracking()
                    .Where(s => s.CompanyId == request.CompanyId && requestedBarcodes.Contains(s.ShelfBarcode))
                    .Select(s => s.ShelfBarcode).ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var nextSequence = (await shelves.AsNoTracking()
                .Where(s => s.CompanyId == request.CompanyId && s.WarehouseCode == warehouse.WarehouseCode)
                .MaxAsync(s => s.PickSequence, cancellationToken) ?? 0) + 1;

            var now = DateTime.UtcNow;
            var skipped = new List<string>();
            var created = 0;
            foreach (var (line, code, barcode) in lines)
            {
                var shelfBarcode = barcode ?? code!;
                if (!existingCodes.Add(code!) || !usedBarcodes.Add(shelfBarcode))
                {
                    skipped.Add(code!);
                    continue;
                }

                shelves.Add(new WmsShelf
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    OfficeCode = warehouse.OfficeCode,
                    WarehouseCode = warehouse.WarehouseCode,
                    ShelfCode = code!,
                    ShelfBarcode = shelfBarcode,
                    ShelfDescription = WmsOperationLookup.Clean(line.ShelfDescription, 200),
                    Zone = WmsOperationLookup.Clean(line.Zone, 50),
                    Aisle = WmsOperationLookup.Clean(line.Aisle, 50),
                    Bay = WmsOperationLookup.Clean(line.Bay, 50),
                    ShelfLevel = WmsOperationLookup.Clean(line.ShelfLevel, 50),
                    PickSequence = line.PickSequence ?? nextSequence++,
                    IsActive = true,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                });
                created++;
            }

            if (created > 0)
                await _context.SaveChangesAsync(cancellationToken);
            return new WmsBulkShelfResult(created, skipped);
        }
    }
}
