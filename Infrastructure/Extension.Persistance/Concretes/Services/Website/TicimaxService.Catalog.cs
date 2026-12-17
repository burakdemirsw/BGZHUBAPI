using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>Sitede tanımlı kategori ve markaların okunması (hediye çekini bir kategoriyle ya da markayla sınırlamak için).</summary>
public partial class TicimaxService
{
    private const string CategoriesToolName = "ticimax_get_categories";
    private const string BrandsToolName = "ticimax_get_brands";
    private const string CatalogLanguage = "tr";

    /// <inheritdoc />
    public Task<List<TicimaxCategory>> GetCategoriesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ExecuteProductSelectAsync<TicimaxCategory>(
            companyId,
            CategoriesToolName,
            new { },
            cancellationToken,
            async (client, webServiceCode) =>
            {
                // kategoriID 0 ve sayfalama yok: bütün kategoriler
                var categories = await client.SelectKategoriAsync(webServiceCode, 0, CatalogLanguage, null, null) ?? [];
                return categories
                    .Where(category => category.ID > 0 && !string.IsNullOrWhiteSpace(category.Tanim))
                    .Select(category => new TicimaxCategory(category.ID, category.PID, category.Tanim.Trim(), category.Aktif))
                    .ToList();
            });

    /// <inheritdoc />
    public Task<List<TicimaxBrand>> GetBrandsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ExecuteProductSelectAsync<TicimaxBrand>(
            companyId,
            BrandsToolName,
            new { },
            cancellationToken,
            async (client, webServiceCode) =>
            {
                // markaID ve kategoriID 0: bütün markalar
                var brands = await client.SelectMarkaAsync(webServiceCode, 0, 0, string.Empty) ?? [];
                return brands
                    .Where(brand => brand.ID > 0 && !string.IsNullOrWhiteSpace(brand.Tanim))
                    .Select(brand => new TicimaxBrand(brand.ID, brand.Tanim.Trim(), brand.Aktif))
                    .ToList();
            });
}
