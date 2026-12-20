using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <inheritdoc cref="IWmsItemGalleryService" />
    /// <remarks>
    /// Fotoğraflar ürün + renk + beden grubunda sıralıdır, her grubun bir kapağı vardır (UX_WmsItemImages_Default). Elle eklenen
    /// fotoğrafın kaynağı (SourceProvider) boştur: ürün aktarımı onu silmez, sırasını ve kapağını değiştirmez.
    /// </remarks>
    public sealed class WmsItemGalleryService(WmsDbContext context) : IWmsItemGalleryService
    {
        private const int ImageUrlMaxLength = 1000;

        /// <inheritdoc />
        public async Task AddImageAsync(Guid id, WmsItemImageCreateRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var url = WmsItemWrite.Clean(request.ImageUrl, ImageUrlMaxLength);
            if (url is null || !IsImageUrl(url))
                throw WmsErrors.ItemImageUrlInvalid;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var colorCode = WmsItemWrite.Clean(request.ColorCode, WmsItemWrite.CodeMaxLength);
                var dim1Code = WmsItemWrite.Clean(request.ItemDim1Code, WmsItemWrite.CodeMaxLength);
                if (colorCode is not null && !await context.Set<WmsColor>().AnyAsync(c => c.CompanyId == item.CompanyId && c.ColorCode == colorCode, ct))
                    throw WmsErrors.ItemCardInvalidOption("renk");
                if (dim1Code is not null && !await context.Set<WmsItemDim1>().AnyAsync(d => d.CompanyId == item.CompanyId && d.ItemDim1Code == dim1Code, ct))
                    throw WmsErrors.ItemCardInvalidOption("beden");

                var group = await context.Set<WmsItemImage>()
                    .Where(m => m.CompanyId == item.CompanyId && m.ItemCode == item.ItemCode
                        && m.ColorCode == colorCode && m.ItemDim1Code == dim1Code && m.BatchCode == null)
                    .Select(m => new { m.SortOrder, m.IsDefault })
                    .ToListAsync(ct);

                var now = DateTime.UtcNow;
                context.Set<WmsItemImage>().Add(new WmsItemImage
                {
                    Id = Guid.NewGuid(),
                    CompanyId = item.CompanyId,
                    ItemCode = item.ItemCode,
                    ColorCode = colorCode,
                    ItemDim1Code = dim1Code,
                    SortOrder = group.Count == 0 ? 1 : group.Max(m => m.SortOrder) + 1,
                    ImageUrl = url,
                    IsDefault = !group.Any(m => m.IsDefault),
                    IsActive = true,
                    SourceProvider = null,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task SetDefaultImageAsync(Guid id, Guid imageId, Guid userId, CancellationToken cancellationToken = default)
        {
            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var (target, group) = await LoadGroupAsync(id, imageId, ct);
                if (target.IsDefault)
                    return;

                var now = DateTime.UtcNow;
                // Grubun kapağı tektir (filtreli UNIQUE index): eskisi önce kaldırılıp yazılır.
                foreach (var image in group.Where(m => m.IsDefault))
                {
                    image.IsDefault = false;
                    image.LastUpdatedUserId = userId;
                    image.UpdatedDate = now;
                }
                await context.SaveChangesAsync(ct);

                target.IsDefault = true;
                target.LastUpdatedUserId = userId;
                target.UpdatedDate = now;
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteImageAsync(Guid id, Guid imageId, Guid userId, CancellationToken cancellationToken = default)
        {
            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var (target, group) = await LoadGroupAsync(id, imageId, ct);
                context.Set<WmsItemImage>().Remove(target);
                await context.SaveChangesAsync(ct);

                // Kapak silinirse gruptaki ilk fotoğraf kapak olur.
                if (target.IsDefault && group.Where(m => m.Id != target.Id).OrderBy(m => m.SortOrder).FirstOrDefault() is { } next)
                {
                    next.IsDefault = true;
                    next.LastUpdatedUserId = userId;
                    next.UpdatedDate = DateTime.UtcNow;
                }
            }, cancellationToken);
        }

        /// <summary>Fotoğrafı ve aynı ürün + renk + beden + parti grubundaki öteki fotoğrafları (izlenen) okur.</summary>
        private async Task<(WmsItemImage Target, System.Collections.Generic.List<WmsItemImage> Group)> LoadGroupAsync(Guid id, Guid imageId, CancellationToken ct)
        {
            var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
            var target = await context.Set<WmsItemImage>()
                .FirstOrDefaultAsync(m => m.Id == imageId && m.CompanyId == item.CompanyId && m.ItemCode == item.ItemCode, ct)
                ?? throw WmsErrors.ItemRecordNotInItem;

            var group = await context.Set<WmsItemImage>()
                .Where(m => m.CompanyId == item.CompanyId && m.ItemCode == item.ItemCode
                    && m.ColorCode == target.ColorCode && m.ItemDim1Code == target.ItemDim1Code && m.BatchCode == target.BatchCode)
                .ToListAsync(ct);
            return (target, group);
        }

        /// <summary>Yüklenen dosyanın adresi (/ ile başlayan) ya da http(s) adresi.</summary>
        private static bool IsImageUrl(string url) =>
            url.StartsWith('/')
            || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));
    }
}
