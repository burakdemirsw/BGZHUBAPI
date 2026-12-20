using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Persistance.Concretes.Services.ItemImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <summary>
    /// Ürün fiyatı satırı (dbo.WmsItemBasePrices) yazar. Satır fiyat tipi + ürün + renk + beden + geçerlilik tarihi başına tektir
    /// (UX_WmsItemBasePrices); aynı gün ikinci kez girilen fiyat satırı günceller, başka gün girilen fiyat yeni satır (fiyat geçmişi) olur.
    /// </summary>
    internal static class WmsItemPriceWriter
    {
        public static async Task UpsertAsync(WmsDbContext context, WmsCatalogStamp stamp, string itemCode, string basePriceCode,
            string? colorCode, string? dim1Code, DateOnly priceDate, string currencyCode, decimal price, CancellationToken ct)
        {
            var prices = context.Set<WmsItemBasePrice>();
            var existing = prices.Local.FirstOrDefault(p => Matches(p, stamp.CompanyId, itemCode, basePriceCode, colorCode, dim1Code) && p.PriceDate == priceDate)
                ?? await prices.FirstOrDefaultAsync(p => p.CompanyId == stamp.CompanyId && p.BasePriceCode == basePriceCode && p.ItemCode == itemCode
                    && p.ColorCode == colorCode && p.ItemDim1Code == dim1Code && p.PriceDate == priceDate, ct);

            if (existing is not null)
            {
                existing.Price = price;
                existing.CurrencyCode = currencyCode;
                existing.LastUpdatedUserId = stamp.UserId;
                existing.UpdatedDate = stamp.Now;
                return;
            }

            prices.Add(new WmsItemBasePrice
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                BasePriceCode = basePriceCode,
                ItemCode = itemCode,
                ColorCode = colorCode,
                ItemDim1Code = dim1Code,
                PriceDate = priceDate,
                CurrencyCode = currencyCode,
                Price = price,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
        }

        /// <summary>
        /// Siteden gelen fiyatı yazar: aynı satırın bugün geçerli fiyatı (en yeni tarihli, bugünden ileri olmayan) aynıysa dokunmaz; değiştiyse
        /// bugünün tarihiyle satır açar (geçmiş korunur). Elle girilen ileri tarihli fiyata dokunulmaz. <paramref name="isReplace"/> false ise
        /// yalnız hiç fiyatı olmayan satıra yazar (aktarımda "var olanı güncelle" kapalı).
        /// </summary>
        /// <returns>Satır yazıldıysa true.</returns>
        public static async Task<bool> WriteIfChangedAsync(WmsDbContext context, WmsCatalogStamp stamp, string itemCode, string basePriceCode,
            string? colorCode, string? dim1Code, DateOnly today, string currencyCode, decimal price, CancellationToken ct, bool isReplace = true)
        {
            var current = await context.Set<WmsItemBasePrice>().AsNoTracking()
                .Where(p => p.CompanyId == stamp.CompanyId && p.BasePriceCode == basePriceCode && p.ItemCode == itemCode
                    && p.ColorCode == colorCode && p.ItemDim1Code == dim1Code && p.PriceDate <= today)
                .OrderByDescending(p => p.PriceDate)
                .Select(p => new { p.Price, p.CurrencyCode })
                .FirstOrDefaultAsync(ct);

            if (current is not null && !isReplace)
                return false;
            if (current is not null && current.Price == price && string.Equals(current.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase))
                return false;

            await UpsertAsync(context, stamp, itemCode, basePriceCode, colorCode, dim1Code, today, currencyCode, price, ct);
            return true;
        }

        private static bool Matches(WmsItemBasePrice price, Guid companyId, string itemCode, string basePriceCode, string? colorCode, string? dim1Code) =>
            price.CompanyId == companyId
            && string.Equals(price.BasePriceCode, basePriceCode, StringComparison.OrdinalIgnoreCase)
            && string.Equals(price.ItemCode, itemCode, StringComparison.OrdinalIgnoreCase)
            && string.Equals(price.ColorCode, colorCode, StringComparison.OrdinalIgnoreCase)
            && string.Equals(price.ItemDim1Code, dim1Code, StringComparison.OrdinalIgnoreCase);
    }
}
