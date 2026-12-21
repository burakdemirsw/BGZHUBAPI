using Microsoft.Extensions.DependencyInjection;
using OrderTracking.Application.Repositories;
using OrderTracking.Application.Services;
using OrderTracking.Persistance.Concretes.Repositories;
using OrderTracking.Persistance.Concretes.Services;
using OrderTracking.Persistance.Concretes.Services.OrderShipment;
using OrderTracking.Persistance.Concretes.Services.Providers;
using OrderTracking.Persistance.Concretes.Services.Queries;
using OrderTracking.Persistance.Concretes.Services.Return;

namespace OrderTracking.Persistance;

/// <summary>
/// Sipariş Takip &amp; İade uygulamasının DI kayıt merkezi: müşteriye açık sipariş takip ekranı, sipariş bağlantıları,
/// kullanım verileri, e-ticaret sitesi sağlayıcıları, iade talepleri ve ayarlar. Bağlantı ve kullanım tabloları
/// AIMessageDbContext'te, iade ve ayar tabloları WmsHubDbContext'tedir; <c>AddPersistanceServices</c>, <c>AddWmsServices</c> ve
/// <c>AddExtensionServices</c> çağrılarından sonra çağrılır.
/// </summary>
public static class OrderTrackingServiceRegistration
{
    public static void AddOrderTrackingServices(this IServiceCollection services)
    {
        // Müşteriye açık sipariş takip ekranı. Sipariş extension'ın sağlayıcısından okunur; yeni sağlayıcı
        // için IOrderTrackingOrderProvider eklenir ve kodu OrderTrackingProviderCodes.Supported'a yazılır.
        services.AddScoped<IOrderTrackingOrderProvider, TicimaxOrderTrackingProvider>();
        services.AddScoped<IOrderTrackingOrderProvider, IkasOrderTrackingProvider>();
        services.AddScoped<IOrderTrackingOrderProvider, ShopifyOrderTrackingProvider>();
        services.AddScoped<IOrderTrackingOrderReader, OrderTrackingOrderReader>();
        services.AddScoped<IOrderTrackingService, OrderTrackingService>();
        // Doğrulanan siparişin erişim anahtarı (sunucu belleğinde); siparişle çalışan müşteri uçları ister.
        services.AddSingleton<IOrderTrackingAccessService, OrderTrackingAccessService>();
        // İade talebinin sitedeki sipariş durumuna yazılması; durumu değiştirilebilen her site için bir sağlayıcı (Shopify'da
        // sipariş etiketi). ikas'ın API'si siparişin durumunu değiştirmediği için ikas'ta yoktur.
        services.AddScoped<IOrderReturnStatusProvider, TicimaxOrderReturnStatusProvider>();
        services.AddScoped<IOrderReturnStatusProvider, ShopifyOrderReturnStatusProvider>();
        // İade yerine değişim siparişi ve hediye çeki; arayüzü uygulamayan sitede mağaza kaydı kendi panelinden açar. Değişim
        // siparişini yalnız Ticimax'ta biz açarız; ikas ve Shopify'da müşteri seçeneği seçer, siparişi mağaza açar.
        services.AddScoped<IOrderExchangeProvider, TicimaxOrderExchangeProvider>();
        services.AddScoped<IOrderExchangeProvider, IkasOrderExchangeProvider>();
        services.AddScoped<IOrderExchangeProvider, ShopifyOrderExchangeProvider>();
        services.AddScoped<IOrderGiftVoucherProvider, TicimaxOrderGiftVoucherProvider>();
        services.AddScoped<IOrderGiftVoucherProvider, IkasOrderGiftVoucherProvider>();
        services.AddScoped<IOrderGiftVoucherProvider, ShopifyOrderGiftVoucherProvider>();
        services.AddScoped<IOrderReturnStatusService, OrderReturnStatusService>();
        // Müşterinin sipariş sayfasında önerilen ürünler; arayüzü uygulamayan sitede ürün önerilmez.
        services.AddScoped<IOrderRecommendationProvider, TicimaxOrderRecommendationProvider>();
        services.AddScoped<IOrderRecommendationProvider, IkasOrderRecommendationProvider>();
        services.AddScoped<IOrderRecommendationProvider, ShopifyOrderRecommendationProvider>();
        services.AddScoped<IOrderRecommendationService, OrderRecommendationService>();
        // Siparişi kargoya bildirmek için sağlayıcıdan okunan durum / kapıda ödeme / alıcı bilgisi.
        services.AddScoped<IOrderShipmentSourceService, OrderShipmentSourceService>();

        // Müşteriye gönderilen sipariş bağlantıları (SMS doğrulamasız detay + iade talebi).
        services.AddScoped<IOrderTrackingLinkRepository, OrderTrackingLinkRepository>();
        services.AddScoped<IOrderTrackingLinkService, OrderTrackingLinkService>();

        // Sipariş takip sayfasının kullanım verileri.
        services.AddScoped<IOrderTrackingUsageEventRepository, OrderTrackingUsageEventRepository>();
        services.AddScoped<IOrderTrackingUsageService, OrderTrackingUsageService>();

        // İade talepleri, iade kuralları, takip ekranı ayarları ve sipariş gönderisi. Tablolar WMS'tedir (WmsHubDbContext,
        // tablo başına üretilmiş repository'ler); bu yüzden AddWmsServices'ten sonra çağrılır.
        services.AddScoped<IWmsReturnCatalogService, WmsReturnCatalogService>();
        services.AddScoped<IWmsOrderTrackingSettingResolver, WmsOrderTrackingSettingResolver>();
        services.AddScoped<IWmsOrderTrackingPanelSettingService, WmsOrderTrackingPanelSettingService>();
        // Müşterinin sipariş sayfasındaki kampanya şeridi ve önerilen ürünler (varsayılan kapalı).
        services.AddScoped<IWmsOrderTrackingPromotionService, WmsOrderTrackingPromotionService>();
        // İade talebi açılamayan ürünler (Ayarlar → İade Talebi); sipariş takibin iade uygunluğu da okur.
        services.AddScoped<IWmsReturnClaimExcludedProductService, WmsReturnClaimExcludedProductService>();
        // İade talebinde sitedeki siparişin geçeceği durum (şirket + site): ayar ekranı ve sipariş takibin okuduğu kural.
        services.AddScoped<IWmsReturnClaimOrderStatusSettingService, WmsReturnClaimOrderStatusSettingService>();
        services.AddScoped<IOrderReturnStatusRuleReader, WmsOrderReturnStatusRuleReader>();
        // Uygulamada kullanılan e-ticaret siteleri; sipariş bağlantısı servisi de kullanır.
        services.AddScoped<IOrderTrackingSiteSelectionService, WmsOrderTrackingSiteSelectionService>();
        services.AddScoped<IWmsReturnClaimService, WmsReturnClaimService>();
        services.AddScoped<IWmsReturnClaimReportService, WmsReturnClaimReportService>();
        services.AddScoped<global::Application.Services.ICompanyReportSource, WmsReturnClaimCompanyReportSource>();
        services.AddScoped<IWmsReturnClaimListService, WmsReturnClaimListService>();
        // İade kuralları (şirket bazında, varsayılan kapalı): değişim, fotoğraf, hediye çeki, otomatik onay.
        services.AddScoped<IWmsReturnClaimPolicyService, WmsReturnClaimPolicyService>();
        services.AddScoped<IWmsReturnClaimPhotoService, WmsReturnClaimPhotoService>();
        services.AddScoped<IWmsReturnClaimExchangeService, WmsReturnClaimExchangeService>();
        services.AddScoped<IWmsReturnClaimGiftVoucherService, WmsReturnClaimGiftVoucherService>();
        services.AddScoped<IWmsReturnClaimResolutionService, WmsReturnClaimResolutionService>();
        // Talep açma akışının başka uygulamalara (Web Sitesi AI Asistanı) açılan yüzü.
        services.AddScoped<IOrderReturnRequestService, WmsOrderReturnRequestService>();
        // Telefon bildirimleri (Sipariş Takip & İade): tipler API açılırken yazılır, yeni talep bildirimi.
        services.AddSingleton<global::Application.Services.IPushNotificationTypeProvider, OrderTrackingPushNotificationTypeProvider>();
        services.AddScoped<IWmsReturnClaimPushNotifier, WmsReturnClaimPushNotifier>();
        // Sipariş satırlarının talep edilmiş adedi: sipariş takip servisi kullanır.
        services.AddScoped<IOrderReturnClaimQuantityService, WmsOrderReturnClaimQuantityService>();
        // İade paketinin kargo gönderisi: firma ICargoSenderService (Extension) ile seçilir.
        services.AddScoped<IWmsReturnClaimCargoService, WmsReturnClaimCargoService>();
        // Siparişin iade talebinden bağımsız kargo gönderisi (dbo.WmsOrderShipments).
        services.AddScoped<IWmsOrderShipmentService, WmsOrderShipmentService>();
    }
}
