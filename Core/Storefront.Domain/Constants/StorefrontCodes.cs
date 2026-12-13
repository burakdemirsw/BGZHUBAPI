namespace Storefront.Domain.Constants;

/// <summary>
/// Storefront tablolarındaki sabit kodlar. Değerler SQL'deki CHECK kısıtlarıyla aynıdır;
/// biri değişirse migration da değişir.
/// </summary>
public static class StorefrontCodes
{
    /// <summary>dbo.StorefrontCustomerCommunications.CommunicationTypeCode</summary>
    public static class CommunicationTypes
    {
        public const byte Mobile = 1;
        public const byte Email = 2;
    }

    /// <summary>dbo.StorefrontCustomerAddresses.AddressTypeCode</summary>
    public static class AddressTypes
    {
        public const byte Shipping = 1;
        public const byte Billing = 2;
    }

    /// <summary>dbo.StorefrontChatMessages.RoleCode</summary>
    public static class MessageRoles
    {
        public const byte Visitor = 1;
        public const byte Assistant = 2;
        /// <summary>Panelden yazan müşteri temsilcisi.</summary>
        public const byte Operator = 3;
    }

    /// <summary>dbo.StorefrontCatalogImages.StatusCode</summary>
    public static class ImageStatuses
    {
        /// <summary>Taranmayı bekliyor.</summary>
        public const byte Pending = 1;
        public const byte Indexed = 2;
        /// <summary>İndirilemedi ya da okunamadı; sınırlı sayıda yeniden denenir.</summary>
        public const byte Failed = 3;
        /// <summary>Ürünün görselleri arasında artık yok; vektörüyle birlikte silinecek.</summary>
        public const byte Removed = 4;
    }

    /// <summary>Panelin canlı bildirimindeki olay türü (StorefrontChatHub → "StorefrontChatActivity").</summary>
    public static class ActivityKinds
    {
        /// <summary>Sohbete yeni mesaj yazıldı (ziyaretçi, AI ya da temsilci).</summary>
        public const string Message = "message";
        /// <summary>Sohbetin durumu değişti (AI durduruldu / açıldı, okundu, atandı, arşivlendi, mesaj silindi, puan verildi, cevap değerlendirildi).</summary>
        public const string State = "state";
        /// <summary>Ziyaretçi sohbetteki cevapları gördü.</summary>
        public const string Seen = "seen";
        /// <summary>Ziyaretçi şu an yazıyor (kaydedilmez; ekranda birkaç saniye gösterilir).</summary>
        public const string Typing = "typing";
        /// <summary>Sohbetteki bir mesaj değişti: tepki, düzenleme, yıldız (mesajın son hâli gelir).</summary>
        public const string MessageChanged = "message_changed";
        /// <summary>Temsilcinin mesajları ziyaretçinin tarayıcısına ulaştı.</summary>
        public const string Delivered = "delivered";
    }

    /// <summary>dbo.StorefrontCarts.StatusCode</summary>
    public static class CartStatuses
    {
        public const byte Open = 1;
        public const byte Ordered = 2;
        public const byte Abandoned = 3;
    }

    /// <summary>dbo.StorefrontOrders.StatusCode</summary>
    public static class OrderStatuses
    {
        public const byte Sending = 1;
        public const byte Sent = 2;
        public const byte Failed = 3;
        /// <summary>Kartla ödeme formu açıldı, ödeme beklenir; site henüz siparişi bilmez. Panelde taslak sayılır.</summary>
        public const byte AwaitingPayment = 4;
    }

    /// <summary>dbo.StorefrontPayments.StatusCode</summary>
    public static class PaymentStatuses
    {
        public const byte Pending = 1;
        public const byte Paid = 2;
        /// <summary>Reddedildi ya da süresi doldu. Müşteri aynı formda yeniden denerse sonradan Paid olabilir.</summary>
        public const byte Failed = 3;
    }

    /// <summary>dbo.StorefrontPaymentAccounts.ProviderCode</summary>
    public static class PaymentProviders
    {
        public const string PayTr = "paytr";
    }

    /// <summary>dbo.StorefrontPaymentMethods.Code (seed'lenen kodlar)</summary>
    public static class PaymentMethods
    {
        public const string BankTransfer = "bank_transfer";
        public const string CashOnDeliveryCash = "cod_cash";
        public const string CashOnDeliveryCard = "cod_card";
        /// <summary>Kartla online ödeme; mağazanın PayTR hesabı tanımlıysa sunulur.</summary>
        public const string CardOnline = "card_online";
    }

