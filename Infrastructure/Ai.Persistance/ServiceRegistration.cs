using System;
using System.Net.Http;
using Ai.Application.DTOs.Ai;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Repositories;
using Ai.Persistance.Concretes.Services;
using Ai.Persistance.Concretes.Services.AiChatServices;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;
using Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Ai.Persistance.Concretes.Services.AiChatServices.LiveVoice;
using Ai.Persistance.Concretes.Services.AiChatServices.Mail;
using Ai.Persistance.Concretes.Services.AiChatServices.Push;
using Ai.Persistance.Concretes.Services.AiChatServices.Validators;
using Ai.Persistance.Concretes.Services.Communication;
using Ai.Persistance.Concretes.Services.Reports;
using Application.Services;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ai.Persistance
{
    public static class ServiceRegistration
    {
        /// <summary>
        /// Sohbet (conversation/message) ve AI (asistan, model, sağlayıcı, chat akışı) repository ve servislerini DI'a kaydeder.
        /// AIMessageDbContext ve Repository&lt;T&gt; tabanı Persistance katmanından geldiği için
        /// <c>AddPersistanceServices</c> çağrısından sonra çağrılmalıdır.
        /// </summary>
        public static void AddAiServices(this IServiceCollection services, IConfiguration configuration)
        {
            // Sohbet ve mesajlar
            services.AddScoped<IConversationTypeRepository, ConversationTypeRepository>();
            services.AddScoped<IConversationTypeService, ConversationTypeService>();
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
            services.AddScoped<IConversationOrganizerService, ConversationOrganizerService>();
            // Müşteri kaydına bağlı AI sohbeti; kaydı tanıtan IAiChatSourceProvider'lar kendi uygulamalarının kaydındadır
            services.AddScoped<IAiChatSourceService, AiChatSourceService>();
            services.AddScoped<IConversationSegmentRepository, ConversationSegmentRepository>();
            services.AddScoped<IConversationListDescriptionRepository, ConversationListDescriptionRepository>();
            services.AddScoped<IConversationListRepository, ConversationListRepository>();
            services.AddScoped<IConversationListService, ConversationListService>();

            // AI mesaj kayıtları, model ve sağlayıcı tanımları
            services.AddScoped<IAiMessageRepository, AiMessageRepository>();
            services.AddScoped<IAiService, AiService>();
            services.AddScoped<IAiMessageService, AiMessageService>();
            services.AddScoped<IAiModelRepository, AiModelRepository>();
            services.AddScoped<IAiModelService, AiModelService>();
            services.AddScoped<IAiProviderRepository, AiProviderRepository>();
            services.AddScoped<IAiProviderService, AiProviderService>();
            services.AddScoped<IAiProviderSettingDefinitionRepository, AiProviderSettingDefinitionRepository>();
            services.AddScoped<IAiProviderSettingRepository, AiProviderSettingRepository>();
            services.AddScoped<IAiProviderSettingService, AiProviderSettingService>();
            services.AddScoped<IAiModelSettingDefinitionRepository, AiModelSettingDefinitionRepository>();
            services.AddScoped<IAiModelSettingRepository, AiModelSettingRepository>();
            services.AddScoped<IAiModelSettingService, AiModelSettingService>();
            services.AddScoped<IAiToolGapReasonRepository, AiToolGapReasonRepository>();
            services.AddScoped<IAiToolGapRepository, AiToolGapRepository>();
            services.AddScoped<IAiToolGapService, AiToolGapService>();
            services.AddScoped<IAiMemoryChatTool, AiMemoryChatTool>();
            services.AddScoped<NebimLastQueryReader>();
            services.AddScoped<INebimCustomQueryChatTool, NebimCustomQueryChatTool>();
            services.AddScoped<AiChatActionApproval>();
            services.AddScoped<IMarketplaceChangeChatTool, MarketplaceChangeChatTool>();
            services.AddScoped<IAppActionChatTool, AppActionChatTool>();
            services.AddScoped<AiChatExtensionLoader>();
            services.AddScoped<AiChatToolsetBuilder>();
            services.AddScoped<AiChatToolExecutor>();
            services.AddScoped<AiChatToolGapRecorder>();
            services.AddScoped<AiChatAnswerLoop>();
            services.AddScoped<IAiChatService, AiChatService>();
            services.AddScoped<IAiChatExportService, AiChatExportService>();
            services.AddScoped<IAiChatListReader, AiChatListReader>();

            // AI Sohbet'te soruya eklenen dosyalar
            services.AddScoped<IAiChatAttachmentRepository, AiChatAttachmentRepository>();
            services.AddScoped<IAiChatAttachmentService, AiChatAttachmentService>();
            services.AddScoped<AiChatFileStore>();
            services.AddScoped<AiChatFileContextBuilder>();
            services.AddScoped<AiChatFileTool>();
            // Dosyayı Claude'un kod ortamında düzenletme (edit_file)
            services.AddSingleton<AnthropicFileEditClient>();
            services.AddScoped<AiChatFileEditor>();
            services.AddScoped<AiChatFileEditTool>();

            // AI Sohbet'in özel raporları: hazırlama aracı, kaydetme, mail ve zamanlama
            services.AddScoped<IAiReportRepository, AiReportRepository>();
            services.AddScoped<IAiReportScheduleRepository, AiReportScheduleRepository>();
            services.AddScoped<IAiReportDeliveryRepository, AiReportDeliveryRepository>();
            services.AddScoped<IAiReportRunner, AiReportRunner>();
            services.AddScoped<IAiReportChatTool, AiReportChatTool>();
            services.AddScoped<IAiSavedReportChatTool, AiSavedReportChatTool>();
            services.AddScoped<IAiReportShortcutService, AiReportShortcutService>();
            services.AddScoped<AiReportAccess>();
            services.AddScoped<AiReportMessageReader>();
            services.AddScoped<AiReportPushNotifier>();
            services.AddScoped<AiReportMailer>();
            services.AddScoped<AiReportScheduleSender>();
            services.AddScoped<IAiReportService, AiReportService>();
            services.AddScoped<IAiReportMailService, AiReportMailService>();
            services.AddScoped<AiReportMailTargetResolver>();
            services.AddScoped<AiReportMailRecipientResolver>();
            services.AddScoped<IAiReportMailChatTool, AiReportMailChatTool>();
            services.AddScoped<IScheduledJob, AiReportMailJob>();

            // AI Sohbet'ten mail: cevabın altındaki "Mail ile gönder" ve sohbette AI'ya yazdırılan mail (send_mail)
            services.AddScoped<IAiChatMailRepository, AiChatMailRepository>();
            services.AddScoped<AiCompanyMailLimit>();
            services.AddScoped<AiChatMailer>();
            services.AddScoped<IAiChatMailService, AiChatMailService>();
            services.AddScoped<IAiChatMailChatTool, AiChatMailChatTool>();

            services.AddScoped<IAiAppModelSettingRepository, AiAppModelSettingRepository>();
            services.AddScoped<IAiAppModelService, AiAppModelService>();
            services.AddScoped<IAiAppAnswerSettingRepository, AiAppAnswerSettingRepository>();
            services.AddScoped<IAiAppAnswerSettingService, AiAppAnswerSettingService>();

            // Şirkete özel OpenAI anahtarı: proje / anahtar açma ve isteğin hangi anahtarla gideceği
            services.Configure<OpenAiAdminOptions>(configuration.GetSection(OpenAiAdminOptions.SectionName));
            services.AddHttpClient(OpenAiAdminClient.HttpClientName);
            services.AddSingleton<IOpenAiAdminClient, OpenAiAdminClient>();
            services.AddSingleton<CompanyAiKeyCipher>();
            services.AddScoped<ICompanyAiKeyRepository, CompanyAiKeyRepository>();
            services.AddScoped<ICompanyAiKeyRouter, CompanyAiKeyRouter>();
            services.AddScoped<ICompanyAiKeyService, CompanyAiKeyService>();

            // Şirketin Claude çalışma alanı: alan açma ve isteğin hangi alana yazılacağı
            services.Configure<AnthropicAdminOptions>(configuration.GetSection(AnthropicAdminOptions.SectionName));
            services.AddHttpClient(AnthropicAdminClient.HttpClientName);
            services.AddSingleton<IAnthropicAdminClient, AnthropicAdminClient>();
            services.AddScoped<ICompanyClaudeWorkspaceRepository, CompanyClaudeWorkspaceRepository>();
            services.AddScoped<ICompanyClaudeRouter, CompanyClaudeRouter>();
            services.AddScoped<ICompanyClaudeWorkspaceService, CompanyClaudeWorkspaceService>();

            // Ortak bilgi bankası (AI uygulamalarının bilgi ve talimatları)
            services.AddScoped<IKnowledgeBaseTypeRepository, KnowledgeBaseTypeRepository>();
            services.AddScoped<IKnowledgeBaseEntryRepository, KnowledgeBaseEntryRepository>();
            services.AddScoped<IKnowledgeBaseService, KnowledgeBaseService>();
            services.AddScoped<IKnowledgeBaseDraftService, KnowledgeBaseDraftService>();
            services.AddScoped<IAiMemoryService, AiMemoryService>();
            services.AddScoped<IKnowledgeBaseTypeService, KnowledgeBaseTypeService>();
            services.AddSingleton<IKnowledgeBaseCacheSignal, KnowledgeBaseCacheSignal>();
            services.AddScoped<IOpenAiClientService, OpenAiClientService>();
            services.AddScoped<INvidiaService, NvidiaService>();
            services.AddSingleton<IAnthropicChatClient, AnthropicChatClient>();
            // Ses kaydını yazıya dökme (sohbetteki sesli mesajlar)
            services.Configure<SpeechToTextOptions>(configuration.GetSection(SpeechToTextOptions.SectionName));
            services.AddScoped<ISpeechToTextService, OpenAiSpeechToTextService>();
            // AI Sohbet'te ses: canlı sesli sohbet (OpenAI Realtime, harcaması sunucudan izlenir) ve sesle yazma
            services.Configure<AiChatVoiceOptions>(configuration.GetSection(AiChatVoiceOptions.SectionName));
            services.AddScoped<IAiChatVoiceService, AiChatVoiceService>();
            services.AddScoped<IAiChatVoiceSettingRepository, AiChatVoiceSettingRepository>();
            services.AddScoped<IAiChatVoiceSettingService, AiChatVoiceSettingService>();
            services.AddScoped<OpenAiRealtimeClient>();
            services.AddSingleton<AiChatLiveVoiceMonitor>();
            services.AddSingleton<IAiChatLiveVoiceMonitor>(sp => sp.GetRequiredService<AiChatLiveVoiceMonitor>());
            services.AddHostedService(sp => sp.GetRequiredService<AiChatLiveVoiceMonitor>());
            // Görsel üretme (Web Sitesi AI Asistanı'nda ürünün müşteride nasıl duracağı)
            services.Configure<ImageGenerationOptions>(configuration.GetSection(ImageGenerationOptions.SectionName));
            services.AddScoped<IImageGenerationService, OpenAiImageGenerationService>();
            services.Configure<AiChatLlmOptions>(configuration.GetSection("AiChatLlm"));

            // AI chat yük yönetimi: eşzamanlılık limiti, konfigürasyon önbelleği ve LLM bağlantı havuzu
            services.Configure<AiChatProcessingOptions>(configuration.GetSection(AiChatProcessingOptions.SectionName));
            services.AddSingleton<IAiChatConcurrencyLimiter, AiChatConcurrencyLimiter>();
            services.AddSingleton<IAiChatRunTracker, AiChatRunTracker>();
            services.AddSingleton<ILlmHttpTransport, LlmHttpTransport>();
            services.AddScoped<IAiChatContextService, AiChatContextService>();
            services.AddHttpClient(LlmHttpTransport.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
                    EnableMultipleHttp2Connections = true
                });
            services.AddScoped<IChatHistoryService, ChatHistoryService>();
            services.AddScoped<IAiChatValidationService, AiChatValidationService>();
            services.AddSingleton<IAiChatQueueService, AiChatQueueService>();
            services.AddHostedService<AiChatBackgroundService>();

            // Telefon bildirimi: kullanıcının görmediği cevap
            services.AddScoped<IPushNotificationTypeProvider, AiChatPushNotificationTypeProvider>();
            services.AddScoped<IAiChatPushNotifier, AiChatPushNotifier>();
            services.AddSingleton<AiChatAnswerPushQueue>();
            services.AddSingleton<IAiChatAnswerPushQueue>(sp => sp.GetRequiredService<AiChatAnswerPushQueue>());
            services.AddHostedService<AiChatAnswerPushWorker>();

            services.AddScoped<IAiChatValidator, EscalateToHumanValidator>();
            services.AddScoped<IAiChatValidator, WorkHoursValidator>();

            // AI istek logları
            services.AddScoped<IAiRequestLogRepository, AiRequestLogRepository>();
            services.AddScoped<IAiRequestLogService, AiRequestLogService>();
            services.AddScoped<IAiAppUsageReportService, AiAppUsageReportService>();
            services.AddScoped<ICompanyReportSource, AiChatCompanyReportSource>();
        }
    }
}
