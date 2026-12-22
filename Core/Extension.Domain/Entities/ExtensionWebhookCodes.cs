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

            /// <summary>ikas: adresler ikas'a API'den kaydedilir (<c>saveWebhook</c>), kullanıcı adı / şifre yoktur.</summary>
            public const string Ikas = "ikas";

            /// <summary>
            /// Shopify: adresler Shopify'a API'den kaydedilir (<c>webhookSubscriptionCreate</c>), kullanıcı adı / şifre yoktur. Gövde
            /// sarmalsız kayıttır (<c>{ "id": …, … }</c>).
            /// </summary>
            public const string Shopify = "shopify";
        }

        /// <summary>Adresteki bildirim türü.</summary>
        public static class Resources
        {
            /// <summary>
            /// Var olan siparişteki değişiklik (Ticimax "Sipariş Durumu Değiştirildi" ve diğer sipariş işlemleri; ikas
            /// <c>store/order/updated</c>; Shopify <c>orders/updated</c>, <c>orders/cancelled</c>).
            /// </summary>
            public const string Order = "order";

            /// <summary>
            /// Yeni sipariş (Ticimax "Sipariş Oluştu", ikas <c>store/order/created</c>, Shopify <c>orders/create</c>); site bunu durum
            /// değişikliği olarak bildirmez.
            /// </summary>
            public const string OrderCreated = "order-created";

            public const string Product = "product";

            /// <summary>Siparişin ödemesi (Ticimax "Ödeme Durumu Değiştirildi", "Başarılı Ödeme Oluştu").</summary>
            public const string Payment = "payment";

            /// <summary>Müşterinin sitede yaptığı havale bildirimi (Ticimax "Üye Havale Bildirimi Ekledi"); ödemenin geldiğini göstermez.</summary>
            public const string TransferNotice = "transfer-notice";

            /// <summary>
            /// Ürünün stok kaydındaki değişiklik (ikas <c>store/stock/created</c>, <c>store/stock/updated</c>; Shopify
            /// <c>inventory_levels/update</c>: gövdede ürün değil stok kaydı (<c>inventory_item_id</c>) vardır).
            /// </summary>
            public const string Stock = "stock";
        }

        /// <summary>Sağlayıcının bildirim türleri; adres yalnız bunlar için açıktır.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> SupportedResources =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                [Providers.Ticimax] = [Resources.Order, Resources.OrderCreated, Resources.Product, Resources.Payment, Resources.TransferNotice],
                // ikas'ta da yeni sipariş (store/order/created) ve değişen sipariş (store/order/updated) ayrı adrese gelir: ikas'ın
                // gövdesi hangisi olduğunu söylemiyor, uygulamalar Ticimax'teki gibi adresten anlar.
                [Providers.Ikas] = [Resources.Order, Resources.OrderCreated, Resources.Product, Resources.Stock],
                // Shopify konu (topic) başına ayrı adres tutar; türler ikas'takiyle aynıdır (ShopifyWebhookSubscriber eşler).
                [Providers.Shopify] = [Resources.Order, Resources.OrderCreated, Resources.Product, Resources.Stock],
            };

        /// <summary>
        /// Adresleri sitenin API'sinden bizim kaydettiğimiz sağlayıcılar (<c>IExtensionWebhookSubscriber</c>); kullanıcı panelde bir şey
        /// girmez, kullanıcı adı / şifre oluşturulmaz.
        /// </summary>
        public static readonly IReadOnlySet<string> AutoRegisteredProviders =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Providers.Ikas, Providers.Shopify };

        /// <summary>Kaydın numarası olarak okunan alanlar, sırayla (ilk dolu olan).</summary>
        public static readonly IReadOnlyDictionary<string, string[]> ExternalIdFields =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                [Resources.Order] = ["SiparisNo", "orderNumber", "order_number", "SiparisID", "ID"],
                [Resources.OrderCreated] = ["SiparisNo", "orderNumber", "order_number", "SiparisID", "ID"],
                [Resources.Product] = ["UrunKartiID", "UrunID", "StokKodu", "ID"],
                [Resources.Payment] = ["SiparisNo", "SiparisID", "ID"],
                [Resources.TransferNotice] = ["SiparisNo", "SiparisID", "UyeID", "ID"],
                [Resources.Stock] = ["productId", "variantId", "inventory_item_id", "id"],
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

            /// <summary>Adres doğru ama sitenin gönderdiği kullanıcı adı / şifre hatalı; işlenmedi, siteye 401 döndü.</summary>
            public const byte Rejected = 4;
        }

        /// <summary>Reddedilen bildirimin sonuç metni bununla başlar; devamında kullanıcı adı mı şifre mi tutmadığı yazar.</summary>
        public const string RejectedMessagePrefix = "Reddedildi: ";

        /// <summary>Yeni şifre oluşturulunca eskisi bu kadar saat daha kabul edilir (sitedeki satırları güncelleme süresi).</summary>
        public const int OldPasswordHours = 24;

        /// <summary>
        /// Bu kadar günden eski bildirim kayıtları silinir. Bildirim işlendikten sonra yalnız E-Ticaret SMS'in Gelen Bildirimler
        /// ekranı okur; yoğun mağazada (ikas) günde ~80 MB yazıldığından süre kısa tutulur.
        /// </summary>
        public const int RetentionDays = 7;
    }
}
