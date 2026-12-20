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
    /// Şirketin ilk ürün tanımları. Hiç fiyat tipi yoksa Satış Fiyatı (SATIS) ve Liste Fiyatı (LISTE), hiç benzerlik tipi yoksa Benzer Ürün,
    /// Alternatif Ürün ve Kombin yazılır. Şirket sonradan adlarını değiştirebilir, pasif yapabilir; listede kayıt varken yeniden yazılmaz.
    /// Ürün aktarımı sitenin satış ve liste fiyatını bu iki tipe yazar.
    /// </summary>
    internal static class WmsItemDefaults
    {
        public const string SalePriceCode = "SATIS";
        public const string ListPriceCode = "LISTE";
        public const string DefaultCurrency = "TRY";

        private static readonly (string Code, string Description)[] PriceTypes =
        [
            (SalePriceCode, "Satış Fiyatı"),
            (ListPriceCode, "Liste Fiyatı")
        ];

        private static readonly (string Code, string Description)[] SimilarityTypes =
        [
            ("BENZER", "Benzer Ürün"),
            ("ALTERNATIF", "Alternatif Ürün"),
            ("KOMBIN", "Kombin")
        ];

        public static async Task EnsureAsync(WmsDbContext context, WmsCatalogStamp stamp, CancellationToken ct)
        {
            await EnsurePriceTypesAsync(context, stamp, ct);
            await EnsureSimilarityTypesAsync(context, stamp, ct);
        }

        /// <summary>Fiyat tipi tablosu firma veritabanında şirketindir (CompanyId kolonu yok).</summary>
        public static async Task EnsurePriceTypesAsync(WmsDbContext context, WmsCatalogStamp stamp, CancellationToken ct)
        {
            if (await context.Set<WmsBasePrice>().AnyAsync(ct)
                || !await context.Set<WmsCurrency>().AnyAsync(c => c.CurrencyCode == DefaultCurrency, ct))
                return;

            context.Set<WmsBasePrice>().AddRange(PriceTypes.Select(p => new WmsBasePrice
            {
                Id = Guid.NewGuid(),
                BasePriceCode = p.Code,
                CurrencyCode = DefaultCurrency,
                IsVatIncluded = true,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            }));
            // Açıklama fiyat tipine FK verir: tip önce yazılır.
            await context.SaveChangesAsync(ct);

            context.Set<WmsBasePriceDesc>().AddRange(PriceTypes.Select(p => new WmsBasePriceDesc
            {
                Id = Guid.NewGuid(),
                BasePriceCode = p.Code,
                LangCode = WmsItemWrite.Lang,
                BasePriceDescription = p.Description,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            }));
            await context.SaveChangesAsync(ct);
        }

        private static async Task EnsureSimilarityTypesAsync(WmsDbContext context, WmsCatalogStamp stamp, CancellationToken ct)
        {
            if (await context.Set<WmsItemSimilarityType>().AnyAsync(t => t.CompanyId == stamp.CompanyId, ct))
                return;

            context.Set<WmsItemSimilarityType>().AddRange(SimilarityTypes.Select((t, index) => new WmsItemSimilarityType
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                SimilarityTypeCode = t.Code,
                SimilarityTypeDescription = t.Description,
                SortOrder = index + 1,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            }));
            await context.SaveChangesAsync(ct);
        }
    }
}
