using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCatalogImages — resimle arama için taranan ürün görseli. Görselin vektörü Qdrant'tadır ve kimliği bu satırın
/// <see cref="BaseEntity.Id"/>'sidir; tablo hangi görselin tarandığını, beklediğini ya da okunamadığını tutar.
/// </summary>
public class StorefrontCatalogImage : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public string ExternalProductId { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    /// <summary>Aynı görselin sitedeki küçük kopyası; tarama bunu indirir (asıl görsel onlarca kat büyük olabilir). Yoksa null.</summary>
    public string? SmallImageUrl { get; set; }
    /// <summary>Görselin ürün sayfasındaki sırası; ana görsel 0'dır ve önce taranır.</summary>
    public int SortOrder { get; set; }
    /// <summary>StorefrontCodes.ImageStatuses</summary>
    public byte StatusCode { get; set; }
    public int AttemptCount { get; set; }
    /// <summary>Okunamayan görselin yeniden deneneceği tarih.</summary>
    public DateTime? NextAttemptDate { get; set; }
    /// <summary>Vektörü üreten model; model değişince görsel yeniden taranır.</summary>
    public string? ModelVersion { get; set; }
    public DateTime? IndexedDate { get; set; }
    public string? LastErrorMessage { get; set; }
}
