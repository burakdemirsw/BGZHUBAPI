using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Microsoft.Extensions.Caching.Memory;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// Mağazanın sipariş etiketleri. Siparişte yalnız etiket kimliği gelir (<c>orderTagIds</c>); AI Sohbet adını göstermek ve adla
/// süzmek için listeyi okur. Etiket listesi seyrek değişir: her soruda mağazaya yeniden sorulmasın diye kısa süre saklanır.
/// </summary>
public partial class IkasService
{
    private static readonly TimeSpan OrderTagsCacheDuration = TimeSpan.FromMinutes(10);

    public async Task<List<IkasOrderTagResponse>> GetOrderTagsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"ikas-order-tags:{companyId:N}";
        if (memoryCache.TryGetValue(cacheKey, out List<IkasOrderTagResponse>? cached) && cached is not null)
            return cached;

        var tags = await ExecuteWithLogContextAsync(companyId, "ikas_get_order_tags", async () =>
        {
            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasOrderTagData>>(
                companyId, IkasGraphQlQueries.ListOrderTagsQuery, cancellationToken: cancellationToken);

            return response?.Data?.ListOrderTag?
                .Where(tag => tag.Deleted != true && !string.IsNullOrWhiteSpace(tag.Id) && !string.IsNullOrWhiteSpace(tag.Name))
                .Select(tag => new IkasOrderTagResponse(tag.Id, tag.Name!.Trim()))
                .ToList() ?? [];
        });

        memoryCache.Set(cacheKey, tags, OrderTagsCacheDuration);
        return tags;
    }

    private sealed record IkasOrderTagData(List<IkasOrderTagItem>? ListOrderTag);
    private sealed record IkasOrderTagItem(string Id, string? Name, bool? Deleted);
}
