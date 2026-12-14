using System;
using Application.Services;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.Cargo;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Application.Services.Sms;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.MarketplaceQuestions;
using Application.Helpers.SizeAdvice;
using Application.Services.BackgroundJobs;
using Extension.Persistance.Concretes.Repositories;
using Extension.Persistance.Concretes.Services;
using Extension.Persistance.Concretes.Services.Cargo;
using Extension.Persistance.Concretes.Services.ConnectionTest;
using Extension.Application.Services.ConnectionTest;
using Extension.Persistance.Concretes.Services.OrderTracking;
using Extension.Persistance.Concretes.Services.OrderTracking.Providers;
using Extension.Persistance.Concretes.Services.Sms;
using Extension.Persistance.Concretes.Services.Verification;
using Extension.Persistance.Concretes.Services.Erp.Nebim;
using Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;
using Extension.Persistance.Concretes.Services.Marketplace;
using Extension.Persistance.Concretes.Services.MarketplaceQuestions;
using Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;
using Extension.Persistance.Concretes.Services.Website;
using Extension.Persistance.Concretes.Services.Website.Mcp;
using Extension.Persistance.Concretes.Services.Website.RateLimit;
using Extension.Application.Services.Webhook;
using Extension.Persistance.Concretes.Services.Webhook;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Extension.Persistance
{
    public static class ServiceRegistration
    {
        /// <summary>
        /// Extension (pazaryeri, website, kargo, ERP, e-fatura) repository ve servislerini DI'a kaydeder.
        /// AIMessageDbContext ve Repository&lt;T&gt; tabanı Persistance katmanından geldiği için
        /// <c>AddPersistanceServices</c> çağrısından sonra çağrılmalıdır.
        /// </summary>
        public static void AddExtensionServices(this IServiceCollection services)
        {
            // Extension HTTP çağrıları ExtensionRequestLogs'a yazılsın diye ayrı adlandırılmış istemciden geçer.
            services.AddScoped<IExtensionRequestLogContextAccessor, ExtensionRequestLogContextAccessor>();
            services.AddTransient<ExtensionHttpRequestLoggingHandler>();
            services.AddHttpClient("extension-http-logger")
                .AddHttpMessageHandler<ExtensionHttpRequestLoggingHandler>();

            // ikas'a giden bütün istekler mağazanın istek sınırından geçer; ikas için başka istemci kullanılmaz.
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<IkasRequestLimiter>();
            services.AddTransient<IkasRateLimitHandler>();
            services.AddHttpClient(IkasRateLimitHandler.LoggedClientName)
                .AddHttpMessageHandler<ExtensionHttpRequestLoggingHandler>()
                .AddHttpMessageHandler<IkasRateLimitHandler>();
            services.AddHttpClient(IkasRateLimitHandler.UnloggedClientName)
                .AddHttpMessageHandler<IkasRateLimitHandler>();

            // Extension tanımları ve şirket bazlı ayarlar
            services.AddScoped<IExtensionCategoryRepository, ExtensionCategoryRepository>();
            services.AddScoped<IExtensionDefinitionRepository, ExtensionDefinitionRepository>();
            // Bağlantı tipleri (API, Webhook, MCP ...) ve eklenti ↔ tip bağları
            services.AddScoped<IExtensionTypeRepository, ExtensionTypeRepository>();
            services.AddScoped<IExtensionDefinitionTypeRepository, ExtensionDefinitionTypeRepository>();
            services.AddScoped<IExtensionSettingCategoryRepository, ExtensionSettingCategoryRepository>();
            services.AddScoped<IExtensionSettingDefinitionRepository, ExtensionSettingDefinitionRepository>();
            // İş parametresi ↔ extension ayarı bağları: arka plan işlerinin şirket bazında açılıp kapanması.
            services.AddScoped<IBackgroundJobExtensionSettingRepository, BackgroundJobExtensionSettingRepository>();
            services.AddScoped<IBackgroundJobExtensionSettingService, BackgroundJobExtensionSettingService>();
            services.AddScoped<ICompanyExtensionRepository, CompanyExtensionRepository>();
            services.AddScoped<ICompanyExtensionSettingRepository, CompanyExtensionSettingRepository>();
            services.AddScoped<ICompanyExtensionService, CompanyExtensionService>();
            // Eklenti bildirimleri (webhook): bağlantı kimliği, gelen bildirim kaydı ve uygulamalara dağıtım. Bildirimi
            // işleyen uygulamalar IExtensionWebhookHandler'ı kendi kayıtlarında ekler (ör. E-Ticaret SMS).
            services.AddScoped<ICompanyExtensionWebhookRepository, CompanyExtensionWebhookRepository>();
            services.AddScoped<ICompanyExtensionWebhookOldPasswordRepository, CompanyExtensionWebhookOldPasswordRepository>();
            services.AddScoped<IExtensionWebhookEventRepository, ExtensionWebhookEventRepository>();
            services.AddScoped<IExtensionWebhookService, ExtensionWebhookService>();
            services.AddScoped<IExtensionFunctionToolRepository, ExtensionFunctionToolRepository>();
            services.AddScoped<IExtensionFunctionToolService, ExtensionFunctionToolService>();
            // AI araç izinleri: sohbet yalnız genel olarak açık ve şirketin izin verdiği araçları kullanır; araç
            // kayıtları API açılışında koddan eşitlenir.
            services.AddScoped<ICompanyExtensionToolPermissionRepository, CompanyExtensionToolPermissionRepository>();
            services.AddScoped<IExtensionToolPermissionService, ExtensionToolPermissionService>();
            services.AddHostedService<ExtensionFunctionToolSyncHostedService>();
            // AI Sohbet "Neler yapabilirim?" listesi
            services.AddScoped<IExtensionChatFeatureRepository, ExtensionChatFeatureRepository>();
            services.AddScoped<IExtensionChatFeatureService, ExtensionChatFeatureService>();

            // Nebim ERP
            services.AddScoped<INebimQueryRepository, NebimQueryRepository>();
            services.AddScoped<INebimQueryCategoryRepository, NebimQueryCategoryRepository>();
            services.AddScoped<INebimQueryCategoryMapRepository, NebimQueryCategoryMapRepository>();
            services.AddScoped<INebimQueryParameterRepository, NebimQueryParameterRepository>();
            services.AddScoped<INebimIntegratorService, NebimIntegratorService>();
            // Nebim hazırlığı: sohbetin okuma prosedürleri (nebim-sql, API'ye gömülü) müşterinin Nebim'ine buradan kurulur
            services.AddSingleton<NebimProcedurePackage>();
            services.AddSingleton<NebimProcedureSetupQueue>();
            services.AddScoped<INebimProcedureInstallerClient, NebimIntegratorService>();
            services.AddScoped<INebimProcedureSetupRepository, NebimProcedureSetupRepository>();
            services.AddScoped<NebimProcedureSetupReader>();
            services.AddScoped<NebimProcedureInstaller>();
            services.AddScoped<NebimMissingProcedureRecovery>();
            services.AddScoped<INebimProcedureSetupService, NebimProcedureSetupService>();
            services.AddScoped<IExtensionConnectionReadyHandler, NebimConnectionReadyHandler>();
            services.AddHostedService<NebimProcedureSetupWorker>();
            services.AddScoped<NebimProcedureRunner>();
            services.AddScoped<NebimQueryRunner>();
            services.AddScoped<NebimToolRouter>();
            services.AddScoped<INebimToolRouter, NebimCustomQueryToolRouter>();
            services.AddScoped<INebimQueryCatalogService, NebimQueryCatalogService>();
            // AI'ın sohbette yazdığı özel sorgular: cevap getiren sorgu sonraki sorularda baştan yazılmaz
            services.AddScoped<INebimCustomQueryRepository, NebimCustomQueryRepository>();
            services.AddScoped<INebimCustomQueryService, NebimCustomQueryService>();

            // Pazaryeri / website sağlayıcıları
            services.AddScoped<IMarketplaceCredentialProvider, MarketplaceCredentialProvider>();
            services.AddScoped<ITrendyolService, TrendyolService>();
            services.AddScoped<IBeymenService, BeymenService>();
            services.AddScoped<IBoynerService, BoynerService>();
            services.AddScoped<IN11Service, N11Service>();
            services.AddScoped<ITicimaxService, TicimaxService>();
            services.AddScoped<IIdeasoftService, IdeasoftService>();
            services.AddScoped<IIkasService, IkasService>();
            services.AddScoped<McpHttpClient>();
            services.AddScoped<IIkasMcpService, IkasMcpService>();
            services.AddScoped<IShopifyService, ShopifyService>();
            services.AddScoped<IHepsiburadaService, HepsiburadaService>();
            services.AddScoped<ICicekSepetiService, CicekSepetiService>();
            services.AddScoped<IModanisaService, ModanisaService>();
            services.AddScoped<IIdefixService, IdefixService>();

            // Kargo sağlayıcıları
            services.AddScoped<ICargoShipmentRepository, CargoShipmentRepository>();
            services.AddScoped<ICargoShipmentService, CargoShipmentService>();
            services.AddScoped<IDhlCargoService, DhlCargoService>();
            services.AddScoped<IHepsijetCargoService, HepsijetCargoService>();
            services.AddScoped<IYurticiCargoService, YurticiCargoService>();
            services.AddScoped<IArasCargoService, ArasCargoService>();
            services.AddScoped<ISuratCargoService, SuratCargoService>();
            // Gönderiyi firma koduna göre yukarıdaki servislerden birine devreder (iade gönderisi vb.).
            services.AddScoped<ICargoReferenceNumberService, CargoReferenceNumberService>();
            services.AddScoped<ICargoSenderService, CargoSenderService>();

            // Müşteri doğrulama kodları (SMS): kayıt açılır, gönderim NetGsm tarafındadır.
            services.AddScoped<IVerificationCodeRepository, VerificationCodeRepository>();
            services.AddScoped<IVerificationCodeService, VerificationCodeService>();

            // SMS gönderimi: sağlayıcı şirketin 'sms' kategorisindeki extension'ından seçilir.
            services.AddScoped<INetGsmService, NetGsmService>();
            services.AddScoped<ITelsamService, TelsamService>();
            services.AddScoped<ISmsSenderService, SmsSenderService>();

            // Müşteriye açık sipariş takip ekranı. Sipariş extension'ın sağlayıcısından okunur; yeni sağlayıcı
            // için IOrderTrackingOrderProvider eklenir ve kodu OrderTrackingProviderCodes.Supported'a yazılır.
            services.AddScoped<IOrderTrackingOrderProvider, TicimaxOrderTrackingProvider>();
            services.AddScoped<IOrderTrackingOrderProvider, IkasOrderTrackingProvider>();
            services.AddScoped<IOrderTrackingOrderReader, OrderTrackingOrderReader>();
            services.AddScoped<IOrderTrackingService, OrderTrackingService>();
            // İade talebinin sitedeki sipariş durumuna yazılması; durumu değiştirilebilen her site için bir sağlayıcı.
            services.AddScoped<IOrderReturnStatusProvider, TicimaxOrderReturnStatusProvider>();
            // İade yerine değişim siparişi ve hediye çeki; arayüzü uygulamayan sitede mağaza kaydı kendi panelinden açar.
            services.AddScoped<IOrderExchangeProvider, TicimaxOrderExchangeProvider>();
            services.AddScoped<IOrderExchangeProvider, IkasOrderExchangeProvider>();
            services.AddScoped<IOrderGiftVoucherProvider, TicimaxOrderGiftVoucherProvider>();
            services.AddScoped<IOrderReturnStatusService, OrderReturnStatusService>();
            // Müşterinin sipariş sayfasında önerilen ürünler; arayüzü uygulamayan sitede ürün önerilmez.
            services.AddScoped<IOrderRecommendationProvider, TicimaxOrderRecommendationProvider>();
            services.AddScoped<IOrderRecommendationService, OrderRecommendationService>();
            // Siparişi kargoya bildirmek için sağlayıcıdan okunan durum / kapıda ödeme / alıcı bilgisi.
            services.AddScoped<IOrderShipmentSourceService, OrderShipmentSourceService>();

            // Müşteriye gönderilen sipariş bağlantıları (SMS doğrulamasız detay + iade talebi).
            services.AddScoped<IOrderTrackingLinkRepository, OrderTrackingLinkRepository>();
            services.AddScoped<IOrderTrackingLinkService, OrderTrackingLinkService>();

            // Sipariş takip sayfasının kullanım verileri.
            services.AddScoped<IOrderTrackingUsageEventRepository, OrderTrackingUsageEventRepository>();
            services.AddScoped<IOrderTrackingUsageService, OrderTrackingUsageService>();

            // Extension istek logları ve tool yönlendirici
            services.AddScoped<IExtensionRequestLogRepository, ExtensionRequestLogRepository>();
            services.AddScoped<IExtensionRequestLogService, ExtensionRequestLogService>();
            services.AddScoped<IMarketplaceToolRouter, MarketplaceToolRouter>();
            services.AddScoped<IMarketplaceListReader, MarketplaceListReader>();

            // Bağlantı testi: ERP / web sitesi / pazaryeri eklentisi testi geçmeden kullanıma hazır sayılmaz. Yeni sağlayıcı
            // için kodu ExtensionConnectionTestCodes'a yazılır ve IExtensionConnectionTester kaydı eklenir.
            services.AddSingleton<IExtensionConnectionTestScope, ExtensionConnectionTestScope>();
            services.AddScoped<IExtensionConnectionTestService, ExtensionConnectionTestService>();
            services.AddScoped<IExtensionConnectionTester, NebimConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, TicimaxConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, IkasConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, ShopifyConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, IdeasoftConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, TrendyolConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, HepsiburadaConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, N11ConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, CicekSepetiConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, BoynerConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, BeymenConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, IdefixConnectionTester>();
            services.AddScoped<IExtensionConnectionTester, ModanisaConnectionTester>();

            // Pazaryeri soruları: şirket bazlı senkron (dbo.MarketplaceQuestionSyncStates) + zamanlanmış iş (dbo.BackgroundJobs).
            services.AddOptions<MarketplaceQuestionSyncOptions>().BindConfiguration(MarketplaceQuestionSyncOptions.SectionName);
            services.AddScoped<IMarketplaceQuestionRepository, MarketplaceQuestionRepository>();
            services.AddScoped<IMarketplaceQuestionStatusRepository, MarketplaceQuestionStatusRepository>();
            services.AddScoped<IMarketplaceQuestionStatusMappingRepository, MarketplaceQuestionStatusMappingRepository>();
            services.AddScoped<IMarketplaceQuestionSyncStateRepository, MarketplaceQuestionSyncStateRepository>();
            services.AddScoped<IMarketplaceQuestionSourceAdapter, TrendyolQuestionSourceAdapter>();
            services.AddScoped<IMarketplaceQuestionSourceAdapter, HepsiburadaQuestionSourceAdapter>();
            services.AddScoped<IMarketplaceQuestionSyncService, MarketplaceQuestionSyncService>();
            services.AddScoped<IMarketplaceQuestionService, MarketplaceQuestionService>();
            services.AddScoped<IScheduledJob, MarketplaceQuestionSyncJob>();

            // Soru cevaplama: AI taslağı + pazaryerine gönderme (sağlayıcı başına adaptör).
            services.AddScoped<IMarketplaceQuestionAnswerSender, TrendyolQuestionAnswerSender>();
            services.AddScoped<IMarketplaceQuestionAnswerSender, HepsiburadaQuestionAnswerSender>();
            services.AddScoped<IMarketplaceQuestionProductContextProvider, TrendyolQuestionProductContextProvider>();
            services.AddScoped<IMarketplaceQuestionSizeAdviceService, MarketplaceQuestionSizeAdviceService>();
            services.AddScoped<IMarketplaceQuestionAnswerService, MarketplaceQuestionAnswerService>();

            // Soru & Cevap AI ayarı (ton, uzunluk, pazaryerine göre otomatik cevaplama) + otomatik cevaplama işi (varsayılan 5 dk).
            services.AddOptions<MarketplaceQuestionAutoAnswerOptions>().BindConfiguration(MarketplaceQuestionAutoAnswerOptions.SectionName);
            // Beden hesabının ayarı (site asistanıyla ortak)
            services.AddOptions<SizeAdviceOptions>().BindConfiguration(SizeAdviceOptions.SectionName);
            services.AddScoped<IMarketplaceQuestionAiSettingRepository, MarketplaceQuestionAiSettingRepository>();
            services.AddScoped<IMarketplaceQuestionAiChannelSettingRepository, MarketplaceQuestionAiChannelSettingRepository>();
            services.AddScoped<IMarketplaceQuestionAiDraftRepository, MarketplaceQuestionAiDraftRepository>();
            services.AddScoped<IMarketplaceQuestionAiAttemptRepository, MarketplaceQuestionAiAttemptRepository>();
            services.AddScoped<IMarketplaceQuestionAiSettingService, MarketplaceQuestionAiSettingService>();
            services.AddScoped<IScheduledJob, MarketplaceQuestionAutoAnswerJob>();
            services.AddScoped<IMarketplaceQuestionAiModelResolver, MarketplaceQuestionAiModelResolver>();
            // Bilgi kaynakları ortak bilgi bankasında (dbo.KnowledgeBaseEntries, uygulama MARKETPLACE_QUESTIONS)
            services.AddScoped<IMarketplaceQuestionKnowledgeSourceService, MarketplaceQuestionKnowledgeSourceService>();
            // Soru & Cevap raporu (cevap süresi, cevap kaynağı, konular, en çok soru alan ürünler)
            services.AddScoped<IMarketplaceQuestionReportService, MarketplaceQuestionReportService>();

            // Ortak liste (yalnız Sistem Yöneticisi yönetir): pazaryeri başına AI modeli. Bilgi tipleri ortak bilgi bankasında.
            services.AddScoped<IMarketplaceQuestionAiModelMappingRepository, MarketplaceQuestionAiModelMappingRepository>();
            services.AddScoped<IMarketplaceQuestionAiModelMappingService, MarketplaceQuestionAiModelMappingService>();

            // Soru & Cevap telefon bildirimleri: tipler Bildirim Ayarları'nda, süre bildirimi zamanlanmış iştir.
            services.AddOptions<MarketplaceQuestionDeadlinePushOptions>().BindConfiguration(MarketplaceQuestionDeadlinePushOptions.SectionName);
            services.AddSingleton<IPushNotificationTypeProvider, MarketplaceQuestionPushNotificationTypeProvider>();
            services.AddScoped<IMarketplaceQuestionPushNotifier, MarketplaceQuestionPushNotifier>();
            services.AddScoped<IScheduledJob, MarketplaceQuestionDeadlinePushJob>();
        }
    }
}
