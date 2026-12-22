using System;
using System.Net.Http;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Application.Services.BackgroundJobs;
using Application.DTOs.Billing;
using Application.DTOs.Common;
using Application.DTOs.ExchangeRate;
using Application.DTOs.Logging;
using Application.DTOs.Mailing;
using Application.DTOs.PushNotification;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistance.Concretes.Repositories;
using Persistance.Concretes.Services;
using Persistance.Concretes.Services.BackgroundJobs;
using Persistance.Concretes.Services.Billing;
using Persistance.Concretes.Services.Common;
using Persistance.Concretes.Services.Mailing;
using Persistance.Concretes.Services.Settings;
using Persistance.Context;

namespace Persistance
{
    public static class ServiceRegistration
    {
        public static void AddPersistanceServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

            // Pooling: yüksek eşzamanlılıkta DbContext oluşturma maliyetini düşürür (context'in yalnızca options ctor'u vardır).
            services.AddDbContextPool<AIMessageDbContext>(options =>
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.CommandTimeout(300);
                    sqlOptions.EnableRetryOnFailure(3);
                }));

            // Firma veritabanı rehberi (dbo.CompanyDatabases): şirketin verisinin durduğu veritabanı. WMS bağlantısı buna göre seçilir.
            services.AddSingleton<Application.Services.Tenancy.ICompanyDatabaseDirectory>(provider =>
                new Concretes.Services.Tenancy.CompanyDatabaseDirectory(
                    connectionString,
                    provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Concretes.Services.Tenancy.CompanyDatabaseDirectory>>()));

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddSingleton<ILoginAttemptGuard, LoginAttemptGuard>();
            services.AddScoped<IUserSessionService, UserSessionService>();
            services.AddScoped<IUserLoginCodeRepository, UserLoginCodeRepository>();
            services.AddScoped<ITwoFactorLoginService, TwoFactorLoginService>();
            services.AddScoped<IUserPasswordResetCodeRepository, UserPasswordResetCodeRepository>();
            services.AddScoped<IPasswordResetCodeService, PasswordResetCodeService>();
            services.AddSingleton<PasswordResetQueue>();
            services.AddHostedService<PasswordResetSender>();
            services.AddScoped<IRoleRepository, RoleRepository>();
            services.AddScoped<IRoleService, RoleService>();
            services.AddScoped<IMenuRepository, MenuRepository>();
            services.AddScoped<IMenuService, MenuService>();
            services.AddScoped<IRoleMenuRepository, RoleMenuRepository>();
            services.AddScoped<IRoleMenuService, RoleMenuService>();
            services.AddScoped<IRoleUserRepository, RoleUserRepository>();
            services.AddScoped<IRoleUserService, RoleUserService>();
            services.AddScoped<IAppRepository, AppRepository>();
            services.AddScoped<IAppUserRepository, AppUserRepository>();
            services.AddScoped<IAppService, AppService>();
            services.AddScoped<IAppSetupService, AppSetupService>();
            services.AddScoped<IUserTypeRepository, UserTypeRepository>();
            services.AddScoped<IUserTypeService, UserTypeService>();

            services.AddScoped<ICountryRepository, CountryRepository>();
            services.AddScoped<ICityRepository, CityRepository>();
            services.AddScoped<IDistrictRepository, DistrictRepository>();
            services.AddScoped<INeighbourhoodRepository, NeighbourhoodRepository>();
            services.AddScoped<INeighbourhoodService, NeighbourhoodService>();
            services.AddScoped<IAddressService, AddressService>();
            services.AddMemoryCache();
            services.AddSingleton<ILocationCacheService, LocationCacheService>();

            services.AddHttpClient();

            // Görsel arama: fotoğraf → vektör (CLIP, ONNX), vektör veritabanı (Qdrant) ve dışarıdan yüklenen fotoğrafın
            // temizlenmesi. Model ve bağlantı tek kez yüklenir; model dosyası ya da Qdrant adresi yoksa özellik kapalı kalır.
            services.AddSingleton<IEmbeddingService, OnnxEmbeddingService>();
            services.AddOptions<QdrantOptions>().BindConfiguration(QdrantOptions.SectionName);
            services.AddSingleton<IImageVectorStore, QdrantImageVectorStore>();
            services.AddSingleton<IImageNormalizer, SkiaImageNormalizer>();
            services.AddScoped<IAwsS3SettingRepository, AwsS3SettingRepository>();
            services.AddScoped<IMailSettingRepository, MailSettingRepository>();
            services.AddScoped<IMailSettingService, MailSettingService>();
            services.AddScoped<IEmailTemplateService, EmailTemplateService>();

            // Müşteri mailleri: şablonlar, toplu gönderim, gönderim kuyruğu. Mailler kuyruğa yazılır, MAIL_DISPATCH işi gönderir.
            services.AddOptions<MailingOptions>().BindConfiguration(MailingOptions.SectionName);
            services.AddOptions<SubscriptionMailOptions>().BindConfiguration(SubscriptionMailOptions.SectionName);
            services.AddSingleton<MailRenderer>();
            services.AddSingleton<IMailOutbox, MailOutbox>();
            services.AddScoped<IUserMailer, UserMailer>();
            services.AddScoped<IMailTemplateService, MailTemplateService>();
            services.AddScoped<IMailAudienceService, MailAudienceService>();
            services.AddScoped<IMailCampaignService, MailCampaignService>();
            services.AddScoped<IMailDeliveryService, MailDeliveryService>();
            services.AddScoped<MailQueueProcessor>();
            services.AddScoped<IScheduledJob, MailDispatchJob>();
            services.AddScoped<IScheduledJob, SubscriptionMailJob>();

            services.AddScoped<IRegisterInvitationRepository, RegisterInvitationRepository>();

            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<INotificationUserRepository, NotificationUserRepository>();
            services.AddScoped<INotificationService, NotificationService>();

            // Telefon / tarayıcı bildirimleri (Web Push): uygulamalar IPushNotificationPublisher ile yayınlar, bildirim arka
            // planda (PushSender) cihazlara gider; tipler uygulamaların IPushNotificationTypeProvider kayıtlarından gelir.
            services.AddScoped<IPushServerKeyRepository, PushServerKeyRepository>();
            services.AddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
            services.AddScoped<IPushNotificationTypeRepository, PushNotificationTypeRepository>();
            services.AddScoped<ICompanyPushNotificationSettingRepository, CompanyPushNotificationSettingRepository>();
            services.AddScoped<IPushNotificationLogRepository, PushNotificationLogRepository>();
            services.AddScoped<IPushNotificationService, PushNotificationService>();
            // Her bildirim alıcıların uygulama içindeki listesine de yazılır (zil simgesi)
            services.AddScoped<INotificationInboxRepository, NotificationInboxRepository>();
            services.AddScoped<INotificationInboxService, NotificationInboxService>();
            services.AddScoped<IPushNotificationPublisher, PushNotificationPublisher>();
            services.AddScoped<IPushNotificationSettingService, PushNotificationSettingService>();
            services.AddHttpClient(PushNotificationService.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
            services.AddSingleton<PushQueue>();
            services.AddSingleton<IPushQueue>(provider => provider.GetRequiredService<PushQueue>());
            services.AddHostedService<PushSender>();
            // Bildirimin SMS'i: yayıncı kuyruğa yazar, NotificationSmsSender uygulamanın seçili SMS terminaliyle gönderir
            services.AddOptions<NotificationSmsOptions>().BindConfiguration(NotificationSmsOptions.SectionName);
            services.AddScoped<NotificationSmsTerminalStore>();
            services.AddScoped<NotificationSmsDeliveryService>();
            services.AddSingleton<NotificationSmsQueue>();
            services.AddSingleton<INotificationSmsQueue>(provider => provider.GetRequiredService<NotificationSmsQueue>());
            services.AddHostedService<NotificationSmsSender>();
            services.AddScoped<ILogService, LogService>();
            // AppLogs: yalnız hatalı / yavaş istekler yazılır, süresi dolan kayıtları APP_LOG_CLEANUP işi siler
            services.AddOptions<RequestAuditOptions>().BindConfiguration(RequestAuditOptions.SectionName);
            services.AddOptions<AppLogCleanupOptions>().BindConfiguration(AppLogCleanupOptions.SectionName);
            services.AddScoped<IScheduledJob, AppLogCleanupJob>();

            services.AddScoped<ICompanyRepository, CompanyRepository>();
            services.AddScoped<ICompanyService, CompanyService>();
            services.AddScoped<ICompanySettingCategoryRepository, CompanySettingCategoryRepository>();
            services.AddScoped<ICompanySettingDefinitionRepository, CompanySettingDefinitionRepository>();
            services.AddScoped<ICompanySettingRepository, CompanySettingRepository>();
            services.AddScoped<ICompanySettingService, CompanySettingService>();
            services.AddScoped<IDashboardService, DashboardService>();

            services.AddScoped<ISegmentRepository, SegmentRepository>();
            services.AddScoped<ISegmentService, SegmentService>();
            services.AddScoped<IConversationSegmentService, ConversationSegmentService>();

            services.AddScoped<IShortcutTypeRepository, ShortcutTypeRepository>();
            services.AddScoped<IShortcutRepository, ShortcutRepository>();
            services.AddScoped<IShortcutService, ShortcutService>();

            services.AddSingleton<IPresenceTracker, PresenceTracker>();
            services.AddScoped<IActiveUserService, ActiveUserService>();

            // Şirket Raporları: sayıları her uygulama kendi katmanındaki ICompanyReportSource ile verir.
            services.AddScoped<ICompanyReportService, CompanyReportService>();

            services.AddScoped<IPlanRepository, PlanRepository>();
            services.AddScoped<IPlanService, Persistance.Concretes.Services.Subscription.PlanService>();
            services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
            services.AddScoped<ISubscriptionService, Persistance.Concretes.Services.Subscription.SubscriptionService>();
            services.AddScoped<ISubscriptionPaymentRepository, SubscriptionPaymentRepository>();
            services.AddScoped<ISubscriptionPaymentService, Persistance.Concretes.Services.Subscription.SubscriptionPaymentService>();
            services.AddScoped<ISubscriptionUsageRepository, SubscriptionUsageRepository>();
            services.AddScoped<ISubscriptionUsageService, Persistance.Concretes.Services.Subscription.SubscriptionUsageService>();

            // Abonelik ve ödeme: paket, AI kredisi, PayTR
            services.AddOptions<BillingOptions>().BindConfiguration(BillingOptions.SectionName);
            services.AddHttpClient(PayTrClient.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));
            services.AddSingleton<IPayTrClient, PayTrClient>();
            services.AddScoped<IPayTrSettingsService, PayTrSettingsService>();
            services.AddScoped<ISubscriptionBankAccountService, SubscriptionBankAccountService>();
            services.AddScoped<ISubscriptionVoucherService, SubscriptionVoucherService>();
            services.AddScoped<IAiCreditSettingsService, AiCreditSettingsService>();
            services.AddScoped<IAiCreditService, AiCreditService>();
            services.AddScoped<IAiCreditAdminService, AiCreditAdminService>();
            services.AddScoped<IAiCreditNotifier, AiCreditNotifier>();
            services.AddSingleton<IPushNotificationTypeProvider, BillingPushNotificationTypeProvider>();
            services.AddScoped<ISubscriptionMailer, SubscriptionMailer>();
            services.AddScoped<IAiCreditLoadMailer, AiCreditLoadMailer>();
            services.AddScoped<ISubscriptionLifecycleService, SubscriptionLifecycleService>();
            services.AddScoped<ISubscriptionOverviewService, SubscriptionOverviewService>();
            services.AddScoped<IFreeAppService, FreeAppService>();
            services.AddScoped<ISubscriptionServiceGate, SubscriptionServiceGate>();
            services.AddScoped<ISubscriptionCheckoutService, SubscriptionCheckoutService>();
            // Otomatik yenileme: kayıtlı kart (şifreli PayTR anahtarları) ve bitişten önce karttan çekim yapan iş
            services.AddOptions<SubscriptionAutoRenewOptions>().BindConfiguration(SubscriptionAutoRenewOptions.SectionName);
            services.AddSingleton<SubscriptionCardCipher>();
            services.AddScoped<ISubscriptionCardService, SubscriptionCardService>();
            services.AddScoped<ISubscriptionAutoRenewService, SubscriptionAutoRenewService>();
            services.AddScoped<IScheduledJob, SubscriptionAutoRenewJob>();

            // Zamanlanmış işler: tek zamanlayıcı, uygulamaların IScheduledJob kayıtlarını dbo.BackgroundJobs'a göre çalıştırır.
            services.AddScoped<IBackgroundJobRepository, BackgroundJobRepository>();
            services.AddScoped<IBackgroundJobSettingDefinitionRepository, BackgroundJobSettingDefinitionRepository>();
            services.AddScoped<IBackgroundJobSettingRepository, BackgroundJobSettingRepository>();
            services.AddScoped<IBackgroundJobService, BackgroundJobService>();

            // AI loglarının yeni kolonları ve kur tablosu: istek kabul edilmeden önce yoksa kurulur
            services.AddHostedService<AiCostSchemaInstaller>();
            // Telefon bildirimi tabloları ve uygulamaların bildirim tipleri: istek kabul edilmeden önce kurulur
            services.AddHostedService<PushNotificationSchemaInstaller>();
            // Sipariş Takip & İade gibi uygulamaların yeni kolon ve tabloları: istek kabul edilmeden önce yoksa kurulur
            services.AddHostedService<AppSchemaInstaller>();
            services.AddHostedService<ScheduledJobHostedService>();

            // Döviz kurları (dbo.ExchangeRates): saatlik TCMB çekme işi (EXCHANGE_RATE_SYNC); AI maliyetinin TL karşılığı
            services.AddOptions<ExchangeRateOptions>().BindConfiguration(ExchangeRateOptions.SectionName);
            services.AddScoped<IExchangeRateRepository, ExchangeRateRepository>();
            services.AddScoped<IExchangeRateService, ExchangeRateService>();
            services.AddScoped<IScheduledJob, ExchangeRateSyncJob>();

            var fileStorageProvider = configuration.GetValue<int>("FileStorage:Provider");
            if (fileStorageProvider == 3)
                services.AddScoped<IFileUploadService, LocalFileUploadService>();
            else if (fileStorageProvider == 2)
                services.AddScoped<IFileUploadService, S3FileUploadService>();
            else
                services.AddScoped<IFileUploadService, FileUploadService>();

            // Terminalden client / API yayını (DeployController); ayar: appsettings "Deploy"
            services.AddScoped<IClientPublishService, ClientPublishService>();
            services.AddScoped<IApiPublishService, ApiPublishService>();
            services.AddScoped<IDeployNotificationService, DeployNotificationService>();

            // Yayının veritabanındaki ayarları: izinli IP'ler (dbo.DeployAllowedIps), bildirim alıcıları (dbo.DeployNotifyEmails)
            services.AddScoped<IDeployAllowedIpRepository, DeployAllowedIpRepository>();
            services.AddScoped<IDeployNotifyEmailRepository, DeployNotifyEmailRepository>();
            services.AddScoped<IDeployAccessService, DeployAccessService>();

            // Sürüm notları (dbo.ReleaseNotes): yayın aracı yazar, Sürüm Notları sayfası okur, Sistem Yöneticisi düzeltir
            services.AddScoped<IReleaseNoteRepository, ReleaseNoteRepository>();
            services.AddScoped<IReleaseNoteService, ReleaseNoteService>();

            // Ana sayfa (/home): referans firmalar (dbo.SiteReferences) ve eklentilerdeki firmalar
            services.AddScoped<ISiteReferenceRepository, SiteReferenceRepository>();
            services.AddScoped<ISiteReferenceService, SiteReferenceService>();
            services.AddScoped<IHomeContentService, HomeContentService>();

            // Veritabanı Şeması sayfası (yalnız okur, yalnız Sistem Yöneticisi)
            services.AddScoped<IDatabaseSchemaService, DatabaseSchemaService>();

            // Yayın uçlarına izinsiz istek atan IP'ler (dbo.BlockedIps); her istekte BlockedIpMiddleware bakar
            services.AddScoped<IBlockedIpRepository, BlockedIpRepository>();
            services.AddScoped<IBlockedIpService, BlockedIpService>();

            // Şirket verisine erişim: kendi şirketi ya da Sistem Yöneticisi
            services.AddScoped<ICompanyAccessService, CompanyAccessService>();

            // Rol verme / kaldırma: Sistem Yöneticisi ya da kendi şirketinde Şirket Yöneticisi
            services.AddScoped<IRoleAssignmentAccessService, RoleAssignmentAccessService>();

            // Hazır cevaplar (cevap alanında "/" ile): bütün uygulamaların ortak listesi
            services.AddScoped<ICannedAnswerRepository, CannedAnswerRepository>();
            services.AddScoped<ICannedAnswerService, CannedAnswerService>();

            // Ekranlardaki "Excel'den Aktar": şablon ve dosya okuma (durumsuz, kayıt yapmaz)
            services.AddScoped<IExcelSheetService, ExcelSheetService>();
        }
    }
}
