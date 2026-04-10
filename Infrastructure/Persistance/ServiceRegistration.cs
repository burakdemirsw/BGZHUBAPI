using System;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistance.Concretes.Repositories;
using Persistance.Concretes.Services;
using Persistance.Concretes.Services.Common;
using Persistance.Concretes.Services.Settings;
using Persistance.Context;
using ExternalServices.Ticimax.Customer;
using ExternalServices.Ticimax.Order;
using ExternalServices.Ticimax.Product;
using Persistance.Concretes.Services.Ai.AiChatServices;

namespace Persistance
{
    public static class ServiceRegistration
    {
        public static void AddPersistanceServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

            services.AddDbContext<AIMessageDbContext>(options =>
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.CommandTimeout(300); // 5 dakika timeout
                    sqlOptions.EnableRetryOnFailure(3);
                }));

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserService, UserService>();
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
            services.AddScoped<IItemRepository, ItemRepository>();
            services.AddScoped<IItemService, ItemService>();
            services.AddScoped<IIntegrationRepository, IntegrationRepository>();
            services.AddScoped<IIntegrationUserRepository, IntegrationUserRepository>();
            services.AddScoped<IIntegrationPropertyRepository, IntegrationPropertyRepository>();
            services.AddScoped<IIntegrationService, IntegrationService>();
            services.AddScoped<IIntegrationPropertyValidationService, IntegrationPropertyValidationService>();
            services.AddScoped<IIntegrationTypeRepository, IntegrationTypeRepository>();
            services.AddScoped<IIntegrationTypeService, IntegrationTypeService>();
            services.AddScoped<IIntegrationConnectionTypeRepository, IntegrationConnectionTypeRepository>();
            services.AddScoped<IIntegrationConnectionTypeService, IntegrationConnectionTypeService>();
            services.AddScoped<IIntegrationConnectionRepository, IntegrationConnectionRepository>();
            services.AddScoped<IIntegrationConnectionService, IntegrationConnectionService>();
            services.AddScoped<IUserIntegrationUserSocialMediaAccountRepository, UserIntegrationUserSocialMediaAccountRepository>();
            services.AddScoped<IUserIntegrationUserSocialMediaAccountService, UserIntegrationUserSocialMediaAccountService>();
            services.AddScoped<IRepository<UserIntegrationUserSocialMediaAccount>, UserIntegrationUserSocialMediaAccountRepository>();
            services.AddScoped<IIntegrationCustomerRepository, IntegrationCustomerRepository>();
            services.AddScoped<IIntegrationCustomerService, IntegrationCustomerService>();
            services.AddScoped<ITicimaxCustomerService, ExternalServices.Ticimax.Customer.TicimaxCustomerService>();
            services.AddScoped<ITicimaxOrderService, TicimaxOrderIntegrationService>();
            services.AddScoped<ITicimaxProductService, TicimaxProductIntegrationService>();
            services.AddScoped<ITrendyolService, TrendyolService>();
            services.AddScoped<ICountryRepository, CountryRepository>();
            services.AddScoped<ICityRepository, CityRepository>();
            services.AddScoped<IDistrictRepository, DistrictRepository>();
            services.AddScoped<INeighbourhoodRepository, NeighbourhoodRepository>();
            services.AddScoped<INeighbourhoodService, NeighbourhoodService>();
            services.AddScoped<IAddressService, AddressService>();
            services.AddMemoryCache();
            services.AddSingleton<ILocationCacheService, LocationCacheService>();
            services.AddScoped<IMailSettingRepository, MailSettingRepository>();
            services.AddScoped<IMailSettingService, MailSettingService>();
            services.AddScoped<IEmailTemplateService, EmailTemplateService>();
            services.AddScoped<INetGsmSettingRepository, NetGsmSettingRepository>();
            services.AddScoped<INetGsmSettingService, NetGsmSettingService>();
            services.AddScoped<ITeamRepository, TeamRepository>();
            services.AddScoped<ITeamInvitationRepository, TeamInvitationRepository>();
            services.AddScoped<ITeamSettingRepository, TeamSettingRepository>();
            services.AddScoped<ITeamService, TeamService>();
            services.AddScoped<ITeamUserRepository, TeamUserRepository>();
            services.AddScoped<ITeamUserService, TeamUserService>();
            services.AddScoped<IRegisterInvitationRepository, RegisterInvitationRepository>();
            services.AddScoped<ICustomerTypeRepository, CustomerTypeRepository>();
            services.AddScoped<ICustomerTypeService, CustomerTypeService>();
            services.AddScoped<IConversationTypeRepository, ConversationTypeRepository>();
            services.AddScoped<IConversationTypeService, ConversationTypeService>();
            services.AddScoped<IContactTypeRepository, ContactTypeRepository>();
            services.AddScoped<IContactTypeService, ContactTypeService>();
            services.AddScoped<IAddressTypeRepository, AddressTypeRepository>();
            services.AddScoped<IAddressTypeService, AddressTypeService>();
            services.AddScoped<ITaxOfficeRepository, TaxOfficeRepository>();
            services.AddScoped<ITaxOfficeService, TaxOfficeService>();
            services.AddScoped<ICustomerDescriptionRepository, CustomerDescriptionRepository>();
            services.AddScoped<ICustomerDescriptionService, CustomerDescriptionService>();
            services.AddScoped<ICustomerAddressRepository, CustomerAddressRepository>();
            services.AddScoped<ICustomerAddressService, CustomerAddressService>();
            services.AddScoped<ICustomerContactRepository, CustomerContactRepository>();
            services.AddScoped<ICustomerContactService, CustomerContactService>();
            services.AddScoped<ISocialMediaAccountRepository, SocialMediaAccountRepository>();
            services.AddScoped<IUserSocialMediaAccountPropertyRepository, UserSocialMediaAccountPropertyRepository>();
            services.AddScoped<IUserSocialMediaAccountRepository, UserSocialMediaAccountRepository>();
            services.AddScoped<ISocialMediaService, SocialMediaService>();
            services.AddScoped<ITagRepository, TagRepository>();
            services.AddScoped<ITagService, TagService>();
            services.AddScoped<IConversationTagRepository, ConversationTagRepository>();
            services.AddScoped<IConversationTagService, ConversationTagService>();
            services.AddScoped<IConversationNoteRepository, ConversationNoteRepository>();
            services.AddScoped<IConversationNoteService, ConversationNoteService>();
            services.AddScoped<IMessageRepository, MessageRepository>();
            services.AddScoped<IMessageService, MessageService>();
            services.AddScoped<IAiAssistantRepository, AiAssistantRepository>();
            services.AddScoped<IAiAssistantService, AiAssistantService>();
            services.AddScoped<IAiKnowledgeRepository, AiKnowledgeRepository>();
            services.AddScoped<IAiKnowledgeTypeRepository, AiKnowledgeTypeRepository>();
            services.AddScoped<IAiMessageRepository, AiMessageRepository>();
            services.AddScoped<IAiMessageService, AiMessageService>();
            services.AddScoped<IAiService, AiService>();
            services.AddScoped<IAiModelRepository, AiModelRepository>();
            services.AddScoped<IAiModelService, AiModelService>();
            services.AddScoped<IAiProviderRepository, AiProviderRepository>();
            services.AddScoped<IAiProviderService, AiProviderService>();
            services.AddScoped<IAiSettingRepository, AiSettingRepository>();
            services.AddScoped<IAiSettingService, AiSettingService>();
            services.AddScoped<IAiProviderSettingRepository, AiProviderSettingRepository>();
            services.AddScoped<IAiProviderSettingService, AiProviderSettingService>();
            services.AddScoped<ICustomerRepository, CustomerRepository>();
            services.AddScoped<IConversationRepository, ConversationRepository>();
            services.AddScoped<ICustomerService, CustomerService>();
            services.AddScoped<IConversationService, ConversationService>();
            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<INotificationUserRepository, NotificationUserRepository>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IRequestCategoryRepository, RequestCategoryRepository>();
            services.AddScoped<IRequestCategoryService, RequestCategoryService>();
            services.AddScoped<IRequestPriorityRepository, RequestPriorityRepository>();
            services.AddScoped<IRequestPriorityService, RequestPriorityService>();
            services.AddScoped<IRequestStatusRepository, RequestStatusRepository>();
            services.AddScoped<IRequestStatusService, RequestStatusService>();
            services.AddScoped<IUserRequestRepository, UserRequestRepository>();
            services.AddScoped<IUserRequestMessageRepository, UserRequestMessageRepository>();
            services.AddScoped<IUserRequestService, UserRequestService>();
            services.AddScoped<ILogService, LogService>();
            services.AddScoped<IPromptRepository, PromptRepository>();
            services.AddScoped<IPromptService, PromptService>();
            services.AddScoped<IPromptAiAssistantRepository, PromptAiAssistantRepository>();
            services.AddScoped<IPromptAiAssistantService, PromptAiAssistantService>();
            services.AddScoped<IPromptTypeRepository, PromptTypeRepository>();
            services.AddScoped<IPromptTypeService, PromptTypeService>();
            services.AddScoped<IAiChatService, AiChatService>();
            services.AddScoped<IOpenAiClientService, OpenAiClientService>();
            services.AddScoped<IChatHistoryService, ChatHistoryService>();
            services.AddScoped<IAiChatValidationService, Persistance.Concretes.Services.Ai.AiChatServices.Validators.AiChatValidationService>();

            // AI Chat Queue (Channel<T>) - Singleton: kanal app lifetime boyunca yaşar
            services.AddSingleton<IAiChatQueueService, AiChatQueueService>();
            services.AddHostedService<AiChatBackgroundService>();
            services.AddScoped<IAiChatValidator, Persistance.Concretes.Services.Ai.AiChatServices.Validators.SubscriptionValidator>();
            services.AddScoped<IAiChatValidator, Persistance.Concretes.Services.Ai.AiChatServices.Validators.EscalateToHumanValidator>();
            services.AddScoped<IAiChatValidator, Persistance.Concretes.Services.Ai.AiChatServices.Validators.CompanyProductsValidator>();
            services.AddScoped<IAiChatValidator, Persistance.Concretes.Services.Ai.AiChatServices.Validators.WorkHoursValidator>();
            services.AddScoped<IAiRequestLogRepository, AiRequestLogRepository>();
            services.AddScoped<IAiRequestLogService, AiRequestLogService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // ORDER MANAGEMENT SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            // Repositories
            services.AddScoped<IOrderStatusRepository, OrderStatusRepository>();
            services.AddScoped<IPaymentTypeRepository, PaymentTypeRepository>();
            services.AddScoped<IPaymentStatusRepository, PaymentStatusRepository>();
            services.AddScoped<IOrderRepository, OrderRepository>();
            services.AddScoped<IOrderItemRepository, OrderItemRepository>();
            services.AddScoped<IOrderPaymentRepository, OrderPaymentRepository>();

            // Services
            services.AddScoped<IOrderStatusService, OrderStatusService>();
            services.AddScoped<IPaymentTypeService, PaymentTypeService>();
            services.AddScoped<IPaymentStatusService, PaymentStatusService>();
            services.AddScoped<IOrderService, OrderService>();
            services.AddScoped<IOrderItemService, OrderItemService>();
            services.AddScoped<IOrderPaymentService, OrderPaymentService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // COMPANY SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<ICompanyRepository, CompanyRepository>();
            services.AddScoped<ICompanyService, CompanyService>();
            services.AddScoped<ICompanySettingRepository, CompanySettingRepository>();
            services.AddScoped<ICompanySettingService, CompanySettingService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // DASHBOARD SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<IDashboardService, DashboardService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // SEGMENT SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<ISegmentRepository, SegmentRepository>();
            services.AddScoped<IConversationSegmentRepository, ConversationSegmentRepository>();
            services.AddScoped<ISegmentService, SegmentService>();
            services.AddScoped<IConversationSegmentService, ConversationSegmentService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // CONVERSATION LIST SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<IConversationListDescriptionRepository, ConversationListDescriptionRepository>();
            services.AddScoped<IConversationListRepository, ConversationListRepository>();
            services.AddScoped<IConversationListService, ConversationListService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // IMAGE SEARCH & ONNX SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            // Repositories
            services.AddScoped<IProductRepository, ProductRepository>();
            services.AddScoped<IRepository<ProductEmbedding>, ProductEmbeddingRepository>();

            // Services
            services.AddScoped<IProductService, ProductService>();
            services.AddSingleton<IEmbeddingService, OnnxEmbeddingService>();
            services.AddScoped<IVectorSearchService, QdrantVectorSearchService>();
            services.AddScoped<IXmlFeedService, XmlFeedService>();
            services.AddScoped<IProductIndexingService, ProductIndexingService>();
            services.AddScoped<IFeedSyncJobRepository, FeedSyncJobRepository>();
            services.AddScoped<IFeedSyncJobService, FeedSyncJobService>();

            // HttpClient for image download and XML feed
            services.AddHttpClient("ImageDownloader", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.DefaultRequestHeaders.Add("User-Agent", "AIMessage-ImageSearch/1.0");
            });

            services.AddHttpClient("XmlFeed", client =>
            {
                client.Timeout = TimeSpan.FromMinutes(5);
                client.DefaultRequestHeaders.Add("User-Agent", "AIMessage-FeedParser/1.0");
            });

            services.AddHttpClient("Trendyol", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.BaseAddress = new Uri("https://api.trendyol.com/sapigw/");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // SHORTCUT SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<IShortcutTypeRepository, ShortcutTypeRepository>();
            services.AddScoped<IShortcutRepository, ShortcutRepository>();
            services.AddScoped<IShortcutService, ShortcutService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // WEBHOOK SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<IWebhookService, WebhookService>();

            // ══════════════════════════════════════════════════════════════════════════════
            // PRESENCE (SIGNALR) SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddSingleton<IPresenceTracker, PresenceTracker>();

            // ══════════════════════════════════════════════════════════════════════════════
            // USER TYPE SERVICES
            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<IUserTypeRepository, UserTypeRepository>();
            services.AddScoped<IUserTypeService, UserTypeService>();

                        // ══════════════════════════════════════════════════════════════════════════════
                        // FILE UPLOAD SERVICES (Cloudinary / AWS S3)
                        // ══════════════════════════════════════════════════════════════════════════════

                        var fileStorageProvider = configuration.GetValue<int>("FileStorage:Provider");

                        if (fileStorageProvider == 3)
                        {
                            // Local Storage (IIS public klasör)
                            services.AddScoped<IFileUploadService, LocalFileUploadService>();
                        }
                        else if (fileStorageProvider == 2)
                        {
                            // AWS S3 (credentials DB'den okunur)
                            services.AddScoped<IFileUploadService, S3FileUploadService>();
                        }
                        else
                        {
                            // Cloudinary (credentials DB'den okunur)
                            services.AddScoped<IFileUploadService, FileUploadService>();
                        }

                            // ══════════════════════════════════════════════════════════════════════════════
                            // FILE STORAGE SETTINGS SERVICES
                            // ══════════════════════════════════════════════════════════════════════════════

                            services.AddScoped<ICloudinarySettingRepository, CloudinarySettingRepository>();
                            services.AddScoped<ICloudinarySettingService, CloudinarySettingService>();
                            services.AddScoped<IAwsS3SettingRepository, AwsS3SettingRepository>();
                            services.AddScoped<IAwsS3SettingService, AwsS3SettingService>();
                            services.AddScoped<IQdrantSettingRepository, QdrantSettingRepository>();
                            services.AddScoped<IQdrantSettingService, QdrantSettingService>();
                            services.AddScoped<IQdrantCollectionRepository, QdrantCollectionRepository>();
                            services.AddScoped<IQdrantCollectionService, QdrantCollectionService>();

                            // ══════════════════════════════════════════════════════════════════════════════
                            // SUBSCRIPTION MANAGEMENT SERVICES
                            // ══════════════════════════════════════════════════════════════════════════════

            services.AddScoped<IPlanRepository, PlanRepository>();
            services.AddScoped<IPlanService, Persistance.Concretes.Services.Subscription.PlanService>();
            services.AddScoped<IPlanValidationService, Persistance.Concretes.Services.Subscription.PlanValidationService>();
            services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
            services.AddScoped<ISubscriptionService, Persistance.Concretes.Services.Subscription.SubscriptionService>();
            services.AddScoped<ISubscriptionPaymentRepository, SubscriptionPaymentRepository>();
            services.AddScoped<ISubscriptionPaymentService, Persistance.Concretes.Services.Subscription.SubscriptionPaymentService>();
            services.AddScoped<ISubscriptionUsageRepository, SubscriptionUsageRepository>();
            services.AddScoped<ISubscriptionUsageService, Persistance.Concretes.Services.Subscription.SubscriptionUsageService>();
                    }
                }
            }