    /// <summary>dbo.StorefrontWidgets.Position</summary>
    public static class WidgetPositions
    {
        public const string Right = "right";
        public const string Left = "left";
    }

    /// <summary>dbo.StorefrontWidgets.LauncherStyle: sitedeki sohbet düğmesinin biçimi (widget.js çizer).</summary>
    public static class LauncherStyles
    {
        /// <summary>Yalnız simge olan yuvarlak düğme.</summary>
        public const string Round = "round";
        /// <summary>Sohbetin başlığı ve simge olan dikdörtgen çubuk.</summary>
        public const string Bar = "bar";

        public static readonly string[] All = [Round, Bar];
    }

    /// <summary>
    /// dbo.StorefrontWidgets.ThemeCode: sohbet penceresinin hazır görünümü. Görünümleri widget.js (THEMES ve sf-theme-*
    /// stilleri) çizer; yeni tema orada, burada ve panelin tema seçiminde tanımlanır.
    /// </summary>
    public static class WidgetThemes
    {
        /// <summary>Gradyanlı başlık, yuvarlak balonlar.</summary>
        public const string Classic = "classic";
        /// <summary>Düz renk başlık, keskin köşeler, ince yazı; simgesiz.</summary>
        public const string Boutique = "boutique";
        /// <summary>Açık renk başlık, çok yuvarlak hatlar.</summary>
        public const string Soft = "soft";
        /// <summary>Koyu zemin.</summary>
        public const string Dark = "dark";

        public static readonly string[] All = [Classic, Boutique, Soft, Dark];
    }

    /// <summary>dbo.StorefrontWidgets.VisibilityMode: sohbetin sitede göründüğü zaman (mesai saatlerine göre).</summary>
    public static class VisibilityModes
    {
        public const string Always = "always";
        /// <summary>Yalnız mesai saatlerinde.</summary>
        public const string Within = "within";
        /// <summary>Yalnız mesai saatleri dışında; mesai olmayan günlerde bütün gün.</summary>
        public const string Outside = "outside";
    }

    /// <summary>dbo.StorefrontWidgets.ShortcutsJson → type: yönlendirme düğmesine basınca ne olacağı.</summary>
    public static class ShortcutTypes
    {
        /// <summary>Şirketin sipariş takip sayfası açılır; adresi sunucu üretir.</summary>
        public const string OrderTracking = "order_tracking";
        /// <summary>Girilen sayfa açılır.</summary>
        public const string Link = "link";
        /// <summary>Sohbet açılır ve hazır soru sorulur.</summary>
        public const string Message = "message";
    }

    /// <summary>dbo.StorefrontClicks.ClickType: sohbeti açma ve ürün düğmeleri; yönlendirme tıklamalarında <see cref="ShortcutTypes"/> değerleri yazılır.</summary>
    public static class ClickTypes
    {
        public const string ChatOpen = "chat_open";
        /// <summary>"Ürünü İncele" (ürün kartının görseli ve adı da aynı detayı açar).</summary>
        public const string ProductDetails = "product_details";
        /// <summary>"Sepete ekle".</summary>
        public const string ProductCart = "product_cart";
        /// <summary>"Sitede aç": ürünün sitedeki sayfası.</summary>
        public const string ProductSite = "product_site";
    }

    /// <summary>dbo.StorefrontClicks.Placement: tıklanan düğmenin sitede durduğu yer.</summary>
    public static class ClickPlacements
    {
        /// <summary>Sohbet düğmesinin kendisi ve çevresinde açılan düğmeler.</summary>
        public const string Launcher = "launcher";
        /// <summary>Sohbet düğmesinden çıkan balon.</summary>
        public const string Teaser = "teaser";
        /// <summary>Yeni sohbetin başı.</summary>
        public const string Chat = "chat";
        /// <summary>Asistanın cevabında gösterdiği sayfa.</summary>
        public const string Assistant = "assistant";
        /// <summary>Sohbetteki ürün kartı.</summary>
        public const string ProductCard = "product_card";
        /// <summary>Sohbetin içinde açılan ürün detayı.</summary>
        public const string ProductSheet = "product_sheet";
    }

    /// <summary>Müşteri / adres kaynağı (dbo.StorefrontCustomerSources.SourceProvider).</summary>
    public static class SourceProviders
    {
        public const string Ticimax = "ticimax";
        public const string Ikas = "ikas";

        /// <summary>Sohbetin bağlanabileceği siteler (ürün okunur). Sipariş alınıp alınmadığı ayrıdır: sipariş uyarlayıcısı olan platformda alınır.</summary>
        public static readonly string[] Supported = [Ticimax, Ikas];
    }

