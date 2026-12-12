using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Geography;

namespace Storefront.Application.Services;

/// <summary>Sohbetteki adres formunun il → ilçe → mahalle seçimi ve girilen adresin bu listeyle doğrulanması.</summary>
public interface IStorefrontGeographyService
{
    /// <summary>
    /// İlçe verilmezse ilin ilçeleri, verilirse o ilçenin mahalle ve köyleri (posta kodlarıyla), ada göre sıralı.
    /// </summary>
    Task<IReadOnlyList<StorefrontAddressOption>> GetOptionsAsync(string? city, string? district, CancellationToken cancellationToken = default);

    /// <summary>
    /// Girilen il, ilçe ve mahalleyi listedeki yazımıyla döner; listede yoksa STOREFRONT_130 - 132 fırlatır.
    /// Mahalle boş olabilir (listede olmayan yeni mahalle adres metnine yazılır).
    /// </summary>
    Task<StorefrontAddressLocation> ResolveAsync(string city, string district, string? quarter, CancellationToken cancellationToken = default);
}
