using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>Ekran servislerinin okuduğu görsel satırı (WmsItemImages).</summary>
    internal sealed record WmsItemImageRow(string ItemCode, string? ColorCode, string? ItemDim1Code, string? BatchCode, int SortOrder, bool IsDefault, string ImageUrl);

    /// <summary>
    /// Renk/beden kombinasyonunu kapsayan görseli seçer. WmsItemImages'ta boş renk/beden "tümü" demektir;
    /// en özel eşleşme kazanır (renk → beden → partisiz), eşitlikte kapak ve sıra belirler. CreateWmsViews.sql'deki
    /// WmsAllOrders görseli aynı kuralı SQL'de uygular.
    /// </summary>
    internal static class WmsItemImageLookup
    {
        public static async Task<List<WmsItemImageRow>> GetImagesAsync(this WmsDbContext context, Guid companyId,
            IReadOnlyCollection<string> itemCodes, CancellationToken ct)
        {
            if (itemCodes.Count == 0)
                return [];

            return await context.Set<WmsItemImage>().AsNoTracking()
                .Where(m => m.CompanyId == companyId && itemCodes.Contains(m.ItemCode) && m.IsActive)
                .Select(m => new WmsItemImageRow(m.ItemCode, m.ColorCode, m.ItemDim1Code, m.BatchCode, m.SortOrder, m.IsDefault, m.ImageUrl))
                .ToListAsync(ct);
        }

        /// <summary>Kombinasyonu kapsayan en özel görsel; renk/beden verilmezse ürünün genel görseli öne alınır.</summary>
        public static string? FindImageUrl(IEnumerable<WmsItemImageRow> images, string? itemCode, string? colorCode, string? itemDim1Code) =>
            images
                .Where(m => WmsDescriptionLookups.SameCode(m.ItemCode, itemCode)
                    && (m.ColorCode is null || WmsDescriptionLookups.SameCode(m.ColorCode, colorCode))
                    && (m.ItemDim1Code is null || WmsDescriptionLookups.SameCode(m.ItemDim1Code, itemDim1Code)))
                .OrderBy(m => m.ColorCode is null)
                .ThenBy(m => m.ItemDim1Code is null)
                .ThenBy(m => m.BatchCode is not null)
                .ThenByDescending(m => m.IsDefault)
                .ThenBy(m => m.SortOrder)
                .Select(m => m.ImageUrl)
                .FirstOrDefault();

        /// <summary>Ürün kartının kapak görseli: genel görsel, yoksa herhangi bir renk/bedenin kapağı.</summary>
        public static string? FindCardImageUrl(IEnumerable<WmsItemImageRow> images) =>
            images
                .OrderBy(m => m.ColorCode is not null)
                .ThenBy(m => m.ItemDim1Code is not null)
                .ThenBy(m => m.BatchCode is not null)
                .ThenByDescending(m => m.IsDefault)
                .ThenBy(m => m.SortOrder)
                .Select(m => m.ImageUrl)
                .FirstOrDefault();
    }
}
