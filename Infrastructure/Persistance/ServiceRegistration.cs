using System;
using System.Net.Http;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Application.DTOs.Common;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistance.Concretes.Repositories;
using Persistance.Concretes.Services;
using Persistance.Concretes.Services.Common;
using Persistance.Concretes.Services.Settings;
using Persistance.Context;
using Persistance.Concretes.Services.Ai.AiChatServices;
using Application.Services.Marketplace;
using Persistance.Concretes.Services.Marketplace;
using Persistance.Concretes.Services.Extensions;
using Persistance.Concretes.Services.Extension.Erp.Nebim;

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

            services.AddScoped<IExtensionRequestLogContextAccessor, ExtensionRequestLogContextAccessor>();
            services.AddTransient<ExtensionHttpRequestLoggingHandler>();
            services.AddHttpClient("extension-http-logger")
                .AddHttpMessageHandler<ExtensionHttpRequestLoggingHandler>();
            services.AddHttpClient();
            services.AddScoped<IAwsS3SettingRepository, AwsS3SettingRepository>();
            services.AddScoped<IMailSettingRepository, MailSettingRepository>();
            services.AddScoped<IMailSettingService, MailSettingService>();
            services.AddScoped<IEmailTemplateService, EmailTemplateService>();
            services.AddScoped<INetGsmSettingRepository, NetGsmSettingRepository>();

            services.AddScoped<IRegisterInvitationRepository, RegisterInvitationRepository>();

            services.AddScoped<IConversationTypeRepository, ConversationTypeRepository>();
            services.AddScoped<IConversationTypeService, ConversationTypeService>();
            services.AddScoped<ITaxOfficeRepository, TaxOfficeRepository>();
            services.AddScoped<ITagRepository, TagRepository>();
            services.AddScoped<ITagService, TagService>();
            services.AddScoped<IConversationTagRepository, ConversationTagRepository>();
            services.AddScoped<IConversationTagService, ConversationTagService>();
            services.AddScoped<IConversationNoteRepository, ConversationNoteRepository>();
            services.AddScoped<IConversationNoteService, ConversationNoteService>();
            services.AddScoped<IMessageRepository, MessageRepository>();
            services.AddScoped<IMessageService, MessageService>();
            services.AddScoped<IConversationRepository, ConversationRepository>();
            services.AddScoped<IConversationService, ConversationService>();

            services.AddScoped<IAiAssistantRepository, AiAssistantRepository>();
            services.AddScoped<IAiAssistantService, AiAssistantService>();
            services.AddScoped<IAiKnowledgeRepository, AiKnowledgeRepository>();
            services.AddScoped<IAiKnowledgeTypeRepository, AiKnowledgeTypeRepository>();
            services.AddScoped<IAiMessageRepository, AiMessageRepository>();
            services.AddScoped<IAiService, AiService>();
            services.AddScoped<IAiMessageService, AiMessageService>();
            services.AddScoped<IAiModelRepository, AiModelRepository>();
            services.AddScoped<IAiModelService, AiModelService>();
            services.AddScoped<IAiProviderRepository, AiProviderRepository>();
            services.AddScoped<IAiProviderService, AiProviderService>();
            services.AddScoped<IAiSettingRepository, AiSettingRepository>();
            services.AddScoped<IAiSettingService, AiSettingService>();
            services.AddScoped<IAiProviderSettingRepository, AiProviderSettingRepository>();
            services.AddScoped<IAiProviderSettingService, AiProviderSettingService>();
            services.AddScoped<IAiChatService, AiChatService>();
            services.AddScoped<IOpenAiClientService, OpenAiClientService>();
            services.Configure<AiChatLlmOptions>(configuration.GetSection("AiChatLlm"));

            // AI chat yük yönetimi: eşzamanlılık limiti, konfigürasyon önbelleği ve LLM bağlantı havuzu
            services.Configure<AiChatProcessingOptions>(configuration.GetSection(AiChatProcessingOptions.SectionName));
            services.AddSingleton<IAiChatConcurrencyLimiter, AiChatConcurrencyLimiter>();
            services.AddScoped<IAiChatContextService, AiChatContextService>();
            services.AddHttpClient(OpenAiClientService.LlmHttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
                    EnableMultipleHttp2Connections = true
                });
            services.Configure<LlmPlannerOptions>(configuration.GetSection("LlmPlanner"));
            services.Configure<NebimPlannerTrainingOptions>(configuration.GetSection("NebimPlannerTraining"));
            services.AddScoped<OpenAiPlannerClient>();
            services.AddScoped<SqlCoderPlannerClient>();
            services.AddScoped<ILlmPlannerClient, LlmPlannerClient>();
            services.AddScoped<IChatHistoryService, ChatHistoryService>();
            services.AddScoped<IAiChatValidationService, Persistance.Concretes.Services.Ai.AiChatServices.Validators.AiChatValidationService>();
            services.AddSingleton<IAiChatQueueService, AiChatQueueService>();
            services.AddHostedService<AiChatBackgroundService>();
            services.AddScoped<IAiChatValidator, Persistance.Concretes.Services.Ai.AiChatServices.Validators.SubscriptionValidator>();
            services.AddScoped<IAiChatValidator, Persistance.Concretes.Services.Ai.AiChatServices.Validators.EscalateToHumanValidator>();
            services.AddScoped<IAiChatValidator, Persistance.Concretes.Services.Ai.AiChatServices.Validators.WorkHoursValidator>();
            services.AddScoped<IAiRequestLogRepository, AiRequestLogRepository>();
            services.AddScoped<IAiRequestLogService, AiRequestLogService>();
            services.AddScoped<IAiRequestLogFineTuneService, Persistance.Concretes.Services.Ai.AiRequestLogFineTuneService>();
            services.Configure<AiRequestLogFineTuneOptions>(configuration.GetSection("AiRequestLogFineTune"));

            // Nebim ERP
            services.AddScoped<Application.Repositories.IRepository<Domain.Entities.CompanyNebimConnection>, Persistance.Concretes.Repositories.Repository<Domain.Entities.CompanyNebimConnection>>();
            services.AddScoped<Application.Services.Nebim.INebimConnectionResolver, NebimConnectionResolver>();
            services.AddScoped<Application.Services.Nebim.INebimIntegratorService, NebimIntegratorService>();
            services.AddScoped<INebimQueryRepository, NebimQueryRepository>();
            services.AddScoped<INebimMissingToolRequestRepository, NebimMissingToolRequestRepository>();
            services.AddScoped<INebimCustomQueryExecutionLogRepository, NebimCustomQueryExecutionLogRepository>();
            services.AddScoped<Application.Services.Nebim.INebimCustomQueryService, NebimCustomQueryService>();
            services.AddScoped<INebimQueryCategoryRepository, NebimQueryCategoryRepository>();
            services.AddScoped<INebimQueryCategoryMapRepository, NebimQueryCategoryMapRepository>();
            services.AddScoped<INebimQueryParameterRepository, NebimQueryParameterRepository>();
            services.AddScoped<INebimQueryExecutionLogRepository, NebimQueryExecutionLogRepository>();
            services.AddScoped<Application.Services.Nebim.INebimQueryService, NebimQueryService>();
            services.AddScoped<Application.Services.Nebim.INebimReadModelService, NebimReadModelService>();
            services.AddScoped<Application.Services.Nebim.INebimToolRouter, NebimToolRouter>();
            services.AddScoped<Application.Services.Nebim.INebimQueryCatalogService, NebimQueryCatalogService>();
            services.AddScoped<Application.Services.Nebim.INebimPlannerTrainingService, NebimPlannerTrainingService>();
            services.AddSingleton<Application.Services.Nebim.INebimPlannerExampleStore, NebimPlannerExampleStore>();

            services.AddScoped<IPromptRepository, PromptRepository>();
            services.AddScoped<IPromptAiAssistantRepository, PromptAiAssistantRepository>();
            services.AddScoped<IPromptAiAssistantService, PromptAiAssistantService>();
            services.AddScoped<IPromptTypeRepository, PromptTypeRepository>();
            services.AddScoped<IPromptTypeService, PromptTypeService>();

            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<INotificationUserRepository, NotificationUserRepository>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<ILogService, LogService>();

            services.AddScoped<ICompanyRepository, CompanyRepository>();
            services.AddScoped<ICompanyService, CompanyService>();
            services.AddScoped<ICompanySettingRepository, CompanySettingRepository>();
            services.AddScoped<ICompanySettingService, CompanySettingService>();
            services.AddScoped<ICompanyExtensionService, CompanyExtensionService>();
            services.AddScoped<IExtensionDefinitionRepository, ExtensionDefinitionRepository>();
            services.AddScoped<IExtensionSettingDefinitionRepository, ExtensionSettingDefinitionRepository>();
            services.AddScoped<ICompanyExtensionRepository, CompanyExtensionRepository>();
            services.AddScoped<ICompanyExtensionSettingRepository, CompanyExtensionSettingRepository>();
            services.AddScoped<IExtensionFunctionToolRepository, ExtensionFunctionToolRepository>();
            services.AddScoped<IExtensionFunctionToolService, ExtensionFunctionToolService>();

            services.AddScoped<IMarketplaceCredentialProvider, MarketplaceCredentialProvider>();
            services.AddScoped<ITrendyolService, TrendyolService>();
            services.AddScoped<IBeymenService, BeymenService>();
            services.AddScoped<IBoynerService, BoynerService>();
            services.AddScoped<ITicimaxService, TicimaxService>();
            services.AddScoped<IIdeasoftService, IdeasoftService>();
            services.AddScoped<IIkasService, IkasService>();
            services.AddScoped<IShopifyService, ShopifyService>();
            services.AddScoped<IHepsiburadaService, HepsiburadaService>();
            services.AddScoped<IMngCargoService, MngCargoService>();
            services.AddScoped<IHepsijetCargoService, HepsijetCargoService>();
            services.AddScoped<IYurticiCargoService, YurticiCargoService>();
            services.AddScoped<IArasCargoService, ArasCargoService>();
            services.AddScoped<ISuratCargoService, SuratCargoService>();
            services.AddScoped<IExtensionRequestLogRepository, ExtensionRequestLogRepository>();
            services.AddScoped<IMarketplaceToolRouter, MarketplaceToolRouter>();

            services.AddScoped<IDashboardService, DashboardService>();

            services.AddScoped<ISegmentRepository, SegmentRepository>();
            services.AddScoped<IConversationSegmentRepository, ConversationSegmentRepository>();
            services.AddScoped<ISegmentService, SegmentService>();
            services.AddScoped<IConversationSegmentService, ConversationSegmentService>();

            services.AddScoped<IConversationListDescriptionRepository, ConversationListDescriptionRepository>();
            services.AddScoped<IConversationListRepository, ConversationListRepository>();
            services.AddScoped<IConversationListService, ConversationListService>();

            services.AddScoped<IShortcutTypeRepository, ShortcutTypeRepository>();
            services.AddScoped<IShortcutRepository, ShortcutRepository>();
            services.AddScoped<IShortcutService, ShortcutService>();

            services.AddSingleton<IPresenceTracker, PresenceTracker>();

            services.AddScoped<IPlanRepository, PlanRepository>();
            services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
            services.AddScoped<ISubscriptionService, Persistance.Concretes.Services.Subscription.SubscriptionService>();
            services.AddScoped<ISubscriptionPaymentRepository, SubscriptionPaymentRepository>();
            services.AddScoped<ISubscriptionUsageRepository, SubscriptionUsageRepository>();

            var fileStorageProvider = configuration.GetValue<int>("FileStorage:Provider");
            if (fileStorageProvider == 3)
                services.AddScoped<IFileUploadService, LocalFileUploadService>();
            else if (fileStorageProvider == 2)
                services.AddScoped<IFileUploadService, S3FileUploadService>();
            else
                services.AddScoped<IFileUploadService, FileUploadService>();
        }
    }
}
