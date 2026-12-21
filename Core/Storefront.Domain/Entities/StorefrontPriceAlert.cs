namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontPriceAlerts — ziyaretçinin "fiyatı düşünce haber ver" kaydı: ürünün fiyatı <see cref="BasePrice"/>'ın altına
/// inince numaraya bir kez SMS ya da adrese bir kez e-posta gider.
/// </summary>
public class StorefrontPriceAlert : StorefrontProductAlert
{
    /// <summary>İstek kaydedilirken ürünün en düşük fiyatı (KDV dahil; stokta olmayan seçenekler dahil).</summary>
    public decimal BasePrice { get; set; }
    public string CurrencyCode { get; set; } = "TRY";
    /// <summary>SMS'te / e-postada yazılan fiyat.</summary>
    public decimal? SentPrice { get; set; }
}
