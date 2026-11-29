using System;
using System.Net.Http;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Application.Services.BackgroundJobs;
using Application.DTOs.Common;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistance.Concretes.Repositories;
using Persistance.Concretes.Services;
using Persistance.Concretes.Services.BackgroundJobs;
using Persistance.Concretes.Services.Common;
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

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IAuthService, AuthService>();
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
            services.AddScoped<IUserCompanyRepository, UserCompanyRepository>();
            services.AddScoped<IUserCompanyService, UserCompanyService>();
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
            services.AddScoped<IAwsS3SettingRepository, AwsS3SettingRepository>();
            services.AddScoped<IMailSettingRepository, MailSettingRepository>();
            services.AddScoped<IMailSettingService, MailSettingService>();
            services.AddScoped<IEmailTemplateService, EmailTemplateService>();
            services.AddScoped<INetGsmSettingRepository, NetGsmSettingRepository>();

            services.AddScoped<IRegisterInvitationRepository, RegisterInvitationRepository>();

            services.AddScoped<ITaxOfficeRepository, TaxOfficeRepository>();

            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<INotificationUserRepository, NotificationUserRepository>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<ILogService, LogService>();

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

            services.AddScoped<IPlanRepository, PlanRepository>();
            services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
            services.AddScoped<ISubscriptionService, Persistance.Concretes.Services.Subscription.SubscriptionService>();
            services.AddScoped<ISubscriptionPaymentRepository, SubscriptionPaymentRepository>();
            services.AddScoped<ISubscriptionUsageRepository, SubscriptionUsageRepository>();

            // Zamanlanmış işler: tek zamanlayıcı, modüllerin IScheduledJob kayıtlarını dbo.BackgroundJobs'a göre çalıştırır.
            services.AddScoped<IBackgroundJobRepository, BackgroundJobRepository>();
            services.AddScoped<IBackgroundJobSettingDefinitionRepository, BackgroundJobSettingDefinitionRepository>();
            services.AddScoped<IBackgroundJobSettingRepository, BackgroundJobSettingRepository>();
            services.AddScoped<IBackgroundJobService, BackgroundJobService>();
            services.AddHostedService<ScheduledJobHostedService>();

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
        }
    }
}
