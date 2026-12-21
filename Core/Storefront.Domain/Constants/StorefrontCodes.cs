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

    /// <summary>dbo.StorefrontTryOnImages.StatusCode: tahmini görselin durumu.</summary>
    public static class TryOnStatuses
    {
        /// <summary>Sırada ya da hazırlanıyor; günlük sınıra sayılır.</summary>
        public const byte Pending = 1;
        /// <summary>Hazırlandı ve sohbete yazıldı; günlük sınıra sayılır.</summary>
        public const byte Ready = 2;
        /// <summary>Oluşturulamadı; günlük sınıra sayılmaz, AI kredisi düşülmez.</summary>
        public const byte Failed = 3;
    }

    /// <summary>
    /// dbo.StorefrontWidgets.AssistantMode: sitenin ne yaptığı. Asistanın kendini tanıtması, konuştuğu konular ve ürün araçları buna
    /// göre değişir; yeni çalışma şekli burada, StorefrontModeProfile'da ve panelde (assistant-modes.ts) tanımlanır.
    /// </summary>
    public static class AssistantModes
    {
        /// <summary>Ürün satan site: ürün bulur, sipariş alır.</summary>
        public const string Sales = "sales";
        /// <summary>Hizmet satan site (danışmanlık, ajans, eğitim vb.): hizmeti anlatır, talep toplar.</summary>
        public const string Service = "service";
        /// <summary>Yazılım satan site: özelliği ve kullanımı anlatır, demo / teklif talebi toplar.</summary>
        public const string Software = "software";

        public static readonly string[] All = [Sales, Service, Software];
    }

    /// <summary>dbo.StorefrontLeads.StatusCode: sohbetten bırakılan talebin panelde izlenen durumu.</summary>
    public static class LeadStatuses
    {
        public const byte New = 1;
        /// <summary>Kişiyle görüşüldü, sonucu belli değil.</summary>
        public const byte Contacted = 2;
        public const byte Won = 3;
        /// <summary>Olumsuz sonuçlandı ya da vazgeçildi.</summary>
        public const byte Lost = 4;
    }

    /// <summary>"try_on_image" kartındaki durum (TryOnStatuses'un widget'taki adı).</summary>
    public static class TryOnCardStatuses
    {
        public const string Pending = "pending";
        public const string Ready = "ready";
        public const string Failed = "failed";
    }

    /// <summary>Tahmini görsel formundaki vücut tipi (isteğe bağlı). Görselin tarifine yalnız bu sabitler girer, ziyaretçinin yazdığı metin girmez.</summary>
    public static class BodyShapes
    {
        public const string Balanced = "balanced";
        public const string Pear = "pear";
        public const string Hourglass = "hourglass";
        public const string Apple = "apple";
        public const string Inverted = "inverted";
        public const string Rectangle = "rectangle";

        public static readonly string[] All = [Balanced, Pear, Hourglass, Apple, Inverted, Rectangle];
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
        /// <summary>Sohbette kart ödemesi alındığı dönemden kalan, ödemesi tamamlanmamış sipariş; yeni kayıt açılmaz. Panelde taslak sayılır.</summary>
        public const byte AwaitingPayment = 4;
    }

    /// <summary>dbo.StorefrontPayments.StatusCode (sohbette kart ödemesi alındığı dönemin kayıtları; yalnız okunur)</summary>
    public static class PaymentStatuses
    {
        public const byte Pending = 1;
        public const byte Paid = 2;
        /// <summary>Reddedildi ya da süresi doldu.</summary>
        public const byte Failed = 3;
    }

    /// <summary>dbo.StorefrontStockAlerts.StatusCode ve dbo.StorefrontPriceAlerts.StatusCode</summary>
    public static class ProductAlertStatuses
    {
        /// <summary>Ürünün yeniden satışa girmesi ya da fiyatının düşmesi bekleniyor.</summary>
        public const byte Waiting = 1;
        public const byte Sending = 2;
        public const byte Sent = 3;
        public const byte Failed = 4;
        /// <summary>Beklenen süresinde olmadı; haber verilmez.</summary>
        public const byte Expired = 5;
    }

    /// <summary>dbo.StorefrontTransferFollowUps.StatusCode</summary>
    public static class TransferFollowUpStatuses
    {
        public const byte Waiting = 1;
        public const byte Paid = 2;
        /// <summary>Sipariş iptal edildi ya da ödeme süresinde onaylanmadı; artık bakılmaz.</summary>
        public const byte Closed = 3;
    }

    /// <summary>dbo.StorefrontCartReminders.StatusCode</summary>
    public static class CartReminderStatuses
    {
        /// <summary>SMS'ten önce yazılır; API tam o sırada kapanırsa sepet ikinci kez hatırlatılmaz.</summary>
        public const byte Sending = 1;
        public const byte Sent = 2;
        public const byte Failed = 3;
        /// <summary>Gönderilmedi: sepetteki ürünler tükendi ya da müşteri sitede sipariş verdi.</summary>
        public const byte Skipped = 4;
    }

    /// <summary>dbo.StorefrontSmsMessages.SmsType: asistanın SMS gönderdiği durum.</summary>
    public static class SmsTypes
    {
        /// <summary>"Gelince haber ver": ürün yeniden stokta.</summary>
        public const string StockAlert = "stock_alert";
        /// <summary>"Fiyatı düşünce haber ver".</summary>
        public const string PriceAlert = "price_alert";
        /// <summary>Sipariş verirken ya da sipariş durumu sorarken telefonu doğrulayan kod.</summary>
        public const string VerificationCode = "verification_code";
        /// <summary>Havalesi gelmeyen siparişin hatırlatması.</summary>
        public const string TransferReminder = "transfer_reminder";
        /// <summary>Havaleyle verilen siparişin ödemesi alındı.</summary>
        public const string TransferPaid = "transfer_paid";
        /// <summary>Siparişe dönmeyen sepetin hatırlatması; yalnız kampanya SMS'ine izin verene gider.</summary>
        public const string CartReminder = "cart_reminder";
    }

    /// <summary>"Gelince haber ver" ve sipariş durumu SMS'lerinin gönderilebileceği terminaller (dbo.ExtensionDefinitions.Code).</summary>
    public static class SmsProviders
    {
        public const string NetGsm = "netgsm";
        public const string Telsam = "telsam";

        public static readonly string[] All = [NetGsm, Telsam];
    }

    /// <summary>dbo.StorefrontPaymentMethods.Code (seed'lenen kodlar)</summary>
    public static class PaymentMethods
    {
        public const string BankTransfer = "bank_transfer";
        public const string CashOnDeliveryCash = "cod_cash";
        public const string CashOnDeliveryCard = "cod_card";
        /// <summary>Kartla online ödeme; ürünler sitenin sepetine eklenir, ziyaretçi sitenin kendi ödeme sayfasında öder.</summary>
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
        /// <summary>Mağazanın logosu olan yuvarlak düğme, köşesinde "AI" etiketi; logo yoksa ya da açılamazsa yuvarlak simge.</summary>
        public const string Logo = "logo";

        public static readonly string[] All = [Round, Bar, Logo];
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
        /// <summary>Buzlu cam pencere, renkli başlık yok; açılışta mağazanın ürünleri fotoğraf kartı olarak durur.</summary>
        public const string Glass = "glass";

        public static readonly string[] All = [Classic, Boutique, Soft, Dark, Glass];

        /// <summary>Tema sohbetin açılışında mağazanın ürünlerini gösterir (config → FeaturedProducts).</summary>
        public static bool ShowsFeaturedProducts(string? themeCode) => themeCode == Glass;
    }

    /// <summary>Sohbetin altındaki "Powered by" bağlantısı (dbo.StorefrontWidgets.IsPoweredByEnabled / PoweredByUrl).</summary>
    public static class PoweredBy
    {
        /// <summary>Mağaza adres yazmadıysa bağlantının gittiği yer; yazısı adresin alan adıdır.</summary>
        public const string DefaultUrl = "https://bogazicisoft.com/";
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
        /// <summary>Ürün sayfasındaki "Bedenimi Bul".</summary>
        public const string ProductSize = "product_size";
        /// <summary>Ürün sayfasındaki "Gelince Haber Ver".</summary>
        public const string ProductAlert = "product_alert";
        /// <summary>Ürün sayfasındaki "Üzerimde Gör".</summary>
        public const string ProductTryOn = "product_try_on";
        /// <summary>Ürün sayfasındaki "Ne Zaman Gelir?".</summary>
        public const string ProductDelivery = "product_delivery";
        /// <summary>Ürün sayfasındaki "Kombinini Gör".</summary>
        public const string ProductCombine = "product_combine";
        /// <summary>Sohbetin altındaki "Powered by bogazicisoft.com" bağlantısı.</summary>
        public const string PoweredBy = "powered_by";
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
        /// <summary>Sohbetin ve "Mesajlar" ekranının altı; burada yalnız "Powered by" bağlantısı durur.</summary>
        public const string Footer = "footer";
        /// <summary>Sitenin ürün sayfası (araçların yan yana duran düğmeleri, <see cref="PageTools"/>).</summary>
        public const string ProductPage = "product_page";
        /// <summary>"Sepetinize eklendi" kartındaki birlikte alınan ürün.</summary>
        public const string CartAdded = "cart_added";
        /// <summary>Ürün sayfasında kendiliğinden açılan balon.</summary>
        public const string ProductTeaser = "product_teaser";
        /// <summary>Sitenin sepetinde kendiliğinden açılan balon.</summary>
        public const string CartTeaser = "cart_teaser";
        /// <summary>Sohbetin başlığındaki yönlendirme simgesi (örn. WhatsApp).</summary>
        public const string Header = "header";
    }

    /// <summary>Sitenin ürün sayfasındaki düğmelerin araçları (her biri ayrı düğme); her biri sohbette kendi formunu açar.</summary>
    public static class PageTools
    {
        /// <summary>"Bedenimi Bul".</summary>
        public const string Size = "size";
        /// <summary>"Gelince Haber Ver"; sayfadaki ürünün tükenen seçeneği varsa gösterilir (widget bakar).</summary>
        public const string StockAlert = "stock_alert";
        /// <summary>"Üzerimde Gör": tahmini görsel.</summary>
        public const string TryOn = "try_on";
        /// <summary>"Ne Zaman Gelir?": seçilen ile tahmini teslim tarihi.</summary>
        public const string Delivery = "delivery";
        /// <summary>"Kombinini Gör": mağazanın kombini, yoksa birlikte alınan ürünler.</summary>
        public const string Combine = "combine";
    }

    /// <summary>dbo.StorefrontWidgets.PageTeasersJson → page: balonun kendiliğinden açıldığı sayfa.</summary>
    public static class PageTeaserPages
    {
        public const string Product = "product";
        public const string Cart = "cart";
    }

    /// <summary>dbo.StorefrontWidgets.CouponDiscountType ve dbo.StorefrontCouponOffers.DiscountType: kuponun indirimi.</summary>
    public static class CouponDiscountTypes
    {
        public const string Percent = "percent";
        public const string Amount = "amount";

        public static readonly string[] All = [Percent, Amount];
    }

    /// <summary>dbo.StorefrontCouponOffers.ReasonCode: kupon neden verildi.</summary>
    public static class CouponReasons
    {
        /// <summary>Sohbetteki sepet ayardaki tutara ulaştı.</summary>
        public const string Cart = "cart";
        /// <summary>Ziyaretçi ürünlere baktığı hâlde karar veremedi.</summary>
        public const string Undecided = "undecided";
    }

    /// <summary>Müşteri / adres kaynağı (dbo.StorefrontCustomerSources.SourceProvider).</summary>
    public static class SourceProviders
    {
        public const string Ticimax = "ticimax";
        public const string Ikas = "ikas";
        public const string Shopify = "shopify";
        /// <summary>
        /// Firmanın kendi yazdırdığı (ya da listede olmayan bir altyapıdaki) sitesi. Bağlantı bilgisi yoktur: asistan ürün ve sipariş
        /// okumaz, Bilgi Bankası'ndan cevaplar. Şirketin eklenti satırı, ayar bu siteyle kaydedilince açılır.
        /// </summary>
        public const string OwnSite = "customsite";

        /// <summary>Ürünleri okunabilen siteler; asistan yalnız bunlarda ürün gösterir.</summary>
        public static readonly string[] WithCatalog = [Ticimax, Ikas, Shopify];

        /// <summary>Sohbetin bağlanabileceği siteler. Sipariş alınıp alınmadığı ayrıdır: sipariş uyarlayıcısı olan platformda alınır.</summary>
        public static readonly string[] Supported = [.. WithCatalog, OwnSite];

        /// <summary>Ürün sayfasına "Bedenimi Bul" düğmesi konabilen siteler (widget.js → PRODUCT_PAGES).</summary>
        public static readonly string[] WithSizeFinder = [Ticimax];

        /// <summary>Sitenin panelde görünen adı.</summary>
        public static string NameOf(string code) => code switch
        {
            Ticimax => "Ticimax",
            Ikas => "ikas",
            Shopify => "Shopify",
            OwnSite => "Kendi Sitem",
            _ => code,
        };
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
        /// <summary>Kartla ödeme: ürünleri sitenin sepetine ekleyip sitenin ödeme sayfasını açan kart.</summary>
        public const string SiteCheckout = "site_checkout";
        /// <summary>Sohbette kart ödemesi alındığı dönemin kartı; yalnız eski mesajlarda bulunur, yenisi yazılmaz.</summary>
        public const string CardPayment = "card_payment";
        /// <summary>Bir sayfaya yönlendiren düğme (sipariş takip, iade koşulları vb.).</summary>
        public const string Link = "link";
        /// <summary>"Gelince haber ver": stokta olmayan seçenek için SMS isteği; kaydedilince aynı kart onay olarak gelir.</summary>
        public const string StockAlert = "stock_alert";
        /// <summary>"Fiyatı düşünce haber ver": ürünün güncel fiyatı ve SMS isteği; kaydedilince aynı kart onay olarak gelir.</summary>
        public const string PriceAlert = "price_alert";
        /// <summary>Sipariş durumu için telefon (ve gerekiyorsa sipariş numarası) isteyen kart; düğmesi doğrulama kodu gönderir.</summary>
        public const string OrderLookup = "order_lookup";
        /// <summary>Sipariş durumu için gönderilen SMS kodunun girildiği kart.</summary>
        public const string OrderCode = "order_code";
        /// <summary>Doğrulanan telefona ait siparişlerin durumu ve kargo bilgisi.</summary>
        public const string OrderStatus = "order_status";
        /// <summary>İade / değişim formu: ürün, adet, neden ve istenen işlem.</summary>
        public const string ReturnForm = "return_form";
        /// <summary>Açılan iade / değişim talebi ve paketin kargoya nasıl verileceği.</summary>
        public const string ReturnResult = "return_result";
        /// <summary>Beden önerisi için boy, kilo ve isteğe bağlı ölçüleri soran form.</summary>
        public const string SizeForm = "size_form";
        /// <summary>Önerilen beden: gerekçe, güven düzeyi ve o bedenin "Sepete ekle" seçenekleri.</summary>
        public const string SizeResult = "size_result";
        /// <summary>Tahmini görsel ("üzerimde nasıl durur") için boy, kilo, beden ve vücut tipini soran form.</summary>
        public const string TryOnForm = "try_on_form";
        /// <summary>Tahmini görsel: hazırlanıyor, hazır (görselle) ya da oluşturulamadı.</summary>
        public const string TryOnImage = "try_on_image";
        /// <summary>"Ne Zaman Gelir?": ürünün gönderileceği ili soran form.</summary>
        public const string DeliveryForm = "delivery_form";
        /// <summary>Seçilen ile tahmini teslim tarihi ve ürünün "Sepete ekle" seçenekleri.</summary>
        public const string DeliveryEstimate = "delivery_estimate";
        /// <summary>"Kombinini Gör": ürünün kombini ya da birlikte alınan ürünler.</summary>
        public const string Combination = "combination";
        /// <summary>"Yetkiliye bildireyim mi?": onay düğmesi; bildirilince aynı kart onay olarak gelir.</summary>
        public const string OperatorRequest = "operator_request";
        /// <summary>Talep formu (teklif, demo, görüşme): ad soyad, telefon ve isteğe bağlı bilgiler; gönderilince aynı kart onay olarak gelir.</summary>
        public const string LeadForm = "lead_form";
        /// <summary>Kurala bağlı indirim kuponu: kod ve indirimi.</summary>
        public const string Coupon = "coupon";
        /// <summary>Ziyaretçi mesajında: yazarken detayına baktığı ürün.</summary>
        public const string ViewedProduct = "viewed_product";
        public const string Page = "page";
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
        /// <summary>Sepet kartındaki "Hatırlatma SMS'i istemiyorum": numaranın izni geri alınır. Sipariş gerektirmez.</summary>
        public const string StopCartReminders = "stop_cart_reminders";

        /// <summary>"Gelince haber ver" (productId, variantId; oturumda telefon yoksa phone).</summary>
        public const string CreateStockAlert = "create_stock_alert";

        /// <summary>"Fiyatı düşünce haber ver" (productId; oturumda telefon yoksa phone).</summary>
        public const string CreatePriceAlert = "create_price_alert";

        // Sipariş durumu (telefon doğrulanır). Sepet gerektirmez.
        /// <summary>Doğrulama kodu istendi (phone: oturumdakinden farklıysa; orderNumber).</summary>
        public const string RequestOrderCode = "request_order_code";
        public const string ResendOrderCode = "resend_order_code";
        /// <summary>Kod girildi (code, orderNumber).</summary>
        public const string VerifyOrderCode = "verify_order_code";
        /// <summary>
        /// SMS kodu yerine sipariş numarası + siparişteki telefon (orderNumber, phone); doğrulama yöntemi telefona açıksa
        /// (StorefrontWidget.OrderStatusVerifyMethod). Uyuşursa yalnız o sipariş gösterilir.
        /// </summary>
        public const string VerifyOrderPhone = "verify_order_phone";
        /// <summary>Sipariş durumu kartındaki "Siparişi iptal et" onaylandı (orderNumber).</summary>
        public const string CancelOrder = "cancel_order";
        /// <summary>Sipariş durumu kartındaki "İade / değişim talebi" (orderNumber): form gelir.</summary>
        public const string StartReturn = "start_return";
        /// <summary>İade / değişim formu gönderildi (orderNumber, return).</summary>
        public const string CreateReturn = "create_return";

        /// <summary>"Yetkiliye bildireyim mi?" kartındaki "Evet, bildir". Sipariş gerektirmez.</summary>
        public const string RequestOperator = "request_operator";

        /// <summary>Talep formu gönderildi (phone: oturumdakinden farklıysa; lead). Sipariş gerektirmez.</summary>
        public const string CreateLead = "create_lead";

        /// <summary>Beden formu gönderildi (productId, size). Sipariş gerektirmez.</summary>
        public const string RecommendSize = "recommend_size";

        /// <summary>Tahmini görsel formu gönderildi (productId, tryOn). Görsel arka planda hazırlanır. Sipariş gerektirmez.</summary>
        public const string CreateTryOn = "create_try_on";

        /// <summary>"Ne Zaman Gelir?" formu gönderildi (productId, city); il verilmezse form gelir. Sipariş gerektirmez.</summary>
        public const string EstimateDelivery = "estimate_delivery";

        /// <summary>"Kombinini Gör" (productId). Sipariş gerektirmez; sepete ekleme sipariş alınan sitede çalışır.</summary>
        public const string ShowCombination = "show_combination";

        // Sipariş tamamlama adımları
        public const string StartCheckout = "start_checkout";
        public const string SaveCustomer = "save_customer";
        /// <summary>Sitedeki kayıtlı iletişim bilgileriyle devam edilecek; bilgi istekte gelmez.</summary>
        public const string UseSavedCustomer = "use_saved_customer";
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

    /// <summary>Sohbette sipariş durumu aramasının sonucu.</summary>
    public static class OrderLookupStatuses
    {
        public const string Found = "found";
        /// <summary>Doğrulanan telefona ait (bu numaralı) sipariş yok; siparişin başkasına ait olduğu söylenmez.</summary>
        public const string NotFound = "not_found";
        /// <summary>Telefon bu oturumda doğrulanmadı; kart gösterilir.</summary>
        public const string NeedsVerification = "needs_verification";
        /// <summary>Platformda telefonla arama yok; sipariş numarası gerekir.</summary>
        public const string NeedsOrderNumber = "needs_order_number";
        /// <summary>Mağazanın sitesi cevap vermedi.</summary>
        public const string Unavailable = "unavailable";
        /// <summary>İade isteyen ziyaretçinin tek siparişi bulundu; siparişin durumu yerine iade formu gösterildi.</summary>
        public const string ReturnForm = "return_form";
        /// <summary>
        /// Sipariş bu sohbette 3 kez bulunamadı; artık aranmaz. Kart Sipariş Takip sayfasının bağlantısı, sayfa yoksa yetkiliye
        /// bildirme kartıdır.
        /// </summary>
        public const string AttemptsExceeded = "attempts_exceeded";
    }

    /// <summary>Sipariş durumu kartında siparişin aşaması (order_status.orders.state); görünümü belirler.</summary>
    public static class OrderStates
    {
        public const string Received = "received";
        public const string InProgress = "in_progress";
        public const string Delivered = "delivered";
        public const string Cancelled = "cancelled";
        /// <summary>İptal talebi mağazada; sipariş henüz iptal edilmedi.</summary>
        public const string CancelRequested = "cancel_requested";
        public const string Refunded = "refunded";
    }

    /// <summary>Ziyaretçi siparişini iptal edince ne olacağı (StorefrontWidgets.OrderCancelMode).</summary>
    public static class OrderCancelModes
    {
        /// <summary>Sipariş sitede hemen iptal edilir.</summary>
        public const string Cancel = "cancel";
        /// <summary>Sipariş iptal edilmez; mağazaya iptal talebi gider (sitede o durum varsa sipariş "iptal talebi" olur).</summary>
        public const string Request = "request";

        public static readonly string[] All = [Cancel, Request];
    }

    /// <summary>Sohbetten iade talebi ayarının açılamama nedeni (StorefrontSourceOptionResponse.OrderReturnBlock).</summary>
    public static class OrderReturnBlocks
    {
        /// <summary>Şirketin Sipariş Takip &amp; İade lisansı yok.</summary>
        public const string App = "app";
        /// <summary>Site Sipariş Takip &amp; İade'de kapalı.</summary>
        public const string Site = "site";
        /// <summary>Sipariş Takip &amp; İade bu altyapıda çalışmıyor (Shopify).</summary>
        public const string Platform = "platform";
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
        /// <summary>Kartla ödeme tamamlanmadı; yalnız eski mesajlarda bulunur (bkz. CardTypes.CardPayment).</summary>
        public const string PaymentFailed = "payment_failed";
    }
}
