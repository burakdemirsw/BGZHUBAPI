using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using ProductApi = TicimaxProductService;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>Sitede tanımlı kombin ürünlerin okunması.</summary>
public partial class TicimaxService
{
    private const string ProductCombinationsToolName = "ticimax_get_product_combinations";

    /// <inheritdoc />
    public Task<List<ProductApi.KombinUrun>> GetProductCombinationsAsync(Guid companyId, int productCardId, CancellationToken cancellationToken = default)
    {
        if (productCardId <= 0)
            throw new ArgumentOutOfRangeException(nameof(productCardId), "productCardId 0'dan büyük olmalıdır.");

        return ExecuteProductSelectAsync<ProductApi.KombinUrun>(
            companyId,
            ProductCombinationsToolName,
            new { productCardId },
            cancellationToken,
            async (client, webServiceCode) =>
            {
                // Süzgeç iki alanı birlikte arar; ürünün kombinin sahibi ya da parçası olduğu kayıtlar ayrı okunur.
                var owned = await SelectCombinationsAsync(client, webServiceCode, new ProductApi.SelectKombinUrunFiltre { Aktif = 1, KombinUrunKartiId = productCardId });
                var containing = await SelectCombinationsAsync(client, webServiceCode, new ProductApi.SelectKombinUrunFiltre { Aktif = 1, UrunKartiId = productCardId });

                return owned
                    .Concat(containing)
                    .Where(row => row.KombinUrunAktif && (row.KombinUrunKartiId == productCardId || row.UrunKartiId == productCardId))
                    .DistinctBy(row => row.Id)
                    .ToList();
            });
    }

    private static async Task<IReadOnlyList<ProductApi.KombinUrun>> SelectCombinationsAsync(
        ProductApi.UrunServisClient client, string webServiceCode, ProductApi.SelectKombinUrunFiltre filter)
    {
        var response = await client.SelectKombinUrunAsync(webServiceCode, filter);
        if (response?.IsError == true)
            throw AppErrors.TicimaxApiError(string.IsNullOrWhiteSpace(response.ErrorMessage) ? null : response.ErrorMessage);

        return response?.KombinUrunList ?? [];
    }
}
