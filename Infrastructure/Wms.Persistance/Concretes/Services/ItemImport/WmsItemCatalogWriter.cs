using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>Katalog satırlarına yazılan şirket + audit bilgisi.</summary>
    internal readonly record struct WmsCatalogStamp(Guid CompanyId, Guid UserId, DateTime Now);

    /// <summary>
    /// Ürün kartı, renk, beden, varyant ve görseli yoksa açar. Sipariş aktarımı ve ürün aktarımı aynı kuralları
    /// kullanır. Üretilen EF konfigürasyonlarında ilişki tanımı olmadığı için ana kayıt, açıklamasından ve
    /// kendisine FK veren satırlardan önce ayrı turda yazılır (çağıranın transaction'ı içinde).
    /// </summary>
    internal static class WmsItemCatalogWriter
    {
        private const int MaxImageUrlLength = 1000;

        /// <returns>Kart bu çağrıda açıldıysa true.</returns>
        public static async Task<bool> EnsureItemAsync(WmsDbContext context, WmsCatalogStamp stamp, string itemCode, string description, WmsItemTypeCode type, CancellationToken ct)
        {
            if (await FindItemAsync(context, stamp.CompanyId, itemCode, ct) is not null)
                return false;

            context.Set<WmsItem>().Add(new WmsItem
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ItemTypeCode = (byte)type,
                ItemCode = itemCode,
                IsActive = true,
                // Veritabanında varsayılanı açık: EF yazmazsa false gider.
                UsePOS = true,
                UseStore = true,
                UseInternet = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);

            context.Set<WmsItemDescription>().Add(new WmsItemDescription
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ItemCode = itemCode,
                LangCode = WmsDefaults.LangCode,
                ItemDescription = WmsImportText.Truncate(description, 500) ?? itemCode,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            return true;
        }

        public static async Task EnsureColorAsync(WmsDbContext context, WmsCatalogStamp stamp, string colorCode, string description, CancellationToken ct)
        {
            var colors = context.Set<WmsColor>();
            var exists = colors.Local.Any(x => x.CompanyId == stamp.CompanyId && x.ColorCode == colorCode)
                || await colors.AnyAsync(x => x.CompanyId == stamp.CompanyId && x.ColorCode == colorCode, ct);
            if (exists)
                return;

            colors.Add(new WmsColor
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ColorCode = colorCode,
                SortOrder = 0,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);

            context.Set<WmsColorDesc>().Add(new WmsColorDesc
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ColorCode = colorCode,
                LangCode = WmsDefaults.LangCode,
                ColorDescription = WmsImportText.Truncate(description, 200) ?? colorCode,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
        }

        public static async Task EnsureDim1Async(WmsDbContext context, WmsCatalogStamp stamp, string dim1Code, string description, CancellationToken ct)
        {
            var dims = context.Set<WmsItemDim1>();
            var exists = dims.Local.Any(x => x.CompanyId == stamp.CompanyId && x.ItemDim1Code == dim1Code)
                || await dims.AnyAsync(x => x.CompanyId == stamp.CompanyId && x.ItemDim1Code == dim1Code, ct);
            if (exists)
                return;

            dims.Add(new WmsItemDim1
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ItemDim1Code = dim1Code,
                SortOrder = 0,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            await context.SaveChangesAsync(ct);

            context.Set<WmsItemDim1Desc>().Add(new WmsItemDim1Desc
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ItemDim1Code = dim1Code,
                LangCode = WmsDefaults.LangCode,
                ItemDim1Description = WmsImportText.Truncate(description, 200) ?? dim1Code,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
        }

        /// <summary>
        /// Varyantı döndürür; yoksa açar. Barkod ve belge satırları varyanta FK verdiği için yeni varyant hemen yazılır.
        /// </summary>
        public static async Task<(WmsItemVariant Variant, bool IsCreated)> EnsureVariantAsync(
            WmsDbContext context, WmsCatalogStamp stamp, string itemCode, string? colorCode, string? dim1Code, CancellationToken ct)
        {
            var variants = context.Set<WmsItemVariant>();
            var existing = variants.Local.FirstOrDefault(x => x.CompanyId == stamp.CompanyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code)
                ?? await variants.FirstOrDefaultAsync(x => x.CompanyId == stamp.CompanyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct);
            if (existing is not null)
                return (existing, false);

            var variant = new WmsItemVariant
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ItemCode = itemCode,
                ColorCode = colorCode,
                ItemDim1Code = dim1Code,
                UseInternet = true,
                IsActive = true,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            };
            variants.Add(variant);
            await context.SaveChangesAsync(ct);
            return (variant, true);
        }

        /// <summary>
        /// Ürün + renk + beden kombinasyonunun (partisiz) siteden gelen görsellerini sağlayıcı sırasıyla yazar. Elle eklenen görsel
        /// (SourceProvider boş) silinmez, sırası ve kapaklığı değişmez; site görselleri boş sıra numaralarına yazılır ve elle seçilmiş kapak
        /// yoksa ilk site görseli kapaktır. <paramref name="isReplace"/> false ise yalnızca hiç görseli olmayan kombinasyona eklenir. Liste
        /// boşsa dokunulmaz: sağlayıcının görsel göndermemesi var olan görselleri silmez.
        /// </summary>
        /// <returns>Görseller eklendi veya değiştiyse true.</returns>
        public static async Task<bool> SyncImagesAsync(WmsDbContext context, WmsCatalogStamp stamp, string itemCode, string? colorCode, string? dim1Code,
            IEnumerable<string?> imageUrls, bool isReplace, string sourceProvider, CancellationToken ct)
        {
            var urls = NormalizeImageUrls(imageUrls);
            if (urls.Count == 0)
                return false;

            var images = context.Set<WmsItemImage>();
            var existing = await images
                .Where(x => x.CompanyId == stamp.CompanyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code && x.BatchCode == null)
                .OrderBy(x => x.SortOrder)
                .ToListAsync(ct);
            var siteImages = existing.Where(x => x.SourceProvider is not null).ToList();
            var manualImages = existing.Where(x => x.SourceProvider is null).ToList();

            if (existing.Count > 0 && !isReplace)
                return false;
            if (siteImages.Count > 0 && siteImages.Select(x => x.ImageUrl).SequenceEqual(urls, StringComparer.Ordinal))
                return false;

            // Sıra UNIQUE kısıtındadır; yerinde güncelleme sıra çakıştırabileceği için eski site listesi önce silinir.
            if (siteImages.Count > 0)
            {
                images.RemoveRange(siteImages);
                await context.SaveChangesAsync(ct);
            }

            var usedOrders = manualImages.Select(x => x.SortOrder).ToHashSet();
            var manualUrls = manualImages.Select(x => x.ImageUrl).ToHashSet(StringComparer.Ordinal);
            var hasCover = manualImages.Any(x => x.IsDefault);
            var sortOrder = 0;
            var isFirst = true;
            foreach (var url in urls.Where(u => !manualUrls.Contains(u)))
            {
                do { sortOrder++; } while (usedOrders.Contains(sortOrder));
                images.Add(new WmsItemImage
                {
                    Id = Guid.NewGuid(),
                    CompanyId = stamp.CompanyId,
                    ItemCode = itemCode,
                    ColorCode = colorCode,
                    ItemDim1Code = dim1Code,
                    SortOrder = sortOrder,
                    ImageUrl = url,
                    IsDefault = isFirst && !hasCover,
                    IsActive = true,
                    SourceProvider = sourceProvider,
                    CreatedUserId = stamp.UserId,
                    LastUpdatedUserId = stamp.UserId,
                    CreatedDate = stamp.Now,
                    UpdatedDate = stamp.Now
                });
                isFirst = false;
            }

            await context.SaveChangesAsync(ct);
            return true;
        }

        /// <summary>
        /// Kombinasyonu kapsayan hiçbir görsel yoksa (ürün, renk veya beden seviyesinde) görseli renk seviyesinde açar.
        /// Sipariş satırı katalog kaynağı sayılmadığı için mevcut görseli değiştirmez.
        /// </summary>
        public static async Task EnsureImageAsync(WmsDbContext context, WmsCatalogStamp stamp, string itemCode, string? colorCode, string? dim1Code,
            string? imageUrl, string sourceProvider, CancellationToken ct)
        {
            if (NormalizeImageUrls([imageUrl]).Count == 0)
                return;

            var isCovered = await context.Set<WmsItemImage>().AnyAsync(x =>
                x.CompanyId == stamp.CompanyId && x.ItemCode == itemCode && x.IsActive
                && (x.ColorCode == null || x.ColorCode == colorCode)
                && (x.ItemDim1Code == null || x.ItemDim1Code == dim1Code), ct);
            if (!isCovered)
                await SyncImagesAsync(context, stamp, itemCode, colorCode, null, [imageUrl], isReplace: false, sourceProvider, ct);
        }

        private static List<string> NormalizeImageUrls(IEnumerable<string?>? imageUrls) =>
            (imageUrls ?? [])
                .Select(url => WmsImportText.Truncate(WmsImportText.Trim(url), MaxImageUrlLength))
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .ToList();

        public static async Task<WmsItem?> FindItemAsync(WmsDbContext context, Guid companyId, string itemCode, CancellationToken ct)
        {
            var items = context.Set<WmsItem>();
            return items.Local.FirstOrDefault(x => x.CompanyId == companyId && x.ItemCode == itemCode)
                ?? await items.FirstOrDefaultAsync(x => x.CompanyId == companyId && x.ItemCode == itemCode, ct);
        }
    }
}
