using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Application.Helpers.SizeAdvice;
using Application.Services.BackgroundJobs;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Application.Services.Webhook;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Repositories;
using Storefront.Persistance.Concretes.Services;
using Storefront.Persistance.Concretes.Services.Attribution;
using Storefront.Persistance.Concretes.Services.Catalog;
using Storefront.Persistance.Concretes.Services.Catalog.Webhook;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Combination;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Conversation;
using Storefront.Persistance.Concretes.Services.Customer;
using Storefront.Persistance.Concretes.Services.Delivery;
using Storefront.Persistance.Concretes.Services.ImageSearch;
using Storefront.Persistance.Concretes.Services.Geography;
using Storefront.Persistance.Concretes.Services.Coupon;
using Storefront.Persistance.Concretes.Services.Lead;
using Storefront.Persistance.Concretes.Services.OperatorRequest;
using Storefront.Persistance.Concretes.Services.Order;
using Storefront.Persistance.Concretes.Services.OrderStatus;
using Storefront.Persistance.Concretes.Services.Push;
using Storefront.Persistance.Concretes.Services.SiteKnowledge;
using Storefront.Persistance.Concretes.Services.PageTool;
using Storefront.Persistance.Concretes.Services.SizeAdvice;
using Storefront.Persistance.Concretes.Services.Sms;
using Storefront.Persistance.Concretes.Services.StockAlert;
using Storefront.Persistance.Concretes.Services.PriceAlert;
using Storefront.Persistance.Concretes.Services.ProductAlert;
using Storefront.Persistance.Concretes.Services.TransferFollowUp;
using Storefront.Persistance.Concretes.Services.CartReminder;
using Storefront.Persistance.Concretes.Services.ProductPair;
using Storefront.Persistance.Concretes.Services.Report;
using Storefront.Persistance.Concretes.Services.Theme;
using Storefront.Persistance.Concretes.Services.TryOn;
using Storefront.Persistance.Context;

namespace Storefront.Persistance;

/// <summary>
/// Site chatbotu (Storefront) uygulamasının DI kayıt merkezi. Ana sistemin ServiceRegistration'ına dokunulmaz;
/// Program.cs bu metodu ayrıca çağırır.
/// </summary>
public static class StorefrontServiceRegistration
{
    public static void AddStorefrontServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

