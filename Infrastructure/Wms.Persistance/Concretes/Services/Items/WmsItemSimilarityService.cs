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
    /// <inheritdoc cref="IWmsItemSimilarityService" />
    /// <remarks>
    /// Bağ ürün kodu bazında ve yönlüdür (ürün → benzer ürün). Karşılıklı eklenen bağ iki satırdır; silerken karşılığı da silinir.
    /// </remarks>
    public sealed class WmsItemSimilarityService(WmsDbContext context) : IWmsItemSimilarityService
    {
        private const int DescriptionMaxLength = 100;

        /// <inheritdoc />
        public async Task AddSimilarAsync(Guid id, WmsItemSimilarityCreateRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var similarCode = request.SimilarItemCode?.Trim();
                if (string.IsNullOrEmpty(similarCode))
                    throw WmsErrors.ItemSimilarItemNotFound(string.Empty);
                if (string.Equals(similarCode, item.ItemCode, StringComparison.OrdinalIgnoreCase))
                    throw WmsErrors.ItemSimilarSelf;

                var similarItem = await context.Set<WmsItem>().AsNoTracking()
                    .Where(i => i.CompanyId == item.CompanyId && i.ItemCode == similarCode)
                    .Select(i => new { i.ItemCode })
                    .FirstOrDefaultAsync(ct)
                    ?? throw WmsErrors.ItemSimilarItemNotFound(similarCode);

                var typeCode = request.SimilarityTypeCode?.Trim();
                var type = await context.Set<WmsItemSimilarityType>().AsNoTracking()
                    .FirstOrDefaultAsync(t => t.CompanyId == item.CompanyId && t.SimilarityTypeCode == typeCode && t.IsActive, ct)
                    ?? throw WmsErrors.ItemSimilarityTypeNotFound;

                var stamp = WmsItemWrite.Stamp(item.CompanyId, userId);
                if (!await TryAddAsync(stamp, item.ItemCode, similarItem.ItemCode, type.SimilarityTypeCode, ct))
                    throw WmsErrors.ItemSimilarAlreadyExists;
                if (request.IsMutual)
                    await TryAddAsync(stamp, similarItem.ItemCode, item.ItemCode, type.SimilarityTypeCode, ct);
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task DeleteSimilarAsync(Guid id, Guid similarityId, CancellationToken cancellationToken = default)
        {
            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var item = await WmsItemWrite.LoadItemAsync(context, id, ct);
                var similarities = context.Set<WmsItemSimilarity>();
                var link = await similarities
                    .FirstOrDefaultAsync(s => s.Id == similarityId && s.CompanyId == item.CompanyId && s.ItemCode == item.ItemCode, ct)
                    ?? throw WmsErrors.ItemRecordNotInItem;

                var reverse = await similarities.FirstOrDefaultAsync(s => s.CompanyId == item.CompanyId && s.ItemCode == link.SimilarItemCode
                    && s.SimilarItemCode == link.ItemCode && s.SimilarityTypeCode == link.SimilarityTypeCode, ct);

                similarities.Remove(link);
                if (reverse is not null)
                    similarities.Remove(reverse);
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsSimilarityTypeOption> SaveTypeAsync(WmsSimilarityTypeSaveRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var description = WmsItemWrite.Clean(request.Description, DescriptionMaxLength) ?? throw WmsErrors.ItemDefinitionNameRequired;
            var stamp = WmsItemWrite.Stamp(request.CompanyId, userId);
            WmsItemSimilarityType? saved = null;

            await WmsItemWrite.InTransactionAsync(context, async ct =>
            {
                var types = context.Set<WmsItemSimilarityType>();
                var all = await types.Where(t => t.CompanyId == request.CompanyId).ToListAsync(ct);

                var code = string.IsNullOrWhiteSpace(request.SimilarityTypeCode)
                    ? null
                    : WmsItemWrite.RequireDefinitionCode(request.SimilarityTypeCode);
                var existing = code is null ? null : all.FirstOrDefault(t => string.Equals(t.SimilarityTypeCode, code, StringComparison.OrdinalIgnoreCase));

                if (all.Any(t => t != existing && WmsItemWrite.SameText(t.SimilarityTypeDescription, description)))
                    throw WmsErrors.ItemDefinitionNameExists(description);

                if (existing is null)
                {
                    existing = new WmsItemSimilarityType
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = request.CompanyId,
                        SimilarityTypeCode = code ?? WmsItemWrite.UniqueCodeFromName(description, all.Select(t => t.SimilarityTypeCode).ToList()),
                        CreatedUserId = userId,
                        CreatedDate = stamp.Now
                    };
                    types.Add(existing);
                }

                existing.SimilarityTypeDescription = description;
                existing.SortOrder = request.SortOrder;
                existing.IsActive = request.IsActive;
                existing.LastUpdatedUserId = userId;
                existing.UpdatedDate = stamp.Now;
                saved = existing;
            }, cancellationToken);

            return ToOption(saved!);
        }

        public static WmsSimilarityTypeOption ToOption(WmsItemSimilarityType type) =>
            new(type.SimilarityTypeCode, type.SimilarityTypeDescription, type.SortOrder, type.IsActive);

        private async Task<bool> TryAddAsync(ItemImport.WmsCatalogStamp stamp, string itemCode, string similarCode, string typeCode, CancellationToken ct)
        {
            var similarities = context.Set<WmsItemSimilarity>();
            var rows = await similarities.AsNoTracking()
                .Where(s => s.CompanyId == stamp.CompanyId && s.ItemCode == itemCode)
                .Select(s => new { s.SimilarItemCode, s.SimilarityTypeCode, s.SortOrder })
                .ToListAsync(ct);
            if (rows.Any(r => string.Equals(r.SimilarItemCode, similarCode, StringComparison.OrdinalIgnoreCase)
                && string.Equals(r.SimilarityTypeCode, typeCode, StringComparison.OrdinalIgnoreCase)))
                return false;

            similarities.Add(new WmsItemSimilarity
            {
                Id = Guid.NewGuid(),
                CompanyId = stamp.CompanyId,
                ItemCode = itemCode,
                SimilarItemCode = similarCode,
                SimilarityTypeCode = typeCode,
                SortOrder = rows.Count == 0 ? 1 : rows.Max(r => r.SortOrder) + 1,
                CreatedUserId = stamp.UserId,
                LastUpdatedUserId = stamp.UserId,
                CreatedDate = stamp.Now,
                UpdatedDate = stamp.Now
            });
            return true;
        }
    }
}
