using System;

namespace Wms.Domain.Enums
{
    /// <summary>
    /// Sipariş Takip &amp; İade müşteri sayfasının tasarımı (<c>panel_theme</c> ayarı, Ayarlar → Müşteri Sayfası). Tasarımların
    /// ekrandaki adı ve görünümü client'tadır; API yalnız kodu saklar ve müşteri sayfasına döner.
    /// </summary>
    public static class OrderTrackingPanelThemes
    {
        /// <summary>Sade kartlar (varsayılan).</summary>
        public const string Classic = "classic";

        /// <summary>Siparişin aşamaları tek çizgide.</summary>
        public const string Route = "route";

        /// <summary>Alışveriş fişi; iade kodu barkodlu kupon.</summary>
        public const string Receipt = "receipt";

        /// <summary>Üst bant firmanın renginde, ürünler büyük kartlarda.</summary>
        public const string Showcase = "showcase";

        public static readonly string[] All = [Classic, Route, Receipt, Showcase];

        /// <summary>Bilinen değerse küçük harfli hâli, değilse null.</summary>
        public static string? Normalize(string? value)
            => value?.Trim().ToLowerInvariant() is { } theme && Array.IndexOf(All, theme) >= 0 ? theme : null;
    }
}
