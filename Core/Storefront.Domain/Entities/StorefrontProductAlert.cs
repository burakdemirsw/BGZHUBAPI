using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// Ziyaretçinin bir ürün için beklediği haberin ortak alanları ("gelince haber ver", "fiyatı düşünce haber ver"). Haber SMS ya da
/// e-postayla gider (StorefrontWidget.ProductAlertChannel): kayıtta ikisinden yalnız biri doludur. Kendi tablosu yoktur; her haber
/// türü kendi tablosuna yazılır.
/// </summary>
public abstract class StorefrontProductAlert : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Ürünün okunduğu e-ticaret eklentisi.</summary>
    public Guid CompanyExtensionId { get; set; }
    public Guid SessionId { get; set; }
    /// <summary>SMS'in gideceği numara (5XXXXXXXXX); haber e-postayla gidecekse boş.</summary>
    public string? Phone { get; set; }
    /// <summary>Haberin gideceği e-posta (küçük harf); haber SMS ile gidecekse boş.</summary>
    public string? Email { get; set; }
    public string ExternalProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    /// <summary>StorefrontCodes.ProductAlertStatuses</summary>
    public byte StatusCode { get; set; }
    /// <summary>Ürüne bakılırken dizindeki son güncelleme tarihi; ürün yeniden güncellenmeden bir daha bakılmaz.</summary>
    public DateTime? CheckedDate { get; set; }
    /// <summary>Okunamayan ürün ya da gönderilemeyen SMS / e-posta bu zamandan önce yeniden denenmez.</summary>
    public DateTime? NextTryDate { get; set; }
    /// <summary>Başarısız gönderim denemesi.</summary>
    public int TryCount { get; set; }
    public DateTime? SentDate { get; set; }
    public string? ErrorMessage { get; set; }
    /// <summary>Beklenen olay bu tarihe kadar olmazsa beklemekten vazgeçilir.</summary>
    public DateTime ExpireDate { get; set; }
}
