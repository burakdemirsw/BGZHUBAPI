using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.ItemImport;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <inheritdoc cref="IWmsItemVariantService" />
    /// <remarks>
    /// Barkod ve fiyat varyanta renk + beden koduyla bağlanır (Nebim'deki gibi ItemCode + ColorCode + ItemDim1Code). Fiyatta renk ve beden
    /// boş satır ürünün genel fiyatıdır; varyantın kendi fiyatı yoksa o geçerlidir.
    /// </remarks>
    public sealed class WmsItemVariantService(WmsDbContext context) : IWmsItemVariantService
    {
        private const int NameMaxLength = 200;
        private const int BarcodeMaxLength = 100;

        // ══════════════════════════════════════════════════════════════
        // Varyantlar
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task AddVariantAsync(Guid id, WmsItemVariantCreateRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);

                var colorCode = await ResolveColorAsync(stamp, request.ColorCode, request.ColorDescription, ct);
                var dim1Code = await ResolveDim1Async(stamp, request.ItemDim1Code, request.ItemDim1Description, ct);
                WmsItemVariantRules.Ensure(item.ItemDimTypeCode, colorCode, dim1Code);

                var (_, isCreated) = await WmsItemCatalogWriter.EnsureVariantAsync(context, stamp, item.ItemCode, colorCode, dim1Code, ct);
                if (!isCreated)
                    throw WmsErrors.ItemVariantAlreadyExists;

                item.LastUpdatedUserId = userId;
                item.UpdatedDate = stamp.Now;
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task UpdateVariantAsync(Guid id, Guid variantId, WmsItemVariantUpdateRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var (_, variant) = await FindVariantAsync(id, variantId, cancellationToken);

            variant.IsActive = request.IsActive;
            variant.UseInternet = request.UseInternet;
            variant.IsSalesOrderClosed = request.IsSalesOrderClosed;
            variant.IsPurchaseOrderClosed = request.IsPurchaseOrderClosed;
            variant.LastUpdatedUserId = userId;
            variant.UpdatedDate = DateTime.UtcNow;
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteVariantAsync(Guid id, Guid variantId, CancellationToken cancellationToken = default)
        {
            var (item, variant) = await FindVariantAsync(id, variantId, cancellationToken);
            var reason = await FindUsageAsync(item.CompanyId, item.ItemCode, variant.ColorCode, variant.ItemDim1Code, cancellationToken);
            if (reason is not null)
                throw WmsErrors.ItemVariantInUse(reason);

            try
            {
                await WmsItemWrite.InTransactionAsync(context, async ct =>
                {
                    // Varyanta özel fiyatlar varyantla gider; renk geneli fiyat ve fotoğraf öteki bedenlerde de geçerli olduğu için kalır.
                    var prices = await context.Set<WmsItemBasePrice>()
                        .Where(p => p.CompanyId == item.CompanyId && p.ItemCode == item.ItemCode
                            && p.ColorCode == variant.ColorCode && p.ItemDim1Code == variant.ItemDim1Code
                            && (p.ColorCode != null || p.ItemDim1Code != null))
                        .ToListAsync(ct);
                    context.Set<WmsItemBasePrice>().RemoveRange(prices);

                    if (variant.ItemDim1Code is not null)
                    {
                        var images = await context.Set<WmsItemImage>()
                            .Where(m => m.CompanyId == item.CompanyId && m.ItemCode == item.ItemCode
                                && m.ColorCode == variant.ColorCode && m.ItemDim1Code == variant.ItemDim1Code)
                            .ToListAsync(ct);
                        context.Set<WmsItemImage>().RemoveRange(images);
                    }

                    var tracked = await context.Set<WmsItemVariant>().FirstAsync(v => v.Id == variantId, ct);
                    context.Set<WmsItemVariant>().Remove(tracked);
                }, cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Denetlenmeyen bir belge satırı (fatura, sayım, etiket ...) varyanta bağlı.
                throw WmsErrors.ItemVariantInUse("başka bir belgede kullanılıyor");
            }
        }

        private async Task<(WmsItem Item, WmsItemVariant Variant)> FindVariantAsync(Guid id, Guid variantId, CancellationToken ct)
        {
            var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
            var variant = await context.Set<WmsItemVariant>()
                .FirstOrDefaultAsync(v => v.Id == variantId && v.CompanyId == item.CompanyId && v.ItemCode == item.ItemCode, ct)
                ?? throw WmsErrors.ItemRecordNotInItem;
            return (item, variant);
        }

        /// <summary>Varyantın silinmesini engelleyen ilk kullanım (barkod, stok, raf, sipariş, belge); yoksa null.</summary>
        private async Task<string?> FindUsageAsync(Guid companyId, string itemCode, string? colorCode, string? dim1Code, CancellationToken ct)
        {
            if (await context.Set<WmsItemBarcode>().AnyAsync(x => x.CompanyId == companyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct))
                return "barkodu var, önce barkodlarını silin";
            if (await context.Set<WmsStock>().AnyAsync(x => x.CompanyId == companyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct))
                return "stok hareketi var";
            if (await context.Set<WmsShelfStock>().AnyAsync(x => x.CompanyId == companyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct))
                return "raf stoğu var";
            if (await context.Set<WmsOrderLine>().AnyAsync(x => x.CompanyId == companyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct))
                return "siparişlerde kullanılıyor";
            if (await context.Set<WmsPickingLine>().AnyAsync(x => x.CompanyId == companyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct))
                return "toplama emirlerinde kullanılıyor";
            return null;
        }

        /// <summary>Renk kodu verilmişse tanımlı olmalı; yalnız ad verilmişse aynı adlı renk kullanılır ya da addan kodla açılır.</summary>
        private async Task<string?> ResolveColorAsync(WmsCatalogStamp stamp, string? code, string? description, CancellationToken ct)
        {
            var colorCode = WmsItemWrite.Clean(code, WmsItemWrite.CodeMaxLength);
            if (colorCode is not null)
            {
                return await context.Set<WmsColor>().AnyAsync(c => c.CompanyId == stamp.CompanyId && c.ColorCode == colorCode, ct)
                    ? colorCode
                    : throw WmsErrors.ItemCardInvalidOption("renk");
            }

            var name = WmsItemWrite.Clean(description, NameMaxLength);
            if (name is null)
                return null;

            var descriptions = await context.Set<WmsColorDesc>().AsNoTracking()
                .Where(d => d.CompanyId == stamp.CompanyId && d.LangCode == WmsItemWrite.Lang)
                .Select(d => new { d.ColorCode, d.ColorDescription })
                .ToListAsync(ct);
            var sameName = descriptions.FirstOrDefault(d => WmsItemWrite.SameText(d.ColorDescription, name));
            if (sameName is not null)
                return sameName.ColorCode;

            var usedCodes = await context.Set<WmsColor>().Where(c => c.CompanyId == stamp.CompanyId).Select(c => c.ColorCode).ToListAsync(ct);
            var newCode = WmsItemWrite.UniqueCodeFromName(name, usedCodes);
            await WmsItemCatalogWriter.EnsureColorAsync(context, stamp, newCode, name, ct);
            await context.SaveChangesAsync(ct);
            return newCode;
        }

        private async Task<string?> ResolveDim1Async(WmsCatalogStamp stamp, string? code, string? description, CancellationToken ct)
        {
            var dim1Code = WmsItemWrite.Clean(code, WmsItemWrite.CodeMaxLength);
            if (dim1Code is not null)
            {
                return await context.Set<WmsItemDim1>().AnyAsync(d => d.CompanyId == stamp.CompanyId && d.ItemDim1Code == dim1Code, ct)
                    ? dim1Code
                    : throw WmsErrors.ItemCardInvalidOption("beden");
            }

            var name = WmsItemWrite.Clean(description, NameMaxLength);
            if (name is null)
                return null;

            var descriptions = await context.Set<WmsItemDim1Desc>().AsNoTracking()
                .Where(d => d.CompanyId == stamp.CompanyId && d.LangCode == WmsItemWrite.Lang)
                .Select(d => new { d.ItemDim1Code, d.ItemDim1Description })
                .ToListAsync(ct);
            var sameName = descriptions.FirstOrDefault(d => WmsItemWrite.SameText(d.ItemDim1Description, name));
            if (sameName is not null)
                return sameName.ItemDim1Code;

            var usedCodes = await context.Set<WmsItemDim1>().Where(d => d.CompanyId == stamp.CompanyId).Select(d => d.ItemDim1Code).ToListAsync(ct);
            var newCode = WmsItemWrite.UniqueCodeFromName(name, usedCodes);
            await WmsItemCatalogWriter.EnsureDim1Async(context, stamp, newCode, name, ct);
            await context.SaveChangesAsync(ct);
            return newCode;
        }

        // ══════════════════════════════════════════════════════════════
        // Barkodlar
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task AddBarcodeAsync(Guid id, WmsItemBarcodeCreateRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var barcode = WmsItemWrite.Clean(request.Barcode, BarcodeMaxLength) ?? throw WmsErrors.ItemBarcodeRequired;
            if (request.Quantity < 1)
                throw WmsErrors.ItemBarcodeInvalidQuantity;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var variant = await context.Set<WmsItemVariant>().AsNoTracking()
                    .FirstOrDefaultAsync(v => v.Id == request.VariantId && v.CompanyId == item.CompanyId && v.ItemCode == item.ItemCode, ct)
                    ?? throw WmsErrors.ItemRecordNotInItem;

                var owner = await context.Set<WmsItemBarcode>().AsNoTracking()
                    .Where(b => b.CompanyId == item.CompanyId && b.Barcode == barcode)
                    .Select(b => b.ItemCode)
                    .FirstOrDefaultAsync(ct);
                if (owner is not null)
                    throw WmsErrors.ItemBarcodeAlreadyExists(barcode, owner);

                var typeCode = WmsItemWrite.Clean(request.BarcodeTypeCode, 20) ?? WmsImportText.BarcodeType(barcode);
                if (!await context.Set<WmsItemBarcodeType>().AnyAsync(t => t.BarcodeTypeCode == typeCode, ct))
                    throw WmsErrors.ItemCardInvalidOption("barkod tipi");

                var hasDefault = await context.Set<WmsItemBarcode>()
                    .AnyAsync(b => b.CompanyId == item.CompanyId && b.ItemCode == item.ItemCode && b.IsDefault, ct);
                var now = DateTime.UtcNow;
                context.Set<WmsItemBarcode>().Add(new WmsItemBarcode
                {
                    Id = Guid.NewGuid(),
                    CompanyId = item.CompanyId,
                    Barcode = barcode,
                    BarcodeTypeCode = typeCode,
                    ItemCode = item.ItemCode,
                    ColorCode = variant.ColorCode,
                    ItemDim1Code = variant.ItemDim1Code,
                    Quantity = request.Quantity,
                    IsDefault = !hasDefault,
                    UnitOfMeasureCode = item.UnitOfMeasureCode1,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task SetDefaultBarcodeAsync(Guid id, Guid barcodeId, Guid userId, CancellationToken cancellationToken = default)
        {
            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var barcodes = await context.Set<WmsItemBarcode>()
                    .Where(b => b.CompanyId == item.CompanyId && b.ItemCode == item.ItemCode)
                    .ToListAsync(ct);
                var target = barcodes.FirstOrDefault(b => b.Id == barcodeId) ?? throw WmsErrors.ItemRecordNotInItem;

                var now = DateTime.UtcNow;
                foreach (var barcode in barcodes.Where(b => b.IsDefault != (b.Id == target.Id)))
                {
                    barcode.IsDefault = barcode.Id == target.Id;
                    barcode.LastUpdatedUserId = userId;
                    barcode.UpdatedDate = now;
                }
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteBarcodeAsync(Guid id, Guid barcodeId, Guid userId, CancellationToken cancellationToken = default)
        {
            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var barcodes = await context.Set<WmsItemBarcode>()
                    .Where(b => b.CompanyId == item.CompanyId && b.ItemCode == item.ItemCode)
                    .OrderBy(b => b.CreatedDate)
                    .ToListAsync(ct);
                var target = barcodes.FirstOrDefault(b => b.Id == barcodeId) ?? throw WmsErrors.ItemRecordNotInItem;

                context.Set<WmsItemBarcode>().Remove(target);
                // Varsayılan silinirse en eski barkod varsayılan olur.
                if (target.IsDefault && barcodes.FirstOrDefault(b => b.Id != target.Id) is { } next)
                {
                    next.IsDefault = true;
                    next.LastUpdatedUserId = userId;
                    next.UpdatedDate = DateTime.UtcNow;
                }
            }, cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════
        // Fiyatlar
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task SavePriceAsync(Guid id, WmsItemPriceSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Price < 0)
                throw WmsErrors.ItemPriceInvalid;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var priceCode = request.BasePriceCode?.Trim();
                var priceType = await context.Set<WmsBasePrice>().AsNoTracking()
                    .FirstOrDefaultAsync(p => p.BasePriceCode == priceCode && p.IsActive, ct)
                    ?? throw WmsErrors.ItemPriceTypeNotFound;

                var currencyCode = WmsItemWrite.Clean(request.CurrencyCode, 10)?.ToUpperInvariant() ?? priceType.CurrencyCode;
                if (!await context.Set<WmsCurrency>().AnyAsync(c => c.CurrencyCode == currencyCode, ct))
                    throw WmsErrors.ItemPriceCurrencyNotFound;

                // Varyant seçilmezse ürünün genel fiyatı (renk ve beden boş) yazılır.
                var targets = new List<(string? ColorCode, string? ItemDim1Code)>();
                var variantIds = request.VariantIds?.Distinct().ToList() ?? [];
                if (variantIds.Count == 0)
                {
                    targets.Add((null, null));
                }
                else
                {
                    var variants = await context.Set<WmsItemVariant>().AsNoTracking()
                        .Where(v => v.CompanyId == item.CompanyId && v.ItemCode == item.ItemCode && variantIds.Contains(v.Id))
                        .Select(v => new { v.ColorCode, v.ItemDim1Code })
                        .ToListAsync(ct);
                    if (variants.Count != variantIds.Count)
                        throw WmsErrors.ItemRecordNotInItem;
                    targets.AddRange(variants.Select(v => (v.ColorCode, v.ItemDim1Code)));
                }

                var priceDate = request.PriceDate ?? WmsItemWrite.TurkeyToday();
                var price = WmsImportText.Round4(request.Price);
                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);
                foreach (var (colorCode, dim1Code) in targets)
                    await WmsItemPriceWriter.UpsertAsync(context, stamp, item.ItemCode, priceType.BasePriceCode, colorCode, dim1Code, priceDate, currencyCode, price, ct);
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeletePriceAsync(Guid id, Guid priceId, CancellationToken cancellationToken = default)
        {
            var item = await WmsItemWrite.LoadItemAsync(context, id, cancellationToken);
            var price = await context.Set<WmsItemBasePrice>()
                .FirstOrDefaultAsync(p => p.Id == priceId && p.CompanyId == item.CompanyId && p.ItemCode == item.ItemCode, cancellationToken)
                ?? throw WmsErrors.ItemRecordNotInItem;

            context.Set<WmsItemBasePrice>().Remove(price);
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