        // Ana sistemle aynı veritabanı, ayrı bağlam (WmsDbContext ile aynı yaklaşım).
        services.AddDbContextPool<StorefrontDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure(3)));

        services.AddScoped(typeof(IStorefrontRepository<>), typeof(StorefrontRepository<>));
        services.AddScoped<IStorefrontReferenceRepository, StorefrontReferenceRepository>();
        services.AddScoped<IStorefrontGeographyRepository, StorefrontGeographyRepository>();

        // Panelin kendi adresleri (Cors:AllowedOrigins) önizleme için her widget'ta izinlidir.
        var panelOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.Configure<StorefrontChatOptions>(configuration.GetSection(StorefrontChatOptions.SectionName));
        services.Configure<SizeAdviceOptions>(configuration.GetSection(SizeAdviceOptions.SectionName));
        services.PostConfigure<StorefrontChatOptions>(o => o.PanelOrigins = panelOrigins);

        services.AddScoped<IStorefrontCatalogRepository, StorefrontCatalogRepository>();
        services.Configure<StorefrontCatalogSyncOptions>(configuration.GetSection(StorefrontCatalogSyncOptions.SectionName));

        services.AddScoped<IStorefrontWidgetService, StorefrontWidgetService>();
        // Sohbet penceresinin temaları (Tasarım Ayarları); widget config'le okur, liste bellekte tutulur.
        services.AddScoped<IStorefrontWidgetThemeService, StorefrontWidgetThemeService>();
        services.AddScoped<IStorefrontShortcutService, StorefrontShortcutService>();
        services.AddScoped<IStorefrontClickService, StorefrontClickService>();
        services.AddScoped<IStorefrontPaymentSettingsService, StorefrontPaymentSettingsService>();
        services.AddScoped<IStorefrontChatService, StorefrontChatService>();
        services.AddScoped<StorefrontAssistantMessageWriter>();
        // Panel: sohbetleri listeleme / cevaplama. Canlı bildirim (IStorefrontChatNotifier) SignalR'a bağlı olduğu için
        // Api katmanında (Program.cs) kaydedilir.
        services.AddScoped<IStorefrontConversationService, StorefrontConversationService>();
        services.AddScoped<IStorefrontConversationBulkService, StorefrontConversationBulkService>();
        services.AddScoped<IStorefrontMessageService, StorefrontMessageService>();
        // Sesli mesaj: saklanır ve yazıya dökülür (ISpeechToTextService, AI katmanı).
        services.AddScoped<IStorefrontVoiceService, StorefrontVoiceService>();
        // Bağlantı önizleme: adres mesajdan geldiği için yalnız internetteki adreslere bağlanan istemci kullanılır.
        services.AddScoped<IStorefrontLinkPreviewService, StorefrontLinkPreviewService>();
        services.AddHttpClient(StorefrontLinkPreviewService.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; LinkPreview/1.0)");
            client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml");
        }).ConfigurePrimaryHttpMessageHandler(StorefrontPublicHttpHandler.Create);
        services.AddScoped<IStorefrontChatAttachmentService, StorefrontChatAttachmentService>();
        services.AddScoped<IStorefrontChatLabelService, StorefrontChatLabelService>();
        services.AddScoped<IStorefrontBlockedPhoneService, StorefrontBlockedPhoneService>();
        services.AddScoped<IStorefrontFileGuardService, StorefrontFileGuardService>();
        // "Temsilci yazıyor" bilgisi bellekte tutulur; panel ve widget uçları aynı örneği kullanır.
        services.AddSingleton<IStorefrontTypingTracker, StorefrontTypingTracker>();
        services.AddScoped<IStorefrontKnowledgeSuggestionService, StorefrontKnowledgeSuggestionService>();
        // Panel: Bilgi Bankası'nı mağazanın sitesinden doldurma. Adresi kullanıcı yazdığı için yalnız internetteki adreslere
        // bağlanan istemci kullanılır.
        services.AddScoped<IStorefrontSiteKnowledgeService, StorefrontSiteKnowledgeService>();
        services.AddScoped<IStorefrontSiteReader, StorefrontSiteReader>();
        services.AddHttpClient(StorefrontSiteReader.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; SiteKnowledge/1.0)");
            client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("tr-TR,tr;q=0.9");
        }).ConfigurePrimaryHttpMessageHandler(StorefrontPublicHttpHandler.Create);
        // Panel: sohbetin yanında AI'ya soru sorma; AI Sohbet müşteriyi buradan tanır.
        services.AddScoped<global::Ai.Application.Services.IAiChatSourceProvider, StorefrontAiChatSourceProvider>();
        // Panel: sohbetten kaydolan müşteriler ve ürün dizini (salt okunur listeler).
        services.AddScoped<IStorefrontCustomerPanelService, StorefrontCustomerPanelService>();
        services.AddScoped<IStorefrontProductPanelService, StorefrontProductPanelService>();
        // Panel: sohbetten verilen siparişler ve siparişe dönüşmemiş sepetler (salt okunur listeler).
        services.AddScoped<StorefrontOrderPanelReader>();
        services.AddScoped<StorefrontSiteCardOrderReader>();
        services.AddScoped<IStorefrontOrderPanelService, StorefrontOrderPanelService>();
        services.AddScoped<IStorefrontDraftOrderPanelService, StorefrontDraftOrderPanelService>();
        // Panel: sitenin kendi sepetleri (siteden anlık okunur; sipariş uyarlayıcısı IStorefrontSiteCartGateway'i uyguluyorsa).
        services.AddScoped<IStorefrontSiteCartPanelService, StorefrontSiteCartPanelService>();
        // Panel: sohbette bırakılan stok / fiyat haberi istekleri (Haber Bekleyenler: salt okunur liste ve rapor).
        services.AddScoped<StorefrontSessionNameReader>();
        services.AddScoped<StorefrontProductAlertCatalogReader>();
        services.AddScoped<IStorefrontProductAlertPanelService, StorefrontProductAlertPanelService>();
        services.AddScoped<IStorefrontProductAlertReportService, StorefrontProductAlertReportService>();
        // SMS: asistanın bütün SMS'leri tek yerden gider ve kaydedilir; panelde SMS Raporu bu kayıtları okur.
        services.AddScoped<StorefrontSmsSender>();
        services.AddScoped<IStorefrontSmsReportService, StorefrontSmsReportService>();
        // Panel: Raporlar ekranı (sohbet mesajlarından özet + şirketin kazanç varsayımları).
        services.AddScoped<StorefrontReportSalesReader>();
        services.AddScoped<IStorefrontReportService, StorefrontReportService>();
        services.AddScoped<global::Application.Services.ICompanyReportSource, StorefrontCompanyReportSource>();
        // Sohbetten gelen satış: widget ve sitenin (Ticimax, ikas) sipariş bildirimi siparişi sıraya yazar, zamanlanmış iş siteden
        // okuyup telefonu, üyesi ve ürünleriyle sohbete bağlar.
        services.AddScoped<IStorefrontAttributionService, StorefrontAttributionService>();
        services.AddScoped<StorefrontOrderCheckQueue>();
        services.AddScoped<StorefrontOrderTouchFinder>();
        services.AddScoped<IStorefrontOrderMatchService, StorefrontOrderMatchService>();
        services.AddScoped<IScheduledJob, StorefrontOrderMatchJob>();
        services.AddScoped<IExtensionWebhookHandler, TicimaxStorefrontAttributionWebhookHandler>();
        services.AddScoped<IExtensionWebhookHandler, IkasStorefrontAttributionWebhookHandler>();

        // Ürün okuma: platform başına bir uyarlayıcı; eklentinin koduyla seçilir.
        services.AddScoped<IStorefrontCatalogProvider, TicimaxStorefrontCatalogProvider>();
        services.AddScoped<IStorefrontCatalogProvider, IkasStorefrontCatalogProvider>();
        // Shopify: tarama sayfaları sırayla okur; Shopify'ın imleçleri uyarlayıcının kapsamında tutulur (scoped kalmalı).
        services.AddScoped<IStorefrontCatalogProvider, ShopifyStorefrontCatalogProvider>();
        services.AddScoped<IStorefrontCatalogService, StorefrontCatalogService>();
        // Ürün bildirimi (webhook): istek ürünü sıraya yazar, tüketici siteden okuyup dizini günceller. Gönderebilen
        // platformun uyarlayıcısı ve eklenti katmanının çağırdığı işleyeni ayrıca kaydedilir.
        services.AddScoped<IStorefrontProductLookupProvider, TicimaxStorefrontCatalogProvider>();
        // ikas'ın ürün / stok bildirimi de dizini günceller; adresleri ikas'a tarama başlarken API'den kaydedilir.
        services.AddScoped<IStorefrontProductLookupProvider, IkasStorefrontCatalogProvider>();
        // Shopify ürün bildirimi göndermez; barkod / SKU ile arama Soru & Cevap'ın Ürün Bilgisi ayarı içindir.
        services.AddScoped<IStorefrontProductLookupProvider, ShopifyStorefrontCatalogProvider>();
        // Soru & Cevap: pazaryeri sorusunun ürünü şirketin sitesinden (Ürün Bilgisi ayarı).
        services.AddScoped<IMarketplaceQuestionSiteProductReader, MarketplaceQuestionSiteProductReader>();
        services.AddScoped<IExtensionWebhookHandler, TicimaxStorefrontProductWebhookHandler>();
        services.AddScoped<IExtensionWebhookHandler, IkasStorefrontProductWebhookHandler>();
        services.AddScoped<StorefrontWebhookSubscription>();
        services.AddScoped<IStorefrontCatalogUpdateService, StorefrontCatalogUpdateService>();
        services.AddSingleton<StorefrontProductNoticeQueue>();
        services.AddSingleton<IStorefrontProductNoticeQueue>(provider => provider.GetRequiredService<StorefrontProductNoticeQueue>());
        services.AddHostedService<StorefrontProductNoticeWorker>();
        services.AddScoped<IStorefrontProductService, StorefrontProductService>();
        services.AddSingleton<StorefrontLiveProductReader>();
        services.AddScoped<IStorefrontSimilarProductService, StorefrontSimilarProductService>();
        services.AddScoped<IStorefrontCartService, StorefrontCartService>();
        services.AddScoped<IStorefrontAssistantService, StorefrontAssistantService>();
        // Ürün araçları (arama, ayrıntı, benzer, kombin, beden, fotoğraf) iki asistanda ortaktır: site ve sosyal medya.
        services.AddScoped<StorefrontProductToolkit>();
        services.AddScoped<IStorefrontSizeAdviceService, StorefrontSizeAdviceService>();
        // Ürün sayfasındaki düğmelerin araçları (Bedenimi Bul, Gelince Haber Ver, Ne Zaman Gelir?, Kombinini Gör, Üzerimde Gör).
        services.AddScoped<IStorefrontPageToolService, StorefrontPageToolService>();
        services.AddScoped<IStorefrontDeliveryEstimateService, StorefrontDeliveryEstimateService>();
        services.AddScoped<IStorefrontCombinationViewService, StorefrontCombinationViewService>();
        // Tahmini görsel: düğme işi sıraya yazar, işçi görseli üretip sohbete yazar (ziyaretçi beklemez). Ürün görseli sitenin
        // adresinden indirildiği için yalnız internetteki adreslere bağlanan istemci kullanılır.
        services.AddScoped<IStorefrontTryOnService, StorefrontTryOnService>();
        // Görselin üretimi Sosyal Medya AI Asistanı ile ortaktır.
        services.AddScoped<StorefrontTryOnGenerator>();
        services.AddSingleton<StorefrontTryOnQueue>();
        services.AddSingleton<IStorefrontTryOnQueue>(provider => provider.GetRequiredService<StorefrontTryOnQueue>());
        services.AddHostedService<StorefrontTryOnWorker>();
        services.AddHttpClient(StorefrontTryOnService.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; StorefrontAssistant/1.0)");
        }).ConfigurePrimaryHttpMessageHandler(StorefrontPublicHttpHandler.Create);
        // Bilgi Bankası ekranındaki doluluk göstergesi
        services.AddSingleton<global::Ai.Application.Services.IKnowledgeBaseCapacityCalculator, StorefrontKnowledgeCapacityCalculator>();

        // Sipariş tamamlama: platform başına bir sipariş uyarlayıcısı (üye, adres, sipariş yazar). Uyarlayıcısı olmayan
        // platformda ve "Sohbetten sipariş al" kapalıyken asistan ürün danışmanıdır: sepet ve sipariş sunulmaz.
        services.AddScoped<IStorefrontOrderGateway, TicimaxStorefrontOrderGateway>();
        services.AddScoped<IStorefrontOrderGateway, IkasStorefrontOrderGateway>();
        // Shopify: havale ve kapıda ödemede sipariş Shopify'a yazılır, kartla ödemede sepet sitenin ödeme sayfasına taşınır.
        services.AddScoped<IStorefrontOrderGateway, ShopifyStorefrontOrderGateway>();
        services.AddScoped<StorefrontGatewayRequestLog>();
        services.AddScoped<StorefrontSourceFeatures>();
        // Hazır altyapı kullanmayan site ("Kendi Sitem") ve asistanın sitede ürün gösterip gösteremediği.
        services.AddScoped<StorefrontOwnSite>();
        services.AddScoped<StorefrontProductScope>();
        // Cam temasında sohbetin açılışındaki ürün kartları.
        services.AddScoped<StorefrontFeaturedProducts>();
        services.AddScoped<StorefrontOrderGatewayResolver>();
        services.AddScoped<IStorefrontGeographyService, StorefrontGeographyService>();
        services.AddScoped<IStorefrontCustomerService, StorefrontCustomerService>();
        services.AddScoped<IStorefrontMemberService, StorefrontMemberService>();
        services.AddSingleton<StorefrontMemberCache>();
        // Sitedeki üyeyi tanıma: telefonu kaydeden istek aramayı sıraya yazar, tüketici sitede arar (ziyaretçi beklemez).
        services.AddSingleton<StorefrontMemberLookupQueue>();
        services.AddSingleton<IStorefrontMemberLookupQueue>(provider => provider.GetRequiredService<StorefrontMemberLookupQueue>());
        services.AddHostedService<StorefrontMemberLookupWorker>();
        services.AddScoped<IStorefrontPhoneVerificationService, StorefrontPhoneVerificationService>();
        services.AddScoped<IStorefrontPaymentMethodService, StorefrontPaymentMethodService>();
        services.AddScoped<IStorefrontOrderPlacementService, StorefrontOrderPlacementService>();
        services.AddScoped<IStorefrontCheckoutService, StorefrontCheckoutService>();

        // "Gelince haber ver": istek sohbette kaydedilir, ürün stoğa girince SMS'i ürün bildiriminin işleyicisi hemen gönderir
        // (StorefrontProductNoticeWorker); zamanlanmış işi yoktur.
        services.AddScoped<IStorefrontStockAlertService, StorefrontStockAlertService>();
        services.AddScoped<IStorefrontStockAlertSender, StorefrontStockAlertSender>();
        // "Fiyatı düşünce haber ver": SMS'i zamanlanmış iş gönderir; gönderim sırası iki haberde ortaktır.
        services.AddScoped<IStorefrontPriceAlertService, StorefrontPriceAlertService>();
        services.AddScoped<IStorefrontPriceAlertSender, StorefrontPriceAlertSender>();
        services.AddScoped<IScheduledJob, StorefrontPriceAlertJob>();
        services.AddScoped(typeof(StorefrontProductAlertDispatcher<>));
        // Havale takibi: sitenin ödeme bildirimi kontrolü öne alır, zamanlanmış iş siparişi siteden okuyup müşteriye yazar.
        services.AddScoped<IStorefrontTransferFollowUpService, StorefrontTransferFollowUpService>();
        services.AddScoped<StorefrontTransferMessenger>();
        services.AddScoped<IExtensionWebhookHandler, TicimaxStorefrontPaymentWebhookHandler>();
        services.AddScoped<IExtensionWebhookHandler, IkasStorefrontPaymentWebhookHandler>();
        services.AddScoped<IScheduledJob, StorefrontTransferFollowUpJob>();
        // Yarım kalan sepet: izin veren ziyaretçiye zamanlanmış iş bir kez SMS gönderir, bağlantısı sepeti sohbette açar.
        services.AddScoped<IStorefrontCartReminderService, StorefrontCartReminderService>();
        services.AddScoped<IStorefrontCartResumeService, StorefrontCartResumeService>();
        services.AddScoped<IScheduledJob, StorefrontCartReminderJob>();
        // Birlikte alınan ürünler: zamanlanmış iş sitenin siparişlerinden çıkarır, sepete ürün eklenince önerilir.
        services.AddScoped<IStorefrontOrderHistoryReader, TicimaxStorefrontOrderHistoryReader>();
        services.AddScoped<IStorefrontProductPairService, StorefrontProductPairService>();
        services.AddScoped<IScheduledJob, StorefrontProductPairJob>();
        // Kombin ürünler: mağazanın sitesinde tanımladığı kombinler, istendiği anda siteden okunur.
        services.AddScoped<IStorefrontCombinationReader, TicimaxStorefrontCombinationReader>();
        services.AddScoped<IStorefrontCombinationService, StorefrontCombinationService>();

        // Sipariş durumu: telefon SMS koduyla doğrulanır, sipariş Sipariş Takip & İade'nin okuyucusuyla siteden okunur.
        services.AddScoped<IStorefrontOrderStatusService, StorefrontOrderStatusService>();
        services.AddScoped<IStorefrontOrderCancelService, StorefrontOrderCancelService>();
        services.AddScoped<StorefrontOrderCancellationRecorder>();
        services.AddScoped<StorefrontShownOrderReader>();
        services.AddScoped<StorefrontCargoTrackReader>();
        services.AddScoped<IStorefrontOrderCancellationPanelService, StorefrontOrderCancellationPanelService>();
        // Sohbetten iade / değişim talebi: talebi Sipariş Takip & İade açar (IOrderReturnRequestService, Wms.Persistance).
        services.AddScoped<IStorefrontReturnService, StorefrontReturnService>();

        // Kurala bağlı kupon: mağazanın sitesinde açtığı kupon, sepeti ayardaki tutara ulaşan ya da karar veremeyen ziyaretçiye verilir.
        services.AddScoped<IStorefrontCouponReader, TicimaxStorefrontCouponReader>();
        services.AddScoped<StorefrontCouponSource>();
        services.AddScoped<IStorefrontCouponService, StorefrontCouponService>();
        services.AddScoped<IStorefrontCouponPanelService, StorefrontCouponPanelService>();

        // "Yetkiliye bildireyim mi?": asistanın çözemediği konu, müşteri onaylarsa mağazaya bildirilir.
        services.AddScoped<IStorefrontOperatorRequestService, StorefrontOperatorRequestService>();
        // Talep toplama: teklif / demo / görüşme isteyen ziyaretçi sohbetteki formu doldurur, panelde Talepler'de izlenir.
        services.AddScoped<IStorefrontLeadService, StorefrontLeadService>();
        services.AddScoped<IStorefrontLeadPanelService, StorefrontLeadPanelService>();
        // İdare etme modu: bildirilen talebe cevap yazılmazsa müşteriye "talebiniz iletildi" yazılır.
        services.AddScoped<IStorefrontOperatorWaitService, StorefrontOperatorWaitService>();
        services.AddScoped<IScheduledJob, StorefrontOperatorWaitJob>();

        // Telefon bildirimleri: tipler API açılırken yazılır; sipariş sonucu ve ürün listesi sorunları bildirilir.
        services.AddSingleton<global::Application.Services.IPushNotificationTypeProvider, StorefrontPushNotificationTypeProvider>();
        services.AddScoped<IStorefrontPushNotifier, StorefrontPushNotifier>();

        services.AddScoped<IScheduledJob, StorefrontCatalogSyncJob>();

        // Resimle arama: ürün görselleri arka planda taranır (model ve Qdrant bağlantısı ana kayıtta: IEmbeddingService,
        // IImageVectorStore); ikisinden biri yoksa tarama ve arama kapalıdır.
        services.Configure<StorefrontImageIndexOptions>(configuration.GetSection(StorefrontImageIndexOptions.SectionName));
        services.AddHttpClient(StorefrontImageIndexService.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.MaxResponseContentBufferSize = 15 * 1024 * 1024;
        });
        services.AddScoped<IStorefrontCatalogImageRepository, StorefrontCatalogImageRepository>();
        services.AddScoped<IStorefrontImageIndexService, StorefrontImageIndexService>();
        services.AddScoped<IStorefrontImageSearchService, StorefrontImageSearchService>();
        // Sohbette ziyaretçinin gönderdiği fotoğraf: temizlenir, saklanır, benzeri aranır.
        services.AddScoped<IStorefrontChatPhotoService, StorefrontChatPhotoService>();
        services.AddScoped<IScheduledJob, StorefrontImageIndexJob>();

        // Sosyal Medya AI Asistanı (Instagram, ileride WhatsApp): ürün araçları bu uygulamayla ortaktır.
        services.AddSocialAssistantServices();
    }
}
