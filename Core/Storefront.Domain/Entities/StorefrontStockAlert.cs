namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontStockAlerts — ziyaretçinin "gelince haber ver" kaydı: stokta olmayan varyant yeniden satılabilir olunca
/// numaraya bir kez SMS ya da adrese bir kez e-posta gider.
/// </summary>
public class StorefrontStockAlert : StorefrontProductAlert
{
    public string ExternalVariantId { get; set; } = string.Empty;
    public string? VariantLabel { get; set; }
}
