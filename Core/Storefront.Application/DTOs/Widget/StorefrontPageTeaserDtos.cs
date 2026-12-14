namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Sitenin belli bir sayfasında kendiliğinden açılan balonun ayarı (dbo.StorefrontWidgets.PageTeasersJson). Page: product (ürün
/// sayfası) ya da cart (sepet). Text: balonda yazan; boşsa hazır metin kullanılır. DelaySeconds: ziyaretçinin o sayfada kaç saniye
/// kalınca çıkacağı (3-300).
/// </summary>
public sealed record StorefrontPageTeaserSetting(string Page, bool IsEnabled, string? Text, int DelaySeconds);

/// <summary>Widget'a giden balon: yalnız açık olanlar, yazısı hazır metinle tamamlanmış olarak.</summary>
public sealed record StorefrontPageTeaserResponse(string Page, string Text, int DelaySeconds);
