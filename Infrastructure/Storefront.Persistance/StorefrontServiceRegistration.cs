using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Application.Services.BackgroundJobs;
using Extension.Application.Services.Webhook;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Repositories;
using Storefront.Persistance.Concretes.Services;
using Storefront.Persistance.Concretes.Services.Catalog;
using Storefront.Persistance.Concretes.Services.Catalog.Webhook;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Conversation;
using Storefront.Persistance.Concretes.Services.Customer;
using Storefront.Persistance.Concretes.Services.ImageSearch;
using Storefront.Persistance.Concretes.Services.Geography;
using Storefront.Persistance.Concretes.Services.Order;
using Storefront.Persistance.Concretes.Services.Push;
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
        services.PostConfigure<StorefrontChatOptions>(o => o.PanelOrigins = panelOrigins);

        services.AddScoped<IStorefrontCatalogRepository, StorefrontCatalogRepository>();
        services.Configure<StorefrontCatalogSyncOptions>(configuration.GetSection(StorefrontCatalogSyncOptions.SectionName));

        services.AddScoped<IStorefrontWidgetService, StorefrontWidgetService>();
        services.AddScoped<IStorefrontShortcutService, StorefrontShortcutService>();
        services.AddScoped<IStorefrontClickService, StorefrontClickService>();
        services.AddScoped<IStorefrontPaymentSettingsService, StorefrontPaymentSettingsService>();
        services.AddScoped<IStorefrontPaymentAccountService, StorefrontPaymentAccountService>();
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
        services.AddScoped<IStorefrontQuickReplyService, StorefrontQuickReplyService>();
        // "Temsilci yazıyor" bilgisi bellekte tutulur; panel ve widget uçları aynı örneği kullanır.
        services.AddSingleton<IStorefrontTypingTracker, StorefrontTypingTracker>();
        services.AddScoped<IStorefrontKnowledgeSuggestionService, StorefrontKnowledgeSuggestionService>();
        // Panel: sohbetten kaydolan müşteriler ve ürün dizini (salt okunur listeler).
        services.AddScoped<IStorefrontCustomerPanelService, StorefrontCustomerPanelService>();
        services.AddScoped<IStorefrontProductPanelService, StorefrontProductPanelService>();
        // Panel: sohbetten verilen siparişler ve siparişe dönüşmemiş sepetler (salt okunur listeler).
        services.AddScoped<StorefrontOrderPanelReader>();
        services.AddScoped<IStorefrontOrderPanelService, StorefrontOrderPanelService>();
        services.AddScoped<IStorefrontDraftOrderPanelService, StorefrontDraftOrderPanelService>();

        // Ürün okuma: platform başına bir uyarlayıcı; eklentinin koduyla seçilir.
        services.AddScoped<IStorefrontCatalogProvider, TicimaxStorefrontCatalogProvider>();
        services.AddScoped<IStorefrontCatalogProvider, IkasStorefrontCatalogProvider>();
        services.AddScoped<IStorefrontCatalogService, StorefrontCatalogService>();
        // Ürün bildirimi (webhook): istek ürünü sıraya yazar, tüketici siteden okuyup dizini günceller. Gönderebilen
        // platformun uyarlayıcısı ve eklenti katmanının çağırdığı işleyeni ayrıca kaydedilir.
        services.AddScoped<IStorefrontProductLookupProvider, TicimaxStorefrontCatalogProvider>();
        services.AddScoped<IExtensionWebhookHandler, TicimaxStorefrontProductWebhookHandler>();
        services.AddScoped<IStorefrontCatalogUpdateService, StorefrontCatalogUpdateService>();
        services.AddSingleton<StorefrontProductNoticeQueue>();
        services.AddSingleton<IStorefrontProductNoticeQueue>(provider => provider.GetRequiredService<StorefrontProductNoticeQueue>());
        services.AddHostedService<StorefrontProductNoticeWorker>();
        services.AddScoped<IStorefrontProductService, StorefrontProductService>();
        services.AddScoped<IStorefrontCartService, StorefrontCartService>();
        services.AddScoped<IStorefrontAssistantService, StorefrontAssistantService>();
        // Bilgi Bankası ekranındaki doluluk göstergesi
        services.AddSingleton<global::Ai.Application.Services.IKnowledgeBaseCapacityCalculator, StorefrontKnowledgeCapacityCalculator>();

        // Sipariş tamamlama: platform başına bir sipariş uyarlayıcısı (üye, adres, sipariş yazar). Uyarlayıcısı olmayan
        // platformda (ikas) asistan ürün danışmanıdır: sepet ve sipariş kapalıdır.
        services.AddScoped<IStorefrontOrderGateway, TicimaxStorefrontOrderGateway>();
        services.AddScoped<StorefrontOrderGatewayResolver>();
        services.AddScoped<IStorefrontGeographyService, StorefrontGeographyService>();
        services.AddScoped<IStorefrontCustomerService, StorefrontCustomerService>();
        services.AddScoped<IStorefrontMemberService, StorefrontMemberService>();
        services.AddScoped<IStorefrontPhoneVerificationService, StorefrontPhoneVerificationService>();
        services.AddScoped<IStorefrontPaymentMethodService, StorefrontPaymentMethodService>();
        services.AddScoped<IStorefrontOrderPlacementService, StorefrontOrderPlacementService>();
        services.AddScoped<IStorefrontCheckoutService, StorefrontCheckoutService>();
        // Kartla ödeme (mağazanın PayTR hesabı; IPayTrClient ana kayıtta): form, sonucun işlenmesi ve yedek kontrol.
        services.AddScoped<IStorefrontCardPaymentService, StorefrontCardPaymentService>();
        services.AddScoped<IStorefrontPaymentResultService, StorefrontPaymentResultService>();
        services.AddScoped<IScheduledJob, StorefrontPaymentCheckJob>();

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
    }
}
