using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Marketplace;
using Storefront.Application.Services;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.Combination;

/// <inheritdoc />
public class TicimaxStorefrontCombinationReader(ITicimaxService ticimaxService) : IStorefrontCombinationReader
{
    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetCombinedProductsAsync(Guid companyId, string productId, CancellationToken cancellationToken = default)
    {
        if (!int.TryParse(productId, NumberStyles.None, CultureInfo.InvariantCulture, out var productCardId) || productCardId <= 0)
            return [];

        var rows = await ticimaxService.GetProductCombinationsAsync(companyId, productCardId, cancellationToken);

        // Kombin bir üründe tanımlanır ama iki yönlü önerilir: ürün kombinin sahibiyse parçaları, parçasıysa sahibi. Kendi parçaları önce gelir.
        return rows
            .OrderBy(row => row.KombinUrunKartiId == productCardId ? 0 : 1)
            .ThenBy(row => row.Id)
            .Select(row => row.KombinUrunKartiId == productCardId ? row.UrunKartiId : row.KombinUrunKartiId)
            .Where(id => id > 0 && id != productCardId)
            .Distinct()
            .Select(id => id.ToString(CultureInfo.InvariantCulture))
            .ToList();
    }
}
