using System;
using System.Collections.Generic;

namespace Extension.Domain.Entities
{
    /// <summary>Eklenti bildirimi (webhook) sabitleri. Adres: <c>api/integrations/{provider}/webhook/{resource}/{token}</c>.</summary>
    public static class ExtensionWebhookCodes
    {
        /// <summary>Bildirim alabilen sağlayıcılar (dbo.ExtensionDefinitions.Code, <c>ExtensionCodeNormalizer</c> ile).</summary>
        public static class Providers
        {
            public const string Ticimax = "ticimax";
        }

        /// <summary>Adresteki bildirim türü.</summary>
        public static class Resources
        {
            public const string Order = "order";
            public const string Product = "product";
        }

        /// <summary>Sağlayıcının bildirim türleri; adres yalnız bunlar için açıktır.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> SupportedResources =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                [Providers.Ticimax] = [Resources.Order, Resources.Product],
            };

        /// <summary>Kaydın numarası olarak okunan alanlar, sırayla (ilk dolu olan).</summary>
        public static readonly IReadOnlyDictionary<string, string[]> ExternalIdFields =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                [Resources.Order] = ["SiparisNo", "SiparisID", "ID"],
                [Resources.Product] = ["UrunKartiID", "UrunID", "StokKodu", "ID"],
            };

        /// <summary>ExtensionWebhookEvents.StatusCode</summary>
        public static class EventStatuses
        {
            /// <summary>En az bir uygulama bildirimi aldı.</summary>
            public const byte Delivered = 1;

            /// <summary>Bildirimi alan uygulama yok (ör. ürün bildirimi, uygulama bu siteyi kullanmıyor); yalnız kaydedildi.</summary>
            public const byte Ignored = 2;

            /// <summary>Uygulamaya iletilirken hata oluştu.</summary>
            public const byte Failed = 3;
        }

        /// <summary>Bu kadar günden eski bildirim kayıtları silinir.</summary>
        public const int RetentionDays = 30;
    }
}
