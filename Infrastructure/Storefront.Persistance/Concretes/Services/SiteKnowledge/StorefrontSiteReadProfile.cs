using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.SiteKnowledge;

/// <summary>
/// "AI ile Yap"ın sitenin işine (asistanın çalışma şekli, <see cref="StorefrontCodes.AssistantModes"/>) göre okuma ölçüsü. Ürün
/// satan sitede bilgi birkaç mağaza sayfasındadır (iade, kargo, iletişim); hizmet ve yazılım sitesinde ürün okunmadığı için
/// asistanın tek kaynağı Bilgi Bankası'dır, site daha geniş okunur ve her hizmet / özellik ayrı kayıt olur.
/// </summary>
/// <param name="Mode">Çalışma şekli; AI'ın talimatı buna göre yazılır.</param>
/// <param name="IsStore">Ürün satan site: mağaza konuları seçilir, menüdeki kategori sayfaları ve blog okunmaz.</param>
/// <param name="MaxPages">Açılan en fazla bilgi sayfası (verilen sayfa ve ana sayfa hariç).</param>
/// <param name="MaxPagesLength">AI'a giden sayfa metninin toplam en fazla karakteri; sayfalar arasında eşit paylaşılır.</param>
/// <param name="MaxItems">Hazırlanan en fazla kayıt.</param>
/// <param name="MaxContentLength">AI'dan istenen kayıt metninin en fazla karakteri.</param>
internal sealed record StorefrontSiteReadProfile(
    string Mode, bool IsStore, int MaxPages, int MaxPagesLength, int MaxItems, int MaxContentLength)
{
    public static StorefrontSiteReadProfile For(string? assistantMode) => assistantMode switch
    {
        StorefrontCodes.AssistantModes.Service or StorefrontCodes.AssistantModes.Software
            => new(assistantMode, IsStore: false, MaxPages: 30, MaxPagesLength: 120_000, MaxItems: 30, MaxContentLength: 900),
        _ => new(StorefrontCodes.AssistantModes.Sales, IsStore: true, MaxPages: 18, MaxPagesLength: 80_000, MaxItems: 20, MaxContentLength: 700),
    };
}