    /// <summary>dbo.StorefrontCatalogSyncStates.LastRunStatus</summary>
    public static class SyncStatuses
    {
        public const byte Succeeded = 1;
        public const byte Failed = 2;
    }

    /// <summary>Sohbet kartlarının türü (widget bu değere göre çizer).</summary>
    public static class CardTypes
    {
        public const string Product = "product";
        public const string CartAdded = "cart_added";
        public const string Cart = "cart";
        public const string CustomerForm = "customer_form";
        public const string PhoneVerification = "phone_verification";
        public const string AddressForm = "address_form";
        /// <summary>Sitedeki kayıtlı teslimat adresleri: biri kullanılsın mı, yeni adres mi girilsin.</summary>
        public const string SavedAddresses = "saved_addresses";
        public const string PaymentOptions = "payment_options";
        public const string OrderSummary = "order_summary";
        public const string OrderResult = "order_result";
        /// <summary>Kartla ödeme: PayTR'nin ödeme formunu açan kart.</summary>
        public const string CardPayment = "card_payment";
        /// <summary>Bir sayfaya yönlendiren düğme (sipariş takip, iade koşulları vb.).</summary>
        public const string Link = "link";
        /// <summary>Ziyaretçi mesajında: yazarken detayına baktığı ürün.</summary>
        public const string ViewedProduct = "viewed_product";
        /// <summary>Ziyaretçi mesajında: gönderdiği fotoğraf.</summary>
        public const string Photo = "photo";
        /// <summary>Temsilci mesajında: gönderdiği fotoğraf, video ya da belge.</summary>
        public const string Attachment = "attachment";
        /// <summary>Sesli mesaj (ziyaretçi ya da temsilci); yazıya dökülmüş hâli mesajın metnindedir.</summary>
        public const string Voice = "voice";
        /// <summary>Konum (site sohbetinden gönderilmez; WhatsApp gibi kanallardan gelen mesaj için).</summary>
        public const string Location = "location";
        /// <summary>Kişi kartı (site sohbetinden gönderilmez; WhatsApp gibi kanallardan gelen mesaj için).</summary>
        public const string Contact = "contact";
        /// <summary>Çıkartma (site sohbetinden gönderilmez; WhatsApp gibi kanallardan gelen mesaj için).</summary>
        public const string Sticker = "sticker";
    }

    /// <summary>Temsilcinin gönderdiği dosyanın türü (attachment kartının kind alanı).</summary>
    public static class AttachmentKinds
    {
        public const string Image = "image";
        public const string Video = "video";
        public const string Document = "document";
    }

    /// <summary>Kart düğmelerinin gönderdiği işlemler (POST storefront-chat/action).</summary>
    public static class ChatActions
    {
        public const string AddToCart = "add_to_cart";
        public const string ViewCart = "view_cart";
        public const string UpdateCartQuantity = "update_cart_quantity";
        public const string RemoveFromCart = "remove_from_cart";

        // Sipariş tamamlama adımları
        public const string StartCheckout = "start_checkout";
        public const string SaveCustomer = "save_customer";
        public const string VerifyPhone = "verify_phone";
        public const string ResendCode = "resend_code";
        public const string SaveAddress = "save_address";
        /// <summary>Sitedeki kayıtlı adreslerden biri seçildi (savedAddressId).</summary>
        public const string UseSavedAddress = "use_saved_address";
        /// <summary>Kayıtlı adres yerine yeni adres girilecek.</summary>
        public const string NewAddress = "new_address";
        public const string SelectPayment = "select_payment";
        public const string ConfirmOrder = "confirm_order";
        public const string EditCustomer = "edit_customer";
        public const string EditAddress = "edit_address";
        public const string EditPayment = "edit_payment";
    }

    /// <summary>Sipariş sonucu kartının durumu (order_result.status).</summary>
    public static class OrderResultStatuses
    {
        /// <summary>Sipariş e-ticaret sitesine iletildi.</summary>
        public const string Sent = "sent";
        /// <summary>Gönderimin sonucu kesin değil (bağlantı koptu vb.); mağaza kontrol eder, tekrar gönderilmez.</summary>
        public const string Pending = "pending";
        /// <summary>Sipariş oluşturulamadı; ziyaretçi tekrar deneyebilir.</summary>
        public const string Failed = "failed";
        /// <summary>Kartla ödeme tamamlanmadı; sipariş verilmedi, ziyaretçi tekrar deneyebilir.</summary>
        public const string PaymentFailed = "payment_failed";
    }
}
