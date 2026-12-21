using Microsoft.EntityFrameworkCore;
using Domain.Entities;
using Application.Helpers;
using Ai.Domain.Entities;
using Extension.Domain.Entities;
using OrderTracking.Domain.Entities;

namespace Persistance.Context
{
    public class AIMessageDbContext : DbContext
    {
        public AIMessageDbContext(DbContextOptions<AIMessageDbContext> options) : base(options)
        {
        }
        public DbSet<City> Cities { get; set; }
        public DbSet<Country> Countries { get; set; }
        public DbSet<District> Districts { get; set; }
        public DbSet<Neighbourhood> Neighbourhoods { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<NotificationType> NotificationTypes { get; set; }
        public DbSet<NotificationUser> NotificationUsers { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<RoleUser> RoleUsers { get; set; }
        public DbSet<App> Applications { get; set; }
        public DbSet<AppUser> ApplicationUsers { get; set; }
        public DbSet<User> Users { get; set; }
         public DbSet<Menu> Menus { get; set; }
        public DbSet<RoleMenu> RoleMenus { get; set; }
        public DbSet<MailSetting> MailSettings { get; set; }
        public DbSet<BlockedIp> BlockedIps { get; set; }
        public DbSet<DeployAllowedIp> DeployAllowedIps { get; set; }
        public DbSet<DeployNotifyEmail> DeployNotifyEmails { get; set; }
        public DbSet<ReleaseNote> ReleaseNotes { get; set; }
        public DbSet<SiteReference> SiteReferences { get; set; }
        public DbSet<CannedAnswer> CannedAnswers { get; set; }
        public DbSet<MailTemplate> MailTemplates { get; set; }
        public DbSet<MailCampaign> MailCampaigns { get; set; }
        public DbSet<MailDelivery> MailDeliveries { get; set; }
        public DbSet<MailUnsubscribe> MailUnsubscribes { get; set; }
        public DbSet<ExchangeRate> ExchangeRates { get; set; }
        public DbSet<PushServerKey> PushServerKeys { get; set; }
        public DbSet<PushSubscription> PushSubscriptions { get; set; }
        public DbSet<PushNotificationType> PushNotificationTypes { get; set; }
        public DbSet<CompanyPushNotificationSetting> CompanyPushNotificationSettings { get; set; }
        public DbSet<PushNotificationLog> PushNotificationLogs { get; set; }
        public DbSet<NotificationSmsSetting> NotificationSmsSettings { get; set; }
        public DbSet<NotificationSmsDelivery> NotificationSmsDeliveries { get; set; }
        public DbSet<NotificationInboxItem> NotificationInboxItems { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<MessageReactionReason> MessageReactionReasons { get; set; }
        public DbSet<AiMessage> AiMessages { get; set; }
        public DbSet<AiModel> AiModels { get; set; }
        public DbSet<AiProvider> AiProviders { get; set; }
        public DbSet<AiProviderSettingDefinition> AiProviderSettingDefinitions { get; set; }
        public DbSet<AiProviderSetting> AiProviderSettings { get; set; }
        public DbSet<AiModelSettingDefinition> AiModelSettingDefinitions { get; set; }
        public DbSet<AiModelSetting> AiModelSettings { get; set; }
        public DbSet<AiToolGapReason> AiToolGapReasons { get; set; }
        public DbSet<AiToolGap> AiToolGaps { get; set; }
        public DbSet<AiAppModelSetting> AiAppModelSettings { get; set; }
        public DbSet<AiAppAnswerSetting> AiAppAnswerSettings { get; set; }
        public DbSet<AiChatVoiceSetting> AiChatVoiceSettings { get; set; }
        public DbSet<AiChatAttachment> AiChatAttachments { get; set; }
        public DbSet<CompanyAiKey> CompanyAiKeys { get; set; }
        public DbSet<CompanyClaudeWorkspace> CompanyClaudeWorkspaces { get; set; }
        public DbSet<AiReport> AiReports { get; set; }
        public DbSet<AiReportSchedule> AiReportSchedules { get; set; }
        public DbSet<AiReportDelivery> AiReportDeliveries { get; set; }
        public DbSet<AiChatMail> AiChatMails { get; set; }
        public DbSet<KnowledgeBaseType> KnowledgeBaseTypes { get; set; }
        public DbSet<KnowledgeBaseEntry> KnowledgeBaseEntries { get; set; }
        public DbSet<Conversation> Conversations { get; set; }
        public DbSet<ConversationType> ConversationTypes { get; set; }
        public DbSet<ConversationSection> ConversationSections { get; set; }
        public DbSet<ConversationUserState> ConversationUserStates { get; set; }
        public DbSet<AppLog> AppLogs { get; set; }
        public DbSet<Tag> Tags { get; set; }
        public DbSet<ConversationTag> ConversationTags { get; set; }
        public DbSet<ConversationNote> ConversationNotes { get; set; }

        // Order Management

        // Company
        public DbSet<Company> Companies { get; set; }
        public DbSet<CompanySetting> CompanySettings { get; set; }
        public DbSet<CompanySettingCategory> CompanySettingCategories { get; set; }
        public DbSet<CompanySettingDefinition> CompanySettingDefinitions { get; set; }
        public DbSet<NebimCustomQuery> NebimCustomQueries { get; set; }
        public DbSet<NebimProcedureSetup> NebimProcedureSetups { get; set; }

        // Segment
        public DbSet<Segment> Segments { get; set; }
        public DbSet<ConversationSegment> ConversationSegments { get; set; }

        // Conversation Lists
        public DbSet<ConversationListDescription> ConversationListDescriptions { get; set; }
        public DbSet<ConversationList> ConversationLists { get; set; }

        // Shortcuts
        public DbSet<ShortcutType> ShortcutTypes { get; set; }
        public DbSet<Shortcut> Shortcuts { get; set; }

        // User Types
        public DbSet<UserType> UserTypes { get; set; }

        // Extension Management
        public DbSet<ExtensionCategory> ExtensionCategories { get; set; }
        public DbSet<ExtensionDefinition> ExtensionDefinitions { get; set; }
        public DbSet<ExtensionType> ExtensionTypes { get; set; }
        public DbSet<ExtensionDefinitionType> ExtensionDefinitionTypes { get; set; }
        public DbSet<ExtensionSettingCategory> ExtensionSettingCategories { get; set; }
        public DbSet<ExtensionSettingDefinition> ExtensionSettingDefinitions { get; set; }
        public DbSet<BackgroundJobExtensionSetting> BackgroundJobExtensionSettings { get; set; }
        public DbSet<ExtensionFunctionTool> ExtensionFunctionTools { get; set; }
        public DbSet<ExtensionChatFeature> ExtensionChatFeatures { get; set; }
        public DbSet<CompanyExtensionToolPermission> CompanyExtensionToolPermissions { get; set; }
        public DbSet<CompanyExtension> CompanyExtensions { get; set; }
        public DbSet<CompanyExtensionWebhook> CompanyExtensionWebhooks { get; set; }
        public DbSet<CompanyExtensionWebhookOldPassword> CompanyExtensionWebhookOldPasswords { get; set; }
        public DbSet<ExtensionWebhookEvent> ExtensionWebhookEvents { get; set; }
        public DbSet<CompanyExtensionSetting> CompanyExtensionSettings { get; set; }

        // Subscription Management
        public DbSet<Plan> Plans { get; set; }
        public DbSet<PlanApp> PlanApps { get; set; }
        public DbSet<PayTrSetting> PayTrSettings { get; set; }
        public DbSet<SubscriptionCard> SubscriptionCards { get; set; }
        public DbSet<SubscriptionBankAccount> SubscriptionBankAccounts { get; set; }
        public DbSet<SubscriptionVoucher> SubscriptionVouchers { get; set; }
        public DbSet<AiCreditSetting> AiCreditSettings { get; set; }
        public DbSet<AiCreditWallet> AiCreditWallets { get; set; }
        public DbSet<AiCreditTransaction> AiCreditTransactions { get; set; }
        public DbSet<Subscription> Subscriptions { get; set; }
        public DbSet<SubscriptionPayment> SubscriptionPayments { get; set; }
        public DbSet<SubscriptionPaymentItem> SubscriptionPaymentItems { get; set; }
        public DbSet<SubscriptionUsage> SubscriptionUsages { get; set; }

        // AI Request Logs
        public DbSet<AiRequestLog> AiRequestLogs { get; set; }

        // Extension Request Logs
        public DbSet<ExtensionRequestLog> ExtensionRequestLogs { get; set; }
        public DbSet<CargoShipment> CargoShipments { get; set; }

        // Müşteri doğrulama kodları (SMS)
        public DbSet<VerificationCode> VerificationCodes { get; set; }

        // Müşteriye gönderilen sipariş bağlantıları (SMS doğrulamasız erişim)
        public DbSet<OrderTrackingLink> OrderTrackingLinks { get; set; }
        public DbSet<OrderTrackingUsageEvent> OrderTrackingUsageEvents { get; set; }

        // Background Jobs (zamanlanmış işlerin SQL'den yönetimi)
        public DbSet<BackgroundJob> BackgroundJobs { get; set; }
        public DbSet<BackgroundJobSettingDefinition> BackgroundJobSettingDefinitions { get; set; }
        public DbSet<BackgroundJobSetting> BackgroundJobSettings { get; set; }

        // Marketplace Questions
        public DbSet<MarketplaceQuestionStatus> MarketplaceQuestionStatuses { get; set; }
        public DbSet<MarketplaceQuestionStatusMapping> MarketplaceQuestionStatusMappings { get; set; }
        public DbSet<MarketplaceQuestion> MarketplaceQuestions { get; set; }
        public DbSet<MarketplaceQuestionAnswer> MarketplaceQuestionAnswers { get; set; }
        public DbSet<MarketplaceQuestionSyncState> MarketplaceQuestionSyncStates { get; set; }
        public DbSet<MarketplaceQuestionAiSetting> MarketplaceQuestionAiSettings { get; set; }
        public DbSet<MarketplaceQuestionAiChannelSetting> MarketplaceQuestionAiChannelSettings { get; set; }
        public DbSet<MarketplaceQuestionAiDraft> MarketplaceQuestionAiDrafts { get; set; }
        public DbSet<MarketplaceQuestionAiAttempt> MarketplaceQuestionAiAttempts { get; set; }
        public DbSet<MarketplaceQuestionAiModelMapping> MarketplaceQuestionAiModelMappings { get; set; }

        // Instagram doğrudan mesajları (Sohbetler'e Mesaj Merkezi adaptörüyle gelir)
        public DbSet<InstagramConversation> InstagramConversations { get; set; }
        public DbSet<InstagramMessage> InstagramMessages { get; set; }
        public DbSet<InstagramAppSetting> InstagramAppSettings { get; set; }

        // WhatsApp Business mesajları (Sohbetler'e Mesaj Merkezi adaptörüyle gelir)
        public DbSet<WhatsAppConversation> WhatsAppConversations { get; set; }
        public DbSet<WhatsAppMessage> WhatsAppMessages { get; set; }

        // Feed Sync Jobs

        // Register Invitations
        public DbSet<RegisterInvitation> RegisterInvitations { get; set; }

        // İki adımlı giriş kodları
        public DbSet<UserLoginCode> UserLoginCodes { get; set; }

        // Şifremi unuttum kodları
        public DbSet<UserPasswordResetCode> UserPasswordResetCodes { get; set; }

        // Kullanıcının geçerli oturumu (hesap aynı anda tek cihazda açık olur)
        public DbSet<UserSession> UserSessions { get; set; }

        // File Storage Settings
        public DbSet<CloudinarySetting> CloudinarySettings { get; set; }
        public DbSet<AwsS3Setting> AwsS3Settings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AppLog>().ToTable("AppLogs");
            modelBuilder.Entity<AppLog>().HasKey(l => l.Id);


            // IntegrationUser configuration

            // IntegrationProperty configuration

            modelBuilder.Entity<City>().ToTable("Cities");
            modelBuilder.Entity<Country>().ToTable("Countries");
            modelBuilder.Entity<District>().ToTable("Districts");

            // Notification configuration
            modelBuilder.Entity<Notification>(entity =>
            {
                entity.ToTable("Notifications", "dbo");
                entity.HasKey(n => n.Id);
                entity.Property(n => n.NotificationTypeId).IsRequired();
                entity.Property(n => n.Title).IsRequired();
                entity.Property(n => n.Message).IsRequired();
                entity.Property(n => n.IsBlocked).IsRequired();
                entity.Property(n => n.CreatedDate).IsRequired();
                entity.Property(n => n.UpdatedDate).IsRequired();
            });

            modelBuilder.Entity<NotificationType>().ToTable("NotificationTypes", "dbo");
            modelBuilder.Entity<Role>().ToTable("Roles");
            modelBuilder.Entity<RoleUser>().ToTable("RoleUsers");
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.Property(u => u.IsMailConfirmed).IsRequired();
                entity.Property(u => u.MailConfirmToken).HasMaxLength(50);
                entity.Property(u => u.PhotoUrl).HasMaxLength(500);
                entity.Property(u => u.PhoneNumber).HasMaxLength(20);
            });
            modelBuilder.Entity<UserLoginCode>(entity =>
            {
                entity.ToTable("UserLoginCodes");
                entity.Property(c => c.CodeHash).IsRequired().HasMaxLength(100);
                entity.HasIndex(c => new { c.UserId, c.CreatedDate }).HasDatabaseName("IX_UserLoginCodes_User_CreatedDate");
                entity.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<UserPasswordResetCode>(entity =>
            {
                entity.ToTable("UserPasswordResetCodes");
                entity.Property(c => c.CodeHash).IsRequired().HasMaxLength(100);
                entity.HasIndex(c => new { c.UserId, c.CreatedDate }).HasDatabaseName("IX_UserPasswordResetCodes_User_CreatedDate");
                entity.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            // Migrations/2026-12-15/AddUserSessions.sql (API açılırken yoksa kurulur)
            modelBuilder.Entity<UserSession>(entity =>
            {
                entity.ToTable("UserSessions");
                entity.HasKey(s => s.UserId);
                entity.HasOne<User>().WithOne().HasForeignKey<UserSession>(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<Menu>(entity =>
            {
                entity.ToTable("Menus");
                entity.Property(m => m.ColorCode).HasMaxLength(20);
                entity.Property(m => m.IsInvisible).IsRequired().HasDefaultValue(false);
                entity.Property(m => m.IsTitle).IsRequired().HasDefaultValue(false);
            });
            modelBuilder.Entity<RoleMenu>().ToTable("RoleMenus");
            modelBuilder.Entity<MailSetting>().ToTable("MailSettings");
            // Yayın koruma tabloları: Migrations/2026-12-11/AddDeploySecurity.sql (API açılırken yoksa kurulur)
            modelBuilder.Entity<BlockedIp>(entity =>
            {
                entity.ToTable("BlockedIps");
                entity.Property(b => b.IpAddress).IsRequired().HasMaxLength(45);
                entity.Property(b => b.Reason).HasMaxLength(500);
                entity.HasIndex(b => b.IpAddress).IsUnique();
            });
            modelBuilder.Entity<DeployAllowedIp>(entity =>
            {
                entity.ToTable("DeployAllowedIps");
                entity.Property(d => d.IpAddress).IsRequired().HasMaxLength(45);
                entity.Property(d => d.Description).HasMaxLength(200);
                entity.HasIndex(d => d.IpAddress).IsUnique();
            });
            modelBuilder.Entity<DeployNotifyEmail>(entity =>
            {
                entity.ToTable("DeployNotifyEmails");
                entity.Property(d => d.Email).IsRequired().HasMaxLength(256);
                entity.Property(d => d.Description).HasMaxLength(200);
                entity.HasIndex(d => d.Email).IsUnique();
            });
            // Tablo: Migrations/2026-12-11/AddReleaseNotes.sql (API açılırken yoksa kurulur)
            modelBuilder.Entity<ReleaseNote>(entity =>
            {
                entity.ToTable("ReleaseNotes");
                entity.Property(r => r.Target).IsRequired().HasMaxLength(10);
                entity.Property(r => r.Version).IsRequired().HasMaxLength(30);
                entity.Property(r => r.Content).IsRequired();
                entity.HasIndex(r => new { r.Target, r.Version }).IsUnique();
            });
            // Tablo: Migrations/2026-12-12/AddSiteReferences.sql, iş ortakları: Migrations/2026-12-17/AddSiteReferencePartners.sql
            modelBuilder.Entity<SiteReference>(entity =>
            {
                entity.ToTable("SiteReferences");
                entity.Property(r => r.Kind).IsRequired().HasMaxLength(20);
                entity.Property(r => r.Name).IsRequired().HasMaxLength(100);
                entity.Property(r => r.PartnerTitle).HasMaxLength(60);
                entity.Property(r => r.PartnerTitleEn).HasMaxLength(60);
                entity.Property(r => r.SiteUrl).HasMaxLength(500);
                entity.Property(r => r.LogoUrl).HasMaxLength(500);
                entity.HasIndex(r => new { r.Kind, r.Name }).IsUnique();
            });
            // Tablo: Migrations/2026-12-14/AddCannedAnswers.sql
            modelBuilder.Entity<CannedAnswer>(entity =>
            {
                entity.ToTable("CannedAnswers");
                entity.Property(c => c.AppCode).IsRequired().HasMaxLength(50);
                entity.Property(c => c.Title).IsRequired().HasMaxLength(100);
                entity.Property(c => c.ShortCode).IsRequired().HasMaxLength(30);
                entity.Property(c => c.Content).IsRequired().HasMaxLength(2000);
                entity.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(c => new { c.CompanyId, c.AppCode, c.ShortCode }).IsUnique();
            });
            // Tablolar: Migrations/2026-12-13/AddCustomerMails.sql
            modelBuilder.Entity<MailTemplate>().ToTable("MailTemplates");
            modelBuilder.Entity<MailCampaign>(entity =>
            {
                entity.ToTable("MailCampaigns");
                // Gönderim servisi ile panel aynı anda durum değiştirirse ikincisi reddedilir
                entity.Property(c => c.Status).IsConcurrencyToken();
            });
            modelBuilder.Entity<MailDelivery>(entity =>
            {
                entity.ToTable("MailDeliveries");
                entity.HasOne(d => d.Campaign).WithMany().HasForeignKey(d => d.CampaignId);
                entity.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId);
            });
            modelBuilder.Entity<MailUnsubscribe>(entity =>
            {
                entity.ToTable("MailUnsubscribes");
                entity.HasKey(u => u.Email);
            });
            // Tablo: Migrations/Ai/2026-12-11/AddAiLocalCost.sql (API açılırken yoksa kurulur)
            modelBuilder.Entity<ExchangeRate>(entity =>
            {
                entity.ToTable("ExchangeRates");
                entity.Property(r => r.Source).IsRequired().HasMaxLength(20);
                entity.Property(r => r.CurrencyCode).IsRequired().HasMaxLength(3);
                entity.Property(r => r.LocalCurrencyCode).IsRequired().HasMaxLength(10);
                entity.Property(r => r.RateDate).HasColumnType("date");
                entity.Property(r => r.BulletinNo).HasMaxLength(30);
                entity.Property(r => r.ForexBuying).HasPrecision(18, 6);
                entity.Property(r => r.ForexSelling).HasPrecision(18, 6);
                entity.Property(r => r.BanknoteBuying).HasPrecision(18, 6);
                entity.Property(r => r.BanknoteSelling).HasPrecision(18, 6);
                entity.HasIndex(r => new { r.Source, r.CurrencyCode, r.LocalCurrencyCode, r.RateDate }).IsUnique();
            });

            // Telefon bildirimleri (Web Push): Migrations/2026-12-12/AddPushNotifications.sql
            modelBuilder.Entity<PushServerKey>(entity =>
            {
                entity.ToTable("PushServerKeys");
                entity.Property(k => k.PublicKey).IsRequired().HasMaxLength(200);
                entity.Property(k => k.PrivateKey).IsRequired().HasMaxLength(200);
            });

            modelBuilder.Entity<PushSubscription>(entity =>
            {
                entity.ToTable("PushSubscriptions");
                entity.Property(s => s.Endpoint).IsRequired().HasMaxLength(WebPushPolicy.EndpointMaxLength);
                entity.Property(s => s.EndpointHash).IsRequired().HasMaxLength(64).IsFixedLength().IsUnicode(false);
                entity.Property(s => s.P256dh).IsRequired().HasMaxLength(200);
                entity.Property(s => s.Auth).IsRequired().HasMaxLength(100);
                entity.HasIndex(s => s.EndpointHash).IsUnique().HasDatabaseName("UX_PushSubscriptions_EndpointHash");
                entity.HasIndex(s => s.UserId).HasDatabaseName("IX_PushSubscriptions_UserId");
                entity.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PushNotificationType>(entity =>
            {
                entity.ToTable("PushNotificationTypes");
                entity.Property(t => t.Code).IsRequired().HasMaxLength(100);
                entity.Property(t => t.AppCode).IsRequired().HasMaxLength(50);
                entity.Property(t => t.Name).IsRequired().HasMaxLength(150);
                entity.Property(t => t.Description).HasMaxLength(500);
                entity.Property(t => t.MenuUrl).IsRequired().HasMaxLength(200);
                entity.Property(t => t.ParameterLabel).HasMaxLength(150);
                entity.Property(t => t.ParameterDescription).HasMaxLength(500);
                entity.Property(t => t.ParameterDataType).HasMaxLength(10);
                entity.HasIndex(t => t.Code).IsUnique().HasDatabaseName("UX_PushNotificationTypes_Code");
            });

            modelBuilder.Entity<CompanyPushNotificationSetting>(entity =>
            {
                entity.ToTable("CompanyPushNotificationSettings");
                entity.HasIndex(s => new { s.CompanyId, s.TypeId }).IsUnique().HasDatabaseName("UX_CompanyPushNotificationSettings_Company_Type");
                entity.HasOne(s => s.Type).WithMany(t => t.CompanySettings).HasForeignKey(s => s.TypeId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<Company>().WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PushNotificationLog>(entity =>
            {
                entity.ToTable("PushNotificationLogs");
                entity.Property(l => l.TypeCode).IsRequired().HasMaxLength(100);
                entity.Property(l => l.ReferenceKey).HasMaxLength(200);
                entity.Property(l => l.Title).IsRequired().HasMaxLength(120);
                entity.HasIndex(l => new { l.CompanyId, l.TypeCode, l.ReferenceKey }).HasDatabaseName("IX_PushNotificationLogs_Company_Type_Reference");
                entity.HasOne<Company>().WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<NotificationSmsSetting>(entity =>
            {
                entity.ToTable("NotificationSmsSettings");
                entity.Property(s => s.AppCode).IsRequired().HasMaxLength(50);
                entity.HasIndex(s => new { s.CompanyId, s.AppCode }).IsUnique().HasDatabaseName("UX_NotificationSmsSettings_Company_App");
                entity.HasOne<Company>().WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<NotificationSmsDelivery>(entity =>
            {
                entity.ToTable("NotificationSmsDeliveries");
                entity.Property(d => d.AppCode).IsRequired().HasMaxLength(50);
                entity.Property(d => d.TypeCode).IsRequired().HasMaxLength(100);
                entity.Property(d => d.ProviderCode).HasMaxLength(50);
                entity.Property(d => d.ErrorMessage).HasMaxLength(300);
                entity.HasIndex(d => new { d.CompanyId, d.CreatedDate }).HasDatabaseName("IX_NotificationSmsDeliveries_Company_Created");
                entity.HasOne<Company>().WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<NotificationInboxItem>(entity =>
            {
                entity.ToTable("NotificationInboxItems");
                entity.Property(n => n.Title).IsRequired().HasMaxLength(WebPushPolicy.TitleMaxLength);
                entity.Property(n => n.Body).HasMaxLength(WebPushPolicy.BodyMaxLength);
                entity.Property(n => n.Url).IsRequired().HasMaxLength(500);
                entity.Property(n => n.Tag).HasMaxLength(200);
                entity.HasIndex(n => new { n.UserId, n.CreatedDate }).HasDatabaseName("IX_NotificationInboxItems_User_Created");
                entity.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Message>().ToTable("Messages");
            modelBuilder.Entity<AiMessage>().ToTable("AiMessages");
            modelBuilder.Entity<AiModel>().ToTable("AiModels");
            modelBuilder.Entity<AiProvider>().ToTable("AiProviders");
            modelBuilder.Entity<AiProviderSetting>().ToTable("AiProviderSettings");

            // Customer configuration

                        // Conversation configuration
                                    modelBuilder.Entity<Conversation>(entity =>
                                    {
                                        entity.ToTable("Conversations");
                                        entity.HasKey(c => c.Id);

                                        entity.Property(c => c.ConversationTypeId).IsRequired();
                                        entity.Property(c => c.LastMessageDate);
                                        entity.Property(c => c.IsFavorite).IsRequired();
                                        entity.Property(c => c.IsBlocked).IsRequired();
                                        entity.Property(c => c.IsArchived).IsRequired();
                                        entity.Property(c => c.IsLocked).IsRequired();
                            entity.Property(c => c.IsEscalateToHuman).IsRequired();
                            entity.Property(c => c.IsTest).IsRequired().HasDefaultValue(false);
                            entity.Property(c => c.TotalUsedTokens).IsRequired().HasDefaultValue(0);
                            entity.Property(c => c.TotalPromptTokens).IsRequired().HasDefaultValue(0);
                            entity.Property(c => c.TotalCompletionTokens).IsRequired().HasDefaultValue(0);
                                        entity.Property(c => c.CreatedDate).IsRequired();
                                        entity.Property(c => c.UpdatedDate).IsRequired();

                                        entity.HasOne(c => c.LastMessage)
                                            .WithMany()
                                            .HasForeignKey(c => c.LastMessageId)
                                            .OnDelete(DeleteBehavior.SetNull);

                                        entity.HasOne(c => c.Company)
                                            .WithMany()
                                            .HasForeignKey(c => c.CompanyId)
                                            .OnDelete(DeleteBehavior.Restrict);

                                        entity.HasOne(c => c.ConversationType)
                                            .WithMany(ct => ct.Conversations)
                                            .HasForeignKey(c => c.ConversationTypeId)
                                            .OnDelete(DeleteBehavior.Restrict);

                                        entity.HasIndex(c => c.CompanyId)
                                            .HasDatabaseName("idx_Conversations_CompanyId");

                                        entity.HasIndex(c => c.LastMessageDate)
                                            .HasDatabaseName("idx_Conversations_LastMessageDate");

                                        entity.HasIndex(c => c.IsFavorite)
                                            .HasDatabaseName("idx_Conversations_IsFavorite");

                                        entity.HasIndex(c => c.LastMessageId)
                                            .HasDatabaseName("idx_Conversations_LastMessageId");

                                        entity.HasIndex(c => c.ConversationTypeId)
                                            .HasDatabaseName("idx_Conversations_ConversationTypeId");

                                        entity.Property(c => c.Title).HasMaxLength(100);

                                        // Başka bir ekrandaki müşteri kaydına bağlı AI sohbeti: kayıt başına tek
                                        entity.Property(c => c.SourceAppCode).HasMaxLength(50);
                                        entity.HasIndex(c => new { c.CompanyId, c.SourceAppCode, c.SourceRecordId })
                                            .IsUnique()
                                            .HasFilter("[SourceRecordId] IS NOT NULL")
                                            .HasDatabaseName("UQ_Conversations_Source");
                                    });

            // AI Sohbet listesinin kişiye özel düzeni: bölümler, sabitleme
            modelBuilder.Entity<ConversationSection>(entity =>
            {
                entity.ToTable("ConversationSections");
                entity.HasKey(s => s.Id);
                entity.Property(s => s.Name).IsRequired().HasMaxLength(50);
                entity.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
                entity.HasIndex(s => new { s.UserId, s.Name }).IsUnique().HasDatabaseName("UQ_ConversationSections_User_Name");
            });
            modelBuilder.Entity<ConversationUserState>(entity =>
            {
                entity.ToTable("ConversationUserStates");
                entity.HasKey(s => new { s.UserId, s.ConversationId });
                entity.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<Conversation>().WithMany().HasForeignKey(s => s.ConversationId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<ConversationSection>().WithMany().HasForeignKey(s => s.SectionId).OnDelete(DeleteBehavior.Restrict);
            });

            // IntegrationType configuration

            // Integration configuration

            // IntegrationConnectionType configuration

            // IntegrationConnection configuration

            // UserIntegrationUserSocialMediaAccount configuration

            // CustomerType configuration

            // ContactType configuration

            // AddressType configuration

            // CustomerDescription configuration

            // CustomerAddress configuration

            // CustomerContact configuration

            // Tag configuration
            modelBuilder.Entity<Tag>(entity =>
            {
                entity.ToTable("Tags");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.UserId).IsRequired();
                entity.Property(x => x.CompanyId).IsRequired();
                entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
                entity.Property(x => x.ColorCode).HasMaxLength(20);
                entity.Property(x => x.IsBlocked).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.CompanyId, x.Name })
                    .IsUnique()
                    .HasDatabaseName("UQ_Tags_CompanyId_Name");

                entity.HasIndex(x => x.UserId)
                    .HasDatabaseName("idx_Tags_UserId");

                entity.HasIndex(x => x.CompanyId)
                    .HasDatabaseName("idx_Tags_CompanyId");
            });

            // ConversationTag configuration
            modelBuilder.Entity<ConversationTag>(entity =>
            {
                entity.ToTable("ConversationTags");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.ConversationId).IsRequired();
                entity.Property(x => x.TagId).IsRequired();
                entity.Property(x => x.CompanyId).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();

                entity.HasOne(x => x.Conversation)
                    .WithMany()
                    .HasForeignKey(x => x.ConversationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Tag)
                    .WithMany(t => t.ConversationTags)
                    .HasForeignKey(x => x.TagId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.ConversationId, x.TagId })
                    .IsUnique()
                    .HasDatabaseName("UQ_ConversationTags_ConversationId_TagId");

                entity.HasIndex(x => x.ConversationId)
                    .HasDatabaseName("idx_ConversationTags_ConversationId");

                entity.HasIndex(x => x.TagId)
                    .HasDatabaseName("idx_ConversationTags_TagId");

                entity.HasIndex(x => x.CompanyId)
                    .HasDatabaseName("idx_ConversationTags_CompanyId");
            });

            // ConversationNote configuration
            modelBuilder.Entity<ConversationNote>(entity =>
            {
                entity.ToTable("ConversationNotes");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.ConversationId).IsRequired();
                entity.Property(x => x.UserId).IsRequired();
                entity.Property(x => x.CompanyId).IsRequired();
                entity.Property(x => x.NoteText).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasOne(x => x.Conversation)
                    .WithMany()
                    .HasForeignKey(x => x.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.ConversationId)
                    .HasDatabaseName("idx_ConversationNotes_ConversationId");

                entity.HasIndex(x => x.UserId)
                    .HasDatabaseName("idx_ConversationNotes_UserId");

                entity.HasIndex(x => x.CompanyId)
                    .HasDatabaseName("idx_ConversationNotes_CompanyId");
            });

            // IntegrationUser relationships


             // SocialMediaAccount -> User

            // MessageReactionReason configuration
            modelBuilder.Entity<MessageReactionReason>(entity =>
            {
                entity.ToTable("MessageReactionReasons");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.MessageId).IsRequired();
                entity.Property(x => x.UserId).IsRequired();
                entity.Property(x => x.IsLiked).IsRequired();
                entity.Property(x => x.Reason).IsRequired().HasMaxLength(500);
                entity.Property(x => x.Description).HasMaxLength(2000);

                entity.HasOne(x => x.Message)
                    .WithMany()
                    .HasForeignKey(x => x.MessageId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.MessageId)
                    .HasDatabaseName("idx_MessageReactionReasons_MessageId");
                entity.HasIndex(x => x.UserId)
                    .HasDatabaseName("idx_MessageReactionReasons_UserId");
            });

            // UserSocialMediaAccountProperty -> UserSocialMediaAccount
// Message configuration
            modelBuilder.Entity<Message>(entity =>
            {
                entity.ToTable("Messages");
                entity.HasKey(m => m.Id);

                entity.Property(m => m.MessageContent).HasColumnName("Message");
                entity.Property(m => m.FileType).HasMaxLength(255);
                entity.Property(m => m.RenderPayloadJson).HasMaxLength(int.MaxValue);
                entity.Property(m => m.Source).HasMaxLength(255);
                entity.Property(m => m.IsRead).IsRequired();
                entity.Property(m => m.IsLiked)
                    .HasColumnType("bit");
                entity.Property(m => m.CreatedDate).IsRequired();
                entity.Property(m => m.UpdatedDate).IsRequired();

                entity.HasOne(m => m.Conversation)
                    .WithMany(c => c.Messages)
                    .HasForeignKey(m => m.ConversationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(m => m.CreatedUser)
                    .WithMany()
                    .HasForeignKey(m => m.CreatedUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(m => m.ConversationId)
                    .HasDatabaseName("idx_Messages_ConversationId");
            });

            // AiModel configuration
            modelBuilder.Entity<AiModel>(entity =>
            {
                entity.ToTable("AiModels");
                entity.HasKey(m => m.Id);

                entity.Property(m => m.AiProviderId).IsRequired();
                entity.Property(m => m.PriorityOrder).IsRequired().HasDefaultValue(0);
                entity.Property(m => m.Name).IsRequired().HasMaxLength(100);
                entity.Property(m => m.ModelCode).IsRequired().HasMaxLength(64);
                entity.Property(m => m.ContextWindow);
                entity.Property(m => m.IsBlocked).IsRequired();
                entity.Property(m => m.CreatedDate).IsRequired();
                entity.Property(m => m.UpdatedDate).IsRequired();

                entity.HasIndex(m => m.ModelCode).IsUnique().HasDatabaseName("UQ_AiModels_ModelCode");
                entity.HasIndex(m => new { m.AiProviderId, m.PriorityOrder })
                    .HasDatabaseName("IX_AiModels_AiProviderId_PriorityOrder");

                entity.HasOne(m => m.AiProvider)
                    .WithMany(p => p.AiModels)
                    .HasForeignKey(m => m.AiProviderId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // AiProvider configuration
            modelBuilder.Entity<AiProvider>(entity =>
            {
                entity.ToTable("AiProviders");
                entity.HasKey(p => p.Id);

                entity.Property(p => p.FirmDescription).IsRequired().HasMaxLength(500);
                entity.Property(p => p.PhotoUrl).HasMaxLength(500);
                entity.Property(p => p.IsBlocked).IsRequired();
                entity.Property(p => p.CreatedDate).IsRequired();
                entity.Property(p => p.UpdatedDate).IsRequired();
            });

            // Ayar tanımları sahiplerinden (sağlayıcı/model) cascade silinir; değerler tanımdan cascade silinir.
            // Değerlerin sahip FK'sı NoAction'dır: aynı tabloya ikinci cascade yolu SQL Server'da açılamaz.
            modelBuilder.Entity<AiProviderSettingDefinition>(entity =>
            {
                entity.ToTable("AiProviderSettingDefinitions");
                entity.HasKey(d => d.Id);

                entity.Property(d => d.AiProviderId).IsRequired();
                entity.Property(d => d.Key).IsRequired().HasMaxLength(120);
                entity.Property(d => d.DisplayName).IsRequired().HasMaxLength(150);
                entity.Property(d => d.InputType).IsRequired().HasMaxLength(40);
                entity.Property(d => d.IsRequired).IsRequired().HasDefaultValue(false);
                entity.Property(d => d.Placeholder).HasMaxLength(300);
                entity.Property(d => d.DefaultValue).HasMaxLength(1000);
                entity.Property(d => d.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(d => d.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(d => d.CreatedDate).IsRequired();
                entity.Property(d => d.UpdatedDate).IsRequired();

                entity.HasOne(d => d.AiProvider)
                    .WithMany(p => p.AiProviderSettingDefinitions)
                    .HasForeignKey(d => d.AiProviderId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(d => new { d.AiProviderId, d.Key })
                    .IsUnique()
                    .HasDatabaseName("UQ_AiProviderSettingDefinitions_AiProviderId_Key");
            });

            modelBuilder.Entity<AiProviderSetting>(entity =>
            {
                entity.ToTable("AiProviderSettings");
                entity.HasKey(s => s.Id);

                entity.Property(s => s.AiProviderId).IsRequired();
                entity.Property(s => s.AiProviderSettingDefinitionId).IsRequired();
                entity.Property(s => s.Value).IsRequired().HasMaxLength(4000);
                entity.Property(s => s.CreatedDate).IsRequired();
                entity.Property(s => s.UpdatedDate).IsRequired();

                entity.HasOne(s => s.AiProvider)
                    .WithMany(p => p.AiProviderSettings)
                    .HasForeignKey(s => s.AiProviderId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(s => s.AiProviderSettingDefinition)
                    .WithMany(d => d.AiProviderSettings)
                    .HasForeignKey(s => s.AiProviderSettingDefinitionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(s => new { s.AiProviderId, s.AiProviderSettingDefinitionId })
                    .IsUnique()
                    .HasDatabaseName("UQ_AiProviderSettings_AiProviderId_DefinitionId");
            });

            modelBuilder.Entity<AiModelSettingDefinition>(entity =>
            {
                entity.ToTable("AiModelSettingDefinitions");
                entity.HasKey(d => d.Id);

                entity.Property(d => d.AiModelId).IsRequired();
                entity.Property(d => d.Key).IsRequired().HasMaxLength(120);
                entity.Property(d => d.DisplayName).IsRequired().HasMaxLength(150);
                entity.Property(d => d.InputType).IsRequired().HasMaxLength(40);
                entity.Property(d => d.IsRequired).IsRequired().HasDefaultValue(false);
                entity.Property(d => d.Placeholder).HasMaxLength(300);
                entity.Property(d => d.DefaultValue).HasMaxLength(1000);
                entity.Property(d => d.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(d => d.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(d => d.CreatedDate).IsRequired();
                entity.Property(d => d.UpdatedDate).IsRequired();

                entity.HasOne(d => d.AiModel)
                    .WithMany(m => m.AiModelSettingDefinitions)
                    .HasForeignKey(d => d.AiModelId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(d => new { d.AiModelId, d.Key })
                    .IsUnique()
                    .HasDatabaseName("UQ_AiModelSettingDefinitions_AiModelId_Key");
            });

            modelBuilder.Entity<AiModelSetting>(entity =>
            {
                entity.ToTable("AiModelSettings");
                entity.HasKey(s => s.Id);

                entity.Property(s => s.AiModelId).IsRequired();
                entity.Property(s => s.AiModelSettingDefinitionId).IsRequired();
                entity.Property(s => s.Value).IsRequired().HasMaxLength(4000);
                entity.Property(s => s.CreatedDate).IsRequired();
                entity.Property(s => s.UpdatedDate).IsRequired();

                entity.HasOne(s => s.AiModel)
                    .WithMany(m => m.AiModelSettings)
                    .HasForeignKey(s => s.AiModelId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(s => s.AiModelSettingDefinition)
                    .WithMany(d => d.AiModelSettings)
                    .HasForeignKey(s => s.AiModelSettingDefinitionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(s => new { s.AiModelId, s.AiModelSettingDefinitionId })
                    .IsUnique()
                    .HasDatabaseName("UQ_AiModelSettings_AiModelId_DefinitionId");
            });

            // AiMessage configuration
            modelBuilder.Entity<AiMessage>(entity =>
            {
                entity.ToTable("AiMessages");
                entity.HasKey(m => m.Id);

                entity.Property(m => m.MessageId);
                entity.Property(m => m.AssistantId);
                entity.Property(m => m.ConversationId).IsRequired();
                entity.Property(m => m.Role).IsRequired().HasMaxLength(50);
                entity.Property(m => m.MessageText).HasMaxLength(int.MaxValue);
                entity.Property(m => m.ToolName).HasMaxLength(int.MaxValue);
                entity.Property(m => m.ToolArgs).HasMaxLength(int.MaxValue);
                entity.Property(m => m.ResponseId).HasMaxLength(255);
                entity.Property(m => m.InputTokens);
                entity.Property(m => m.OutputTokens);
                entity.Property(m => m.TotalTokens);
                entity.Property(m => m.CostUsd).HasPrecision(10, 6);
                entity.Property(m => m.Source).HasMaxLength(255);
                entity.Property(m => m.CreatedDate).IsRequired();
                entity.Property(m => m.UpdatedDate).IsRequired();

                // AiMessage -> Message (nullable FK)
                entity.HasOne(m => m.Message)
                    .WithMany()
                    .HasForeignKey(m => m.MessageId)
                    .OnDelete(DeleteBehavior.SetNull);

                // AiMessage -> Conversation
                entity.HasOne(m => m.Conversation)
                    .WithMany()
                    .HasForeignKey(m => m.ConversationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(m => m.MessageId)
                    .HasDatabaseName("idx_AiMessages_MessageId");

                entity.HasIndex(m => m.ConversationId)
                    .HasDatabaseName("idx_AiMessages_ConversationId");
            });

            // Conversation -> Customer (legacy, removed)

            // City -> Country
            modelBuilder.Entity<City>()
                .HasOne(c => c.Country)
                .WithMany(co => co.Cities)
                .HasForeignKey(c => c.CountryId)
                .OnDelete(DeleteBehavior.Restrict);

            // District -> City
            modelBuilder.Entity<District>()
                .HasOne(d => d.City)
                .WithMany(c => c.Districts)
                .HasForeignKey(d => d.CityId)
                .OnDelete(DeleteBehavior.Restrict);

            // ItemDescription -> Item

            // ItemPrice -> Item

            // ItemPrice -> ItemPriceType

            // ItemPrice.Price precision

            // Notification -> NotificationType relationship
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.NotificationType)
                .WithMany(nt => nt.Notifications)
                .HasForeignKey(n => n.NotificationTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            // NotificationUser relationships
            modelBuilder.Entity<NotificationUser>(entity =>
            {
                entity.ToTable("NotificationUsers", "dbo");
                entity.HasKey(nu => nu.Id);

                entity.Property(nu => nu.NotificationId).IsRequired();
                entity.Property(nu => nu.UserId).IsRequired();
                entity.Property(nu => nu.IsRead).IsRequired();
                entity.Property(nu => nu.IsBlocked).IsRequired();

                entity.HasOne(nu => nu.Notification)
                    .WithMany(n => n.NotificationUsers)
                    .HasForeignKey(nu => nu.NotificationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(nu => nu.User)
                    .WithMany(u => u.NotificationUsers)
                    .HasForeignKey(nu => nu.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Menu self-join (Parent -> Children)
            modelBuilder.Entity<Menu>()
                .HasOne(m => m.Parent)
                .WithMany(m => m.Children)
                .HasForeignKey(m => m.ParentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Menu>()
                .Property(m => m.Name)
                .HasMaxLength(100)
                .IsRequired();

            modelBuilder.Entity<Menu>()
                .Property(m => m.Description)
                .HasMaxLength(500);

            modelBuilder.Entity<Menu>()
                .Property(m => m.Url)
                .HasMaxLength(250);

            modelBuilder.Entity<Menu>()
                .Property(m => m.Icon)
                .HasMaxLength(100);

            // RoleMenu relationships
            modelBuilder.Entity<RoleMenu>()
                .HasOne(rm => rm.Role)
                .WithMany(r => r.RoleMenus)
                .HasForeignKey(rm => rm.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RoleMenu>()
                .HasOne(rm => rm.Menu)
                .WithMany(m => m.RoleMenus)
                .HasForeignKey(rm => rm.MenuId)
                .OnDelete(DeleteBehavior.Restrict);

            // RoleUser relationships
            modelBuilder.Entity<RoleUser>()
                .HasOne(ru => ru.Role)
                .WithMany(r => r.RoleUsers)
                .HasForeignKey(ru => ru.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RoleUser>()
                .HasOne(ru => ru.User)
                .WithMany(u => u.RoleUsers)
                .HasForeignKey(ru => ru.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Application / ApplicationUser
            modelBuilder.Entity<App>(entity =>
            {
                entity.ToTable("Applications");
                entity.Property(a => a.Code).HasMaxLength(50).IsRequired();
                entity.Property(a => a.Name).HasMaxLength(100).IsRequired();
                entity.Property(a => a.Description).HasMaxLength(500);
                entity.HasIndex(a => a.Code).IsUnique();
            });

            modelBuilder.Entity<AppUser>(entity =>
            {
                entity.ToTable("ApplicationUsers");
                entity.HasIndex(au => new { au.ApplicationId, au.UserId }).IsUnique();
                entity.HasOne(au => au.Application)
                    .WithMany(a => a.AppUsers)
                    .HasForeignKey(au => au.ApplicationId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(au => au.User)
                    .WithMany()
                    .HasForeignKey(au => au.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // PRODUCT & PRODUCT EMBEDDING CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════



            // ══════════════════════════════════════════════════════════════════════════════
            // ORDER MANAGEMENT CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════







            // ══════════════════════════════════════════════════════════════════════════════
            // COMPANY CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<Company>(entity =>
            {
                entity.ToTable("Companies");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Name).IsRequired().HasMaxLength(250);
                entity.Property(e => e.TaxNumber).HasMaxLength(50);
                entity.Property(e => e.TaxOffice).HasMaxLength(150);
                entity.Property(e => e.TradeRegisterNo).HasMaxLength(100);
                entity.Property(e => e.MersisNo).HasMaxLength(100);
                entity.Property(e => e.Phone).HasMaxLength(20);
                entity.Property(e => e.Email).HasMaxLength(100);
                entity.Property(e => e.Website).HasMaxLength(250);
                entity.Property(e => e.LogoUrl).HasMaxLength(500);
                entity.Property(e => e.Address).HasMaxLength(500);
                entity.Property(e => e.PostalCode).HasMaxLength(20);
                entity.Property(e => e.LoginFlowCode).HasMaxLength(50);
                entity.Property(e => e.Country).HasMaxLength(100);
                entity.Property(e => e.City).HasMaxLength(100);
                entity.Property(e => e.District).HasMaxLength(100);

                entity.HasIndex(e => e.Name).HasDatabaseName("idx_Companies_Name");
                entity.HasIndex(e => e.TaxNumber).HasDatabaseName("idx_Companies_TaxNumber");
            });

            // ==============================================================================
            // COMPANY SETTING CONFIGURATION
            // ==============================================================================

            modelBuilder.Entity<CompanySettingCategory>(entity =>
            {
                entity.ToTable("CompanySettingCategories");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanySettingCategories_Code");
            });

            modelBuilder.Entity<CompanySettingDefinition>(entity =>
            {
                entity.ToTable("CompanySettingDefinitions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Key).IsRequired().HasMaxLength(120);
                entity.Property(e => e.CategoryCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.DisplayName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.DataType).IsRequired().HasMaxLength(20);
                entity.Property(e => e.InputType).IsRequired().HasMaxLength(40);
                entity.Property(e => e.IsRequired).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.Placeholder).HasMaxLength(300);
                entity.Property(e => e.DefaultValue).HasMaxLength(2000);
                entity.Property(e => e.MinValue).HasMaxLength(50);
                entity.Property(e => e.MaxValue).HasMaxLength(50);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);

                entity.HasIndex(e => e.Key)
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanySettingDefinitions_Key");

                // Kategori koda bağlanır; bağlı tanımı olan kategori silinmez.
                entity.HasOne(e => e.Category)
                    .WithMany(c => c.SettingDefinitions)
                    .HasForeignKey(e => e.CategoryCode)
                    .HasPrincipalKey(c => c.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CategoryCode)
                    .HasDatabaseName("IX_CompanySettingDefinitions_CategoryCode");
            });

            modelBuilder.Entity<CompanySetting>(entity =>
            {
                entity.ToTable("CompanySettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.CompanySettingDefinitionId).IsRequired();
                entity.Property(e => e.Value).HasMaxLength(2000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany(c => c.CompanySettings)
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Tanım silinince şirket değerleri de silinir.
                entity.HasOne(e => e.Definition)
                    .WithMany(d => d.Settings)
                    .HasForeignKey(e => e.CompanySettingDefinitionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.CompanyId, e.CompanySettingDefinitionId })
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanySettings_Company_Definition");

                entity.HasIndex(e => e.CompanySettingDefinitionId)
                    .HasDatabaseName("IX_CompanySettings_CompanySettingDefinitionId");
            });

            // ======================================================================
            // COMPANY EXTENSION CONFIGURATION
            // ======================================================================

            modelBuilder.Entity<ExtensionCategory>(entity =>
            {
                entity.ToTable("ExtensionCategories");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.PhotoUrl).HasMaxLength(600);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                // Extension tanımı kategoriye kod ile bağlandığı için kod tekil olmak zorundadır.
                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_ExtensionCategories_Code");
            });

            modelBuilder.Entity<ExtensionDefinition>(entity =>
            {
                entity.ToTable("ExtensionDefinitions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.CategoryCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.PhotoUrl).HasMaxLength(600);
                entity.Property(e => e.Mention).HasMaxLength(500);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.ChatSummary).HasMaxLength(300);
                entity.Property(e => e.ChatNote).HasMaxLength(500);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_ExtensionDefinitions_Code");

                // Kategori koda bağlanır; kategori silinmeden önce bağlı extension'lar taşınmalıdır.
                entity.HasOne(e => e.Category)
                    .WithMany(c => c.Extensions)
                    .HasForeignKey(e => e.CategoryCode)
                    .HasPrincipalKey(c => c.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CategoryCode)
                    .HasDatabaseName("idx_ExtensionDefinitions_CategoryCode");
            });

            modelBuilder.Entity<ExtensionType>(entity =>
            {
                entity.ToTable("ExtensionTypes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                // Eklenti tipe kod ile bağlandığı için kod tekil olmak zorundadır.
                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_ExtensionTypes_Code");
            });

            modelBuilder.Entity<ExtensionDefinitionType>(entity =>
            {
                entity.ToTable("ExtensionDefinitionTypes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.TypeCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                // Eklenti silinince bağları da silinir; bağlı eklentisi olan tip silinmez.
                entity.HasOne(e => e.Extension)
                    .WithMany(d => d.Types)
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Type)
                    .WithMany(t => t.ExtensionDefinitionTypes)
                    .HasForeignKey(e => e.TypeCode)
                    .HasPrincipalKey(t => t.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.ExtensionId, e.TypeCode })
                    .IsUnique()
                    .HasDatabaseName("UQ_ExtensionDefinitionTypes_ExtensionId_TypeCode");

                entity.HasIndex(e => e.TypeCode)
                    .HasDatabaseName("idx_ExtensionDefinitionTypes_TypeCode");
            });

            modelBuilder.Entity<ExtensionSettingCategory>(entity =>
            {
                entity.ToTable("ExtensionSettingCategories");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_ExtensionSettingCategories_Code");
            });

            modelBuilder.Entity<ExtensionSettingDefinition>(entity =>
            {
                entity.ToTable("ExtensionSettingDefinitions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ExtensionId).IsRequired();
                entity.Property(e => e.Key).IsRequired().HasMaxLength(120);
                entity.Property(e => e.DisplayName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.InputType).IsRequired().HasMaxLength(40);
                entity.Property(e => e.IsRequired).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.Placeholder).HasMaxLength(300);
                entity.Property(e => e.DefaultValue).HasMaxLength(1000);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Extension)
                    .WithMany(e => e.SettingDefinitions)
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ExtensionId, e.Key })
                    .IsUnique()
                    .HasDatabaseName("UQ_ExtensionSettingDefinitions_ExtensionId_Key");

                // Kategori koda bağlanır; kategori kodu değiştirilmez, bağlı tanımı olan kategori silinmez.
                entity.Property(e => e.CategoryCode).IsRequired().HasMaxLength(50);
                entity.HasOne(e => e.Category)
                    .WithMany(c => c.SettingDefinitions)
                    .HasForeignKey(e => e.CategoryCode)
                    .HasPrincipalKey(c => c.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.ExtensionId, e.IsActive, e.SortOrder })
                    .HasDatabaseName("idx_ExtensionSettingDefinitions_ExtensionId_IsActive_SortOrder");
            });

            modelBuilder.Entity<ExtensionFunctionTool>(entity =>
            {
                entity.ToTable("ExtensionFunctionTools");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ExtensionId).IsRequired();
                entity.Property(e => e.CompanyId);
                entity.Property(e => e.ToolName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ToolDescription).IsRequired().HasMaxLength(4000); // Migrations/Extension/2026-12-16/WidenExtensionToolDescription.sql
                entity.Property(e => e.ParametersJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.SchemaJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.ExamplePrompt).HasMaxLength(500);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.TimeoutSeconds).IsRequired().HasDefaultValue(30);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                // Tip, varsayılan izin ve görünen ad: Migrations/Extension/2026-12-12/AddExtensionToolPermissions.sql
                entity.Property(e => e.ToolType).IsRequired().HasMaxLength(20);
                entity.Property(e => e.IsAllowedByDefault).IsRequired();
                entity.Property(e => e.DisplayName).HasMaxLength(200);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Extension)
                    .WithMany(e => e.FunctionTools)
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.ExtensionId, e.ToolName, e.CompanyId })
                    .IsUnique()
                    .HasDatabaseName("UX_ExtensionFunctionTools_ExtensionId_ToolName_CompanyId");

                entity.HasIndex(e => new { e.ExtensionId, e.IsActive, e.SortOrder })
                    .HasDatabaseName("IX_ExtensionFunctionTools_ExtensionId_IsActive_SortOrder");

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("IX_ExtensionFunctionTools_CompanyId");
            });

            // Şirketin AI aracı izni; tablo: Migrations/Extension/2026-12-12/AddExtensionToolPermissions.sql
            modelBuilder.Entity<CompanyExtensionToolPermission>(entity =>
            {
                entity.ToTable("CompanyExtensionToolPermissions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ExtensionFunctionToolId).IsRequired();
                entity.Property(e => e.IsAllowed).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Tool)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionFunctionToolId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.CompanyId, e.ExtensionFunctionToolId })
                    .IsUnique()
                    .HasDatabaseName("UX_CompanyExtensionToolPermissions_CompanyId_ToolId");
            });

            // AI Sohbet "Neler yapabilirim?" listesi; tablo: Migrations/Extension/2026-12-12/AddExtensionChatFeatures.sql
            modelBuilder.Entity<ExtensionChatFeature>(entity =>
            {
                entity.ToTable("ExtensionChatFeatures");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ExtensionId).IsRequired();
                entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
                entity.Property(e => e.ExamplePrompt).IsRequired().HasMaxLength(500);
                entity.Property(e => e.IsAction).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Extension)
                    .WithMany(e => e.ChatFeatures)
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ExtensionId, e.Title })
                    .IsUnique()
                    .HasDatabaseName("UX_ExtensionChatFeatures_ExtensionId_Title");
            });

            modelBuilder.Entity<CompanyExtension>(entity =>
            {
                entity.ToTable("CompanyExtensions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ExtensionId).IsRequired();
                entity.Property(e => e.IsEnabled).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.IsChatEnabled).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.Priority).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.ConnectionTestMessage).HasMaxLength(1000);
                entity.Property(e => e.IsLegacyConnection).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Extension)
                    .WithMany(e => e.CompanyExtensions)
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyId, e.ExtensionId })
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanyExtensions_CompanyId_ExtensionId");

                entity.HasIndex(e => new { e.CompanyId, e.IsEnabled, e.Priority })
                    .HasDatabaseName("idx_CompanyExtensions_CompanyId_IsEnabled_Priority");
            });

            // Bağlantının bildirim (webhook) kimliği: bağlantı başına tek kayıt; bağlantı silinince kimliği de silinir.
            modelBuilder.Entity<CompanyExtensionWebhook>(entity =>
            {
                entity.ToTable("CompanyExtensionWebhooks");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Token).IsRequired().HasMaxLength(64);
                entity.Property(e => e.UserName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(64);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.CompanyExtension)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Company>()
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyExtensionId).IsUnique().HasDatabaseName("UQ_CompanyExtensionWebhooks_CompanyExtensionId");
                entity.HasIndex(e => e.Token).IsUnique().HasDatabaseName("UQ_CompanyExtensionWebhooks_Token");
                entity.HasIndex(e => e.UserName).IsUnique().HasDatabaseName("UQ_CompanyExtensionWebhooks_UserName");
            });

            // Değiştirilen bildirim şifreleri: süresi dolana kadar kabul edilir; kimlik silinince silinir.
            modelBuilder.Entity<CompanyExtensionWebhookOldPassword>(entity =>
            {
                entity.ToTable("CompanyExtensionWebhookOldPasswords");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(64);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne<CompanyExtensionWebhook>()
                    .WithMany()
                    .HasForeignKey(e => e.CompanyExtensionWebhookId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.CompanyExtensionWebhookId, e.ExpiresAt })
                    .HasDatabaseName("IX_CompanyExtensionWebhookOldPasswords_Webhook_Expires");
            });

            // Gelen bildirimlerin kaydı; bağlantıya FK yok (kayıt bağlantı silinince de kalır, 30 günde silinir).
            modelBuilder.Entity<ExtensionWebhookEvent>(entity =>
            {
                entity.ToTable("ExtensionWebhookEvents");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ProviderCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Resource).IsRequired().HasMaxLength(30);
                entity.Property(e => e.ExternalId).HasMaxLength(100);
                entity.Property(e => e.Payload).HasMaxLength(4000);
                entity.Property(e => e.ResultMessage).HasMaxLength(1000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne<Company>()
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyExtensionId, e.CreatedDate }).HasDatabaseName("IX_ExtensionWebhookEvents_CompanyExtension_Created");
                entity.HasIndex(e => new { e.CompanyId, e.CreatedDate }).HasDatabaseName("IX_ExtensionWebhookEvents_Company_Created");
                entity.HasIndex(e => e.CreatedDate).HasDatabaseName("IX_ExtensionWebhookEvents_Created");
            });

            modelBuilder.Entity<CompanyExtensionSetting>(entity =>
            {
                entity.ToTable("CompanyExtensionSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ExtensionId).IsRequired();
                entity.Property(e => e.Key).IsRequired().HasMaxLength(120);
                entity.Property(e => e.Value).IsRequired().HasMaxLength(4000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Extension)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyId, e.ExtensionId, e.Key })
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanyExtensionSettings_CompanyId_ExtensionId_Key");

                entity.HasIndex(e => new { e.CompanyId, e.ExtensionId })
                    .HasDatabaseName("idx_CompanyExtensionSettings_CompanyId_ExtensionId");
            });

            modelBuilder.Entity<AiToolGapReason>(entity =>
            {
                entity.ToTable("AiToolGapReasons");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_AiToolGapReasons_Code");
            });

            // AI uygulamasının modeli: uygulama + şirket (boşsa genel varsayılan) başına tek satır. Sağlayıcı / model için FK
            // yok: pasife alınan ya da silinen seçim atlanır.
            modelBuilder.Entity<AiAppModelSetting>(entity =>
            {
                entity.ToTable("AiAppModelSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.AppCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.AiProviderId).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.AppCode, e.CompanyId })
                    .IsUnique()
                    .HasDatabaseName("UQ_AiAppModelSettings_App_Company");
            });

            // AI uygulamasının cevap kuralları (internette arama, düşünme düzeyi, soru başına sınırlar): uygulama + şirket (boşsa genel) başına tek satır.
            modelBuilder.Entity<AiAppAnswerSetting>(entity =>
            {
                entity.ToTable("AiAppAnswerSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.AppCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.MaxCreditsPerQuestion).HasPrecision(9, 2);
                entity.Property(e => e.DefaultEffort).HasMaxLength(10).IsUnicode(false);
                entity.Property(e => e.MaxEffort).HasMaxLength(10).IsUnicode(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.AppCode, e.CompanyId })
                    .IsUnique()
                    .HasDatabaseName("UQ_AiAppAnswerSettings_App_Company");
            });

            // Şirketin AI Sohbet'teki ses ayarı (sesli sohbet, sesle yazma, ses, görüşme süresi): şirket başına tek satır.
            modelBuilder.Entity<AiChatVoiceSetting>(entity =>
            {
                entity.ToTable("AiChatVoiceSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Voice).HasMaxLength(40).IsUnicode(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .IsUnique()
                    .HasDatabaseName("UQ_AiChatVoiceSettings_Company");
            });

            // AI Sohbet'te soruya eklenen dosya; gönderilene kadar sohbeti ve mesajı boştur.
            modelBuilder.Entity<AiChatAttachment>(entity =>
            {
                entity.ToTable("AiChatAttachments");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.FileName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.ContentType).IsRequired().HasMaxLength(100).IsUnicode(false);
                entity.Property(e => e.Kind).IsRequired().HasMaxLength(20).IsUnicode(false);
                entity.Property(e => e.FileId).IsRequired().HasMaxLength(500);
                entity.Property(e => e.Url).IsRequired().HasMaxLength(1000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => new { e.ConversationId, e.CreatedDate }).HasDatabaseName("IX_AiChatAttachments_Conversation");
                entity.HasIndex(e => new { e.UserId, e.MessageId }).HasDatabaseName("IX_AiChatAttachments_User_Message");
            });

            // Şirketin OpenAI projesi ve şifreli API anahtarı: şirket başına tek satır.
            modelBuilder.Entity<CompanyAiKey>(entity =>
            {
                entity.ToTable("CompanyAiKeys");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.OpenAiProjectId).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ProjectName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.ServiceAccountId).HasMaxLength(100);
                entity.Property(e => e.EncryptedApiKey).HasMaxLength(1000);
                entity.Property(e => e.ApiKeyHint).HasMaxLength(10);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanyAiKeys_CompanyId");
            });

            // Şirketin Claude çalışma alanı: istek kuruluş anahtarıyla, bu alanın adına gider.
            modelBuilder.Entity<CompanyClaudeWorkspace>(entity =>
            {
                entity.ToTable("CompanyClaudeWorkspaces");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.WorkspaceId).IsRequired().HasMaxLength(100);
                entity.Property(e => e.WorkspaceName).IsRequired().HasMaxLength(200);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanyClaudeWorkspaces_CompanyId");
            });

            // AI Sohbet'ten kaydedilen özel raporlar: tarif saklanır, sonuç saklanmaz.
            modelBuilder.Entity<AiReport>(entity =>
            {
                entity.ToTable("AiReports");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.DefinitionJson).IsRequired();
                entity.Property(e => e.FixedRange).HasMaxLength(50);
                entity.Property(e => e.Command).HasMaxLength(50);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.CreatedUser)
                    .WithMany()
                    .HasForeignKey(e => e.CreatedUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyId, e.CreatedUserId })
                    .HasDatabaseName("IX_AiReports_Company_User");
            });

            modelBuilder.Entity<AiReportSchedule>(entity =>
            {
                entity.ToTable("AiReportSchedules");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Frequency).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Recipients).IsRequired().HasMaxLength(3000);
                entity.Property(e => e.Note).HasMaxLength(500);

                entity.HasOne(e => e.Report)
                    .WithMany(r => r.Schedules)
                    .HasForeignKey(e => e.ReportId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.ReportId).HasDatabaseName("IX_AiReportSchedules_Report");
                entity.HasIndex(e => new { e.IsActive, e.NextRunDate }).HasDatabaseName("IX_AiReportSchedules_Due");
            });

            // Rapor silinse de gönderim kaydı kalır; bu yüzden rapora FK yoktur.
            modelBuilder.Entity<AiReportDelivery>(entity =>
            {
                entity.ToTable("AiReportDeliveries");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Recipients).IsRequired().HasMaxLength(3000);
                entity.Property(e => e.ErrorMessage).HasMaxLength(500);

                entity.HasIndex(e => new { e.ReportId, e.CreatedDate }).HasDatabaseName("IX_AiReportDeliveries_Report");
                entity.HasIndex(e => new { e.CompanyId, e.CreatedDate }).HasDatabaseName("IX_AiReportDeliveries_Company");
            });

            // AI Sohbet'ten giden mailler; metin saklanmaz. Sohbete FK yoktur: sohbet silinse de şirketin günlük mail sınırı sayılır.
            modelBuilder.Entity<AiChatMail>(entity =>
            {
                entity.ToTable("AiChatMails");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Kind).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Subject).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Recipients).IsRequired().HasMaxLength(3000);
                entity.Property(e => e.ErrorMessage).HasMaxLength(500);

                entity.HasIndex(e => new { e.CompanyId, e.CreatedDate }).HasDatabaseName("IX_AiChatMails_Company");
                entity.HasIndex(e => new { e.ConversationId, e.CreatedDate }).HasDatabaseName("IX_AiChatMails_Conversation");
            });

            // Ortak bilgi bankası: tipler bütün uygulamalar için tek liste; kayıtlar uygulama + şirket (boşsa genel) ile ayrılır.
            modelBuilder.Entity<KnowledgeBaseType>(entity =>
            {
                entity.ToTable("KnowledgeBaseTypes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.AppCode).HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Usage).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Description).HasMaxLength(500);

                entity.HasIndex(e => new { e.AppCode, e.Name })
                    .IsUnique()
                    .HasDatabaseName("UQ_KnowledgeBaseTypes_App_Name");
            });

            // ExtensionId için navigation yok (Ai.Domain, Extension.Domain'i tanımaz); FK SQL'dedir.
            modelBuilder.Entity<KnowledgeBaseEntry>(entity =>
            {
                entity.ToTable("KnowledgeBaseEntries");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.AppCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Content).IsRequired().HasMaxLength(4000);
                entity.Property(e => e.Category).HasMaxLength(50);
                entity.Property(e => e.ProductCode).HasMaxLength(100);
                entity.Property(e => e.MemoryScope).HasMaxLength(20);
                entity.Property(e => e.Reason).HasMaxLength(1000);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.KnowledgeType)
                    .WithMany()
                    .HasForeignKey(e => e.TypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.AppCode, e.CompanyId, e.IsActive })
                    .HasDatabaseName("IX_KnowledgeBaseEntries_App_Company_Active");
            });

            modelBuilder.Entity<AiToolGap>(entity =>
            {
                entity.ToTable("AiToolGaps");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.AiToolGapReasonId).IsRequired();
                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ExtensionId);
                entity.Property(e => e.ConversationId).IsRequired();
                entity.Property(e => e.UserMessageId).IsRequired();
                entity.Property(e => e.UserId);
                entity.Property(e => e.AssistantId);
                entity.Property(e => e.RequestText).IsRequired().HasMaxLength(4000);
                entity.Property(e => e.ToolName).HasMaxLength(100);
                entity.Property(e => e.ToolArgumentsJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.ErrorMessage).HasMaxLength(2000);
                entity.Property(e => e.ContextJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.IsResolved).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.ResolvedDate);
                entity.Property(e => e.ResolutionNote).HasMaxLength(2000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.AiToolGapReason)
                    .WithMany(r => r.AiToolGaps)
                    .HasForeignKey(e => e.AiToolGapReasonId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Extension tanımı silinse de kayıt denetim izi olarak kalır.
                entity.HasOne<ExtensionDefinition>()
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(e => new { e.CompanyId, e.IsResolved, e.CreatedDate })
                    .HasDatabaseName("IX_AiToolGaps_CompanyId_IsResolved_CreatedDate");

                entity.HasIndex(e => e.AiToolGapReasonId)
                    .HasDatabaseName("IX_AiToolGaps_AiToolGapReasonId");

                entity.HasIndex(e => e.ConversationId)
                    .HasDatabaseName("IX_AiToolGaps_ConversationId");

                entity.HasIndex(e => e.UserMessageId)
                    .HasDatabaseName("IX_AiToolGaps_UserMessageId");
            });

            // Kaydedilen Nebim özel sorguları; tablo: Migrations/Extension/2026-12-12/AddNebimCustomQueries.sql,
            // OrderBy: Migrations/Extension/2026-12-13/AddNebimCustomQueryOrderBy.sql
            modelBuilder.Entity<NebimCustomQuery>(entity =>
            {
                entity.ToTable("NebimCustomQueries");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).IsRequired().HasMaxLength(1000);
                entity.Property(e => e.SqlText).IsRequired();
                entity.Property(e => e.Parameters).HasMaxLength(1000);
                entity.Property(e => e.OrderBy).HasMaxLength(200);
                entity.Property(e => e.IsActive).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.CompanyId, e.Name })
                    .IsUnique()
                    .HasDatabaseName("UX_NebimCustomQueries_CompanyId_Name");
            });

            // Sohbet prosedürlerinin Nebim'e kurulum sonucu; tablo: Migrations/Extension/2026-12-13/AddNebimProcedureSetups.sql
            modelBuilder.Entity<NebimProcedureSetup>(entity =>
            {
                entity.ToTable("NebimProcedureSetups");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.Status).IsRequired().HasMaxLength(30);
                entity.Property(e => e.PackageVersion).IsRequired().HasMaxLength(64);
                entity.Property(e => e.Message).HasMaxLength(1000);
                entity.Property(e => e.CheckedDate).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.CompanyId)
                    .IsUnique()
                    .HasDatabaseName("UX_NebimProcedureSetups_CompanyId");
            });

            // User -> Company relationship
            modelBuilder.Entity<User>()
                .HasOne(u => u.Company)
                .WithMany()
                .HasForeignKey(u => u.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.CompanyId)
                .HasDatabaseName("idx_Users_CompanyId");

            // User -> UserType relationship (FK on Code)
            modelBuilder.Entity<User>()
                .Property(u => u.UserTypeCode)
                .IsRequired()
                .HasMaxLength(50);

            modelBuilder.Entity<User>()
                .HasOne(u => u.UserType)
                .WithMany()
                .HasForeignKey(u => u.UserTypeCode)
                .HasPrincipalKey(ut => ut.Code)
                .OnDelete(DeleteBehavior.Restrict);

            // ══════════════════════════════════════════════════════════════════════════════
            // SEGMENT CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<Segment>(entity =>
            {
                entity.ToTable("Segments");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.UserId).IsRequired();
                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.ColorCode).HasMaxLength(20);
                entity.Property(e => e.IsBlocked).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyId, e.Name })
                    .IsUnique()
                    .HasDatabaseName("UQ_Segments_CompanyId_Name");

                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_Segments_UserId");
                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_Segments_CompanyId");
            });

            modelBuilder.Entity<ConversationSegment>(entity =>
            {
                entity.ToTable("ConversationSegments");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();

                entity.HasOne(e => e.Conversation)
                    .WithMany()
                    .HasForeignKey(e => e.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Segment)
                    .WithMany()
                    .HasForeignKey(e => e.SegmentId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.ConversationId).HasDatabaseName("idx_ConversationSegments_ConversationId");
                entity.HasIndex(e => e.SegmentId).HasDatabaseName("idx_ConversationSegments_SegmentId");
                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_ConversationSegments_CompanyId");
                entity.HasIndex(e => new { e.ConversationId, e.SegmentId })
                    .IsUnique()
                    .HasDatabaseName("UQ_ConversationSegments_ConversationId_SegmentId");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // CONVERSATION LIST CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<ConversationListDescription>(entity =>
            {
                entity.ToTable("ConversationListDescriptions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.ColorCode).HasMaxLength(20);
                entity.Property(e => e.CompanyId).IsRequired();

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_ConversationListDescriptions_UserId");
                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_ConversationListDescriptions_CompanyId");
                entity.HasIndex(e => new { e.UserId, e.Name })
                    .IsUnique()
                    .HasDatabaseName("UQ_ConversationListDescriptions_UserId_Name");
            });

            modelBuilder.Entity<ConversationList>(entity =>
            {
                entity.ToTable("ConversationLists");
                entity.HasKey(e => e.Id);

                entity.HasOne(e => e.Conversation)
                    .WithMany()
                    .HasForeignKey(e => e.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.ListDescription)
                    .WithMany(ld => ld.ConversationLists)
                    .HasForeignKey(e => e.ListId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.ConversationId).HasDatabaseName("idx_ConversationLists_ConversationId");
                entity.HasIndex(e => e.ListId).HasDatabaseName("idx_ConversationLists_ListId");
                entity.HasIndex(e => new { e.ConversationId, e.ListId })
                    .IsUnique()
                    .HasDatabaseName("UQ_ConversationLists_ConversationId_ListId");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // SHORTCUT CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<ShortcutType>(entity =>
            {
                entity.ToTable("ShortcutTypes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.UserId).IsRequired();
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.ColorCode).HasMaxLength(20);
                entity.Property(e => e.IsBlocked).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_ShortcutTypes_UserId");
                entity.HasIndex(e => new { e.UserId, e.Name })
                    .IsUnique()
                    .HasDatabaseName("UQ_ShortcutTypes_UserId_Name");
            });

            modelBuilder.Entity<Shortcut>(entity =>
            {
                entity.ToTable("Shortcuts");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.UserId).IsRequired();
                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ShortCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Content).IsRequired();
                entity.Property(e => e.IsShared).IsRequired();
                entity.Property(e => e.IsBlocked).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Company)
                    .WithMany(c => c.Shortcuts)
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.ShortcutType)
                    .WithMany(t => t.Shortcuts)
                    .HasForeignKey(e => e.ShortcutTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_Shortcuts_UserId");
                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_Shortcuts_CompanyId");
                entity.HasIndex(e => e.ShortcutTypeId).HasDatabaseName("idx_Shortcuts_ShortcutTypeId");
                entity.HasIndex(e => e.ShortCode).HasDatabaseName("idx_Shortcuts_ShortCode");
                entity.HasIndex(e => e.IsShared).HasDatabaseName("idx_Shortcuts_IsShared");
                entity.HasIndex(e => new { e.UserId, e.ShortCode })
                    .IsUnique()
                    .HasDatabaseName("UQ_Shortcuts_UserId_ShortCode");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // USER TYPE CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<UserType>(entity =>
            {
                entity.ToTable("UserTypes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_UserTypes_Code");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // INTEGRATION CUSTOMER CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════


            // ══════════════════════════════════════════════════════════════════════════════
            // AI REQUEST LOG CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<AiRequestLog>(entity =>
            {
                entity.ToTable("AiRequestLogs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.Source).HasMaxLength(50);
                entity.Property(e => e.Endpoint).HasMaxLength(500);
                entity.Property(e => e.Model).HasMaxLength(100);
                entity.Property(e => e.IsSuccess).IsRequired();
                entity.Property(e => e.ErrorMessage).HasMaxLength(500);
                entity.Property(e => e.CostUsd).HasPrecision(18, 8);
                entity.Property(e => e.LocalCurrencyCode).HasMaxLength(10);
                entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
                entity.Property(e => e.LocalCost).HasPrecision(18, 8);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Conversation)
                    .WithMany()
                    .HasForeignKey(e => e.ConversationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_AiRequestLogs_CompanyId");

                entity.HasIndex(e => e.UserId)
                    .HasDatabaseName("idx_AiRequestLogs_UserId");

                entity.HasIndex(e => e.ConversationId)
                    .HasDatabaseName("idx_AiRequestLogs_ConversationId");

                entity.HasIndex(e => e.SourceRecordId)
                    .HasDatabaseName("idx_AiRequestLogs_SourceRecordId");

                entity.HasIndex(e => e.AssistantId)
                    .HasDatabaseName("idx_AiRequestLogs_AssistantId");

                entity.HasIndex(e => e.Model)
                    .HasDatabaseName("idx_AiRequestLogs_Model");

                entity.HasIndex(e => e.CreatedDate)
                    .IsDescending()
                    .HasDatabaseName("idx_AiRequestLogs_CreatedDate");

                entity.HasIndex(e => e.IsSuccess)
                    .HasDatabaseName("idx_AiRequestLogs_IsSuccess");
            });

            // ═══════════════════════════════════════════════════════════════════════════════
            // EXTENSION REQUEST LOG CONFIGURATION
            // ═══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<ExtensionRequestLog>(entity =>
            {
                entity.ToTable("ExtensionRequestLogs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ProviderCode).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ToolName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.IsSuccess).IsRequired();
                entity.Property(e => e.ErrorMessage).HasMaxLength(1000);
                entity.Property(e => e.RowCount).HasColumnName("ResultCount");
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Conversation)
                    .WithMany()
                    .HasForeignKey(e => e.ConversationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_ExtensionRequestLogs_CompanyId");

                entity.HasIndex(e => e.ConversationId)
                    .HasDatabaseName("idx_ExtensionRequestLogs_ConversationId");

                entity.HasIndex(e => new { e.ProviderCode, e.ToolName })
                    .HasDatabaseName("idx_ExtensionRequestLogs_Provider_Tool");

                entity.HasIndex(e => e.CreatedDate)
                    .IsDescending()
                    .HasDatabaseName("idx_ExtensionRequestLogs_CreatedDate");

                entity.HasIndex(e => e.IsSuccess)
                    .HasDatabaseName("idx_ExtensionRequestLogs_IsSuccess");
            });

            // ═══════════════════════════════════════════════════════════════════════════════
            // CARGO LOG CONFIGURATION (kargo oluşturma denemeleri)
            // ═══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<CargoShipment>(entity =>
            {
                entity.ToTable("CargoShipments");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.OrderNumber).HasMaxLength(100);
                entity.Property(e => e.ReferenceId).IsRequired().HasMaxLength(100);
                entity.Property(e => e.TrackingNumber).HasMaxLength(100);
                entity.Property(e => e.TrackingUrl).HasMaxLength(500);
                entity.Property(e => e.CodAmount).HasColumnType("decimal(18,2)");

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Extension)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyId, e.ReferenceId })
                    .IsUnique()
                    .HasDatabaseName("UQ_CargoShipments_Company_ReferenceId");

                entity.HasIndex(e => new { e.CompanyId, e.OrderNumber })
                    .HasDatabaseName("idx_CargoShipments_Company_OrderNumber");

                entity.HasIndex(e => new { e.ExtensionId, e.IsCancelled, e.CreatedDate })
                    .HasDatabaseName("idx_CargoShipments_Extension_IsCancelled_CreatedDate");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // CUSTOMER VERIFICATION CODE CONFIGURATION (SMS doğrulama kodları)
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<VerificationCode>(entity =>
            {
                entity.ToTable("VerificationCodes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ReferenceNumber).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Key).IsRequired().HasMaxLength(6).IsFixedLength();
                entity.Property(e => e.ExtensionCode).IsRequired().HasMaxLength(50);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Extension)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Kod alanı da aynı tanıma FK verir; metin serbest yazılamaz.
                entity.HasOne<ExtensionDefinition>()
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionCode)
                    .HasPrincipalKey(e => e.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                // Doğrulama sorgusu: belgenin geçerli kodları.
                entity.HasIndex(e => new { e.CompanyId, e.ExtensionId, e.ReferenceNumber, e.IsActive })
                    .HasDatabaseName("idx_VerificationCodes_Lookup");

                entity.HasIndex(e => new { e.CompanyId, e.ExtensionId, e.Key, e.IsActive })
                    .HasDatabaseName("idx_VerificationCodes_Key");

                entity.HasIndex(e => e.ExpireDate)
                    .HasDatabaseName("idx_VerificationCodes_ExpireDate");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // ORDER TRACKING LINK CONFIGURATION (müşteriye gönderilen sipariş bağlantıları)
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<OrderTrackingLink>(entity =>
            {
                entity.ToTable("OrderTrackingLinks");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.OrderNumber).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Token).IsRequired().HasMaxLength(100);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Extension)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Müşteri uçları bağlantıyı yalnızca anahtarla bulur.
                entity.HasIndex(e => e.Token)
                    .IsUnique()
                    .HasDatabaseName("UQ_OrderTrackingLinks_Token");

                // Personel listesi: şirketin bağlantıları en yeniden eskiye.
                entity.HasIndex(e => new { e.CompanyId, e.CreatedDate })
                    .HasDatabaseName("idx_OrderTrackingLinks_Company");
            });

            // Sipariş takip sayfasının kullanım verileri.
            modelBuilder.Entity<OrderTrackingUsageEvent>(entity =>
            {
                entity.ToTable("OrderTrackingUsageEvents");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.EventType).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Source).IsRequired().HasMaxLength(20);
                entity.Property(e => e.ReferrerHost).HasMaxLength(253);

                entity.HasIndex(e => new { e.CompanyId, e.CreatedDate })
                    .HasDatabaseName("idx_OrderTrackingUsageEvents_Company");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // BACKGROUND JOBS (zamanlanmış işler + parametre tanımları + değerler)
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<BackgroundJob>(entity =>
            {
                entity.ToTable("BackgroundJobs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.LockedBy).HasMaxLength(200);
                entity.Property(e => e.LastErrorMessage).HasMaxLength(2000);

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_BackgroundJobs_Code");
            });

            modelBuilder.Entity<BackgroundJobSettingDefinition>(entity =>
            {
                entity.ToTable("BackgroundJobSettingDefinitions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Key).IsRequired().HasMaxLength(100);
                entity.Property(e => e.DisplayName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.DataType).IsRequired().HasMaxLength(20);
                entity.Property(e => e.InputType).IsRequired().HasMaxLength(40);
                entity.Property(e => e.DefaultValue).HasMaxLength(1000);
                entity.Property(e => e.MinValue).HasMaxLength(50);
                entity.Property(e => e.MaxValue).HasMaxLength(50);

                entity.HasOne(e => e.BackgroundJob)
                    .WithMany(j => j.SettingDefinitions)
                    .HasForeignKey(e => e.BackgroundJobId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.BackgroundJobId, e.Key })
                    .IsUnique()
                    .HasDatabaseName("UQ_BackgroundJobSettingDefinitions_Job_Key");
            });

            modelBuilder.Entity<BackgroundJobSetting>(entity =>
            {
                entity.ToTable("BackgroundJobSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Value).HasMaxLength(1000);

                entity.HasOne(e => e.SettingDefinition)
                    .WithMany(d => d.Settings)
                    .HasForeignKey(e => e.SettingDefinitionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.SettingDefinitionId)
                    .IsUnique()
                    .HasDatabaseName("UQ_BackgroundJobSettings_SettingDefinitionId");
            });

            // İş parametresi ↔ extension ayar tanımı (şirket bazında ezme); iki taraf da Id ile bağlanır.
            modelBuilder.Entity<BackgroundJobExtensionSetting>(entity =>
            {
                entity.ToTable("BackgroundJobExtensionSettings");
                entity.HasKey(e => e.Id);

                entity.HasOne(e => e.BackgroundJobSettingDefinition)
                    .WithMany()
                    .HasForeignKey(e => e.BackgroundJobSettingDefinitionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.ExtensionSettingDefinition)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionSettingDefinitionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.BackgroundJobSettingDefinitionId, e.ExtensionSettingDefinitionId })
                    .IsUnique()
                    .HasDatabaseName("UQ_BackgroundJobExtensionSettings_JobSetting_ExtensionSetting");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // MARKETPLACE QUESTIONS (pazaryeri müşteri soruları + cevaplar + şirket bazlı senkron takibi)
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<MarketplaceQuestionStatus>(entity =>
            {
                entity.ToTable("MarketplaceQuestionStatuses");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(30);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestionStatuses_Code");
            });

            modelBuilder.Entity<MarketplaceQuestionStatusMapping>(entity =>
            {
                entity.ToTable("MarketplaceQuestionStatusMappings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.SourceStatus).IsRequired().HasMaxLength(50);
                entity.Property(e => e.StatusCode).IsRequired().HasMaxLength(30);

                entity.HasOne(e => e.Extension)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Status)
                    .WithMany()
                    .HasForeignKey(e => e.StatusCode)
                    .HasPrincipalKey(s => s.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.ExtensionId, e.SourceStatus })
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestionStatusMappings_Extension_SourceStatus");
            });

            modelBuilder.Entity<MarketplaceQuestion>(entity =>
            {
                entity.ToTable("MarketplaceQuestions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ExternalQuestionId).IsRequired().HasMaxLength(100);
                entity.Property(e => e.QuestionText).IsRequired();
                entity.Property(e => e.Subject).HasMaxLength(250);
                entity.Property(e => e.StatusCode).HasMaxLength(30);
                entity.Property(e => e.SourceStatus).HasMaxLength(50);
                entity.Property(e => e.CustomerName).HasMaxLength(200);
                entity.Property(e => e.ExternalCustomerId).HasMaxLength(100);
                entity.Property(e => e.ProductName).HasMaxLength(500);
                entity.Property(e => e.ProductCode).HasMaxLength(100);
                entity.Property(e => e.Barcode).HasMaxLength(100);
                entity.Property(e => e.ProductUrl).HasMaxLength(1000);
                entity.Property(e => e.ImageUrl).HasMaxLength(1000);
                entity.Property(e => e.OrderNumber).HasMaxLength(100);
                entity.Property(e => e.PayloadHash).IsRequired().HasMaxLength(64);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.CompanyExtension)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Status)
                    .WithMany()
                    .HasForeignKey(e => e.StatusCode)
                    .HasPrincipalKey(s => s.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyExtensionId, e.ExternalQuestionId })
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestions_CompanyExtension_ExternalId");

                entity.HasIndex(e => new { e.CompanyId, e.QuestionDate })
                    .IsDescending(false, true)
                    .HasDatabaseName("IX_MarketplaceQuestions_Company_QuestionDate");

                entity.HasIndex(e => new { e.CompanyExtensionId, e.StatusCode })
                    .HasDatabaseName("IX_MarketplaceQuestions_CompanyExtension_Status");
            });

            modelBuilder.Entity<InstagramConversation>(entity =>
            {
                entity.ToTable("InstagramConversations");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.AccountExternalId).IsRequired().HasMaxLength(64);
                entity.Property(e => e.CustomerExternalId).IsRequired().HasMaxLength(64);
                entity.Property(e => e.CustomerUsername).HasMaxLength(100);
                entity.Property(e => e.CustomerName).HasMaxLength(200);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.CompanyExtension)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyExtensionId, e.CustomerExternalId })
                    .IsUnique()
                    .HasDatabaseName("UQ_InstagramConversations_CompanyExtension_Customer");

                entity.HasIndex(e => e.UpdatedDate)
                    .HasDatabaseName("IX_InstagramConversations_UpdatedDate");
            });

            modelBuilder.Entity<InstagramMessage>(entity =>
            {
                entity.ToTable("InstagramMessages");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ExternalMessageId).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Text).IsRequired();
                entity.Property(e => e.AttachmentType).HasMaxLength(50);
                entity.Property(e => e.AttachmentUrl).HasMaxLength(2000);
                entity.Property(e => e.ReplyToExternalMessageId).HasMaxLength(200);
                entity.Property(e => e.Reaction).HasMaxLength(32);

                entity.HasOne(e => e.Conversation)
                    .WithMany(c => c.Messages)
                    .HasForeignKey(e => e.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ConversationId, e.ExternalMessageId })
                    .IsUnique()
                    .HasDatabaseName("UQ_InstagramMessages_Conversation_ExternalId");
            });

            modelBuilder.Entity<WhatsAppConversation>(entity =>
            {
                entity.ToTable("WhatsAppConversations");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.PhoneNumberId).IsRequired().HasMaxLength(64);
                entity.Property(e => e.CustomerWaId).IsRequired().HasMaxLength(32);
                entity.Property(e => e.CustomerName).HasMaxLength(200);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.CompanyExtension)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CompanyExtensionId, e.CustomerWaId })
                    .IsUnique()
                    .HasDatabaseName("UQ_WhatsAppConversations_CompanyExtension_Customer");

                entity.HasIndex(e => e.UpdatedDate)
                    .HasDatabaseName("IX_WhatsAppConversations_UpdatedDate");
            });

            modelBuilder.Entity<WhatsAppMessage>(entity =>
            {
                entity.ToTable("WhatsAppMessages");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ExternalMessageId).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Text).IsRequired();
                entity.Property(e => e.AttachmentType).HasMaxLength(50);
                entity.Property(e => e.AttachmentUrl).HasMaxLength(2000);
                entity.Property(e => e.ReplyToExternalMessageId).HasMaxLength(200);
                entity.Property(e => e.Reaction).HasMaxLength(32);
                entity.Property(e => e.FailureReason).HasMaxLength(500);

                entity.HasOne(e => e.Conversation)
                    .WithMany(c => c.Messages)
                    .HasForeignKey(e => e.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ConversationId, e.ExternalMessageId })
                    .IsUnique()
                    .HasDatabaseName("UQ_WhatsAppMessages_Conversation_ExternalId");
            });

            // Meta uygulamasının webhook ayarı (tek satır); appsettings → Instagram boşsa buradan okunur
            modelBuilder.Entity<InstagramAppSetting>(entity =>
            {
                entity.ToTable("InstagramAppSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.WebhookVerifyToken).HasMaxLength(200);
                entity.Property(e => e.AppSecrets).HasMaxLength(1000);
                entity.Property(e => e.AppId).HasMaxLength(50);
                entity.Property(e => e.AppSecret).HasMaxLength(200);
                entity.Property(e => e.LoginConfigId).HasMaxLength(50);
            });

            modelBuilder.Entity<MarketplaceQuestionAnswer>(entity =>
            {
                entity.ToTable("MarketplaceQuestionAnswers");
                entity.HasKey(e => e.Id);
                // Kimlik uygulamada verilir. EF üretiyor sayılırsa kayıtlı soruya eklenen cevap "var olan" sanılır, INSERT yerine
                // UPDATE gider ve kayıt düşer (senkron ve panelden gönderilen cevap).
                entity.Property(e => e.Id).ValueGeneratedNever();

                entity.Property(e => e.ExternalAnswerId).HasMaxLength(100);
                entity.Property(e => e.AnswerText).IsRequired();
                entity.Property(e => e.RejectReason).HasMaxLength(1000);
                entity.Property(e => e.Source).IsRequired().HasMaxLength(20);

                entity.HasOne(e => e.Question)
                    .WithMany(q => q.Answers)
                    .HasForeignKey(e => e.QuestionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.AnsweredByUser)
                    .WithMany()
                    .HasForeignKey(e => e.AnsweredByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.QuestionId)
                    .HasDatabaseName("IX_MarketplaceQuestionAnswers_QuestionId");
            });

            modelBuilder.Entity<MarketplaceQuestionSyncState>(entity =>
            {
                entity.ToTable("MarketplaceQuestionSyncStates");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.LastErrorMessage).HasMaxLength(2000);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.CompanyExtension)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.CompanyExtensionId)
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestionSyncStates_CompanyExtensionId");

                entity.HasIndex(e => new { e.IsEnabled, e.NextRunDate })
                    .HasDatabaseName("IX_MarketplaceQuestionSyncStates_Due");
            });

            modelBuilder.Entity<MarketplaceQuestionAiSetting>(entity =>
            {
                entity.ToTable("MarketplaceQuestionAiSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.DefaultTone).IsRequired().HasMaxLength(20);
                entity.Property(e => e.DefaultLength).IsRequired().HasMaxLength(20);
                // Migrations/Extension/2026-12-15/AddMarketplaceQuestionAnswerFooter.sql (API açılırken yoksa kurulur)
                entity.Property(e => e.AnswerFooter).HasMaxLength(300);
                entity.Property(e => e.AddFooterToManualAnswers).HasDefaultValue(false);
                // Migrations/Extension/2026-12-18/AddMarketplaceQuestionSiteLookup.sql (API açılırken yoksa kurulur)
                entity.Property(e => e.SiteLookupMode).IsRequired().HasMaxLength(20).HasDefaultValue("missing");

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestionAiSettings_CompanyId");
            });

            modelBuilder.Entity<MarketplaceQuestionAiChannelSetting>(entity =>
            {
                entity.ToTable("MarketplaceQuestionAiChannelSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.AutoAnswerCategories).IsRequired().HasMaxLength(500);
                // Migrations/Extension/2026-12-15/AddMarketplaceQuestionAlwaysSendCategories.sql (API açılırken yoksa kurulur)
                entity.Property(e => e.AlwaysSendCategories).IsRequired().HasMaxLength(500);

                entity.HasOne(e => e.CompanyExtension)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.CompanyExtensionId)
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestionAiChannelSettings_CompanyExtensionId");

                entity.HasIndex(e => new { e.CompanyId, e.IsAutoAnswerEnabled })
                    .HasDatabaseName("IX_MarketplaceQuestionAiChannelSettings_Company_Auto");
            });

            modelBuilder.Entity<MarketplaceQuestionAiDraft>(entity =>
            {
                entity.ToTable("MarketplaceQuestionAiDrafts");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
                entity.Property(e => e.AnswerText).IsRequired();
                entity.Property(e => e.Category).IsRequired().HasMaxLength(50);
                entity.Property(e => e.ReviewReason).HasMaxLength(1000);
                entity.Property(e => e.Model).HasMaxLength(200);
                entity.Property(e => e.ErrorMessage).HasMaxLength(2000);

                entity.HasOne(e => e.Question)
                    .WithMany()
                    .HasForeignKey(e => e.QuestionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.QuestionId)
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestionAiDrafts_QuestionId");

                entity.HasIndex(e => new { e.CompanyId, e.Status })
                    .HasDatabaseName("IX_MarketplaceQuestionAiDrafts_Company_Status");
            });

            modelBuilder.Entity<MarketplaceQuestionAiAttempt>(entity =>
            {
                entity.ToTable("MarketplaceQuestionAiAttempts");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.RequestSource).IsRequired().HasMaxLength(30);
                entity.Property(e => e.Model).HasMaxLength(200);
                entity.Property(e => e.Tone).HasMaxLength(20);
                entity.Property(e => e.Length).HasMaxLength(20);
                entity.Property(e => e.Category).HasMaxLength(50);
                entity.Property(e => e.ReviewReason).HasMaxLength(1000);
                entity.Property(e => e.Reasoning).HasMaxLength(1000);
                entity.Property(e => e.Outcome).IsRequired().HasMaxLength(20);
                entity.Property(e => e.OutcomeReason).HasMaxLength(30);
                entity.Property(e => e.OutcomeNote).HasMaxLength(1000);
                entity.Property(e => e.ErrorMessage).HasMaxLength(2000);
                entity.Property(e => e.CostUsd).HasPrecision(18, 6);

                entity.HasOne(e => e.Question)
                    .WithMany()
                    .HasForeignKey(e => e.QuestionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.QuestionId, e.CreatedDate })
                    .HasDatabaseName("IX_MarketplaceQuestionAiAttempts_Question_Created");

                entity.HasIndex(e => new { e.CompanyId, e.CreatedDate })
                    .HasDatabaseName("IX_MarketplaceQuestionAiAttempts_Company_Created");
            });

            modelBuilder.Entity<MarketplaceQuestionAiModelMapping>(entity =>
            {
                entity.ToTable("MarketplaceQuestionAiModelMappings");
                entity.HasKey(e => e.Id);

                entity.HasOne(e => e.Extension)
                    .WithMany()
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => e.ExtensionId)
                    .IsUnique()
                    .HasDatabaseName("UQ_MarketplaceQuestionAiModelMappings_ExtensionId");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // SUBSCRIPTION MANAGEMENT CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<Plan>(entity =>
            {
                entity.ToTable("Plans");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).HasMaxLength(40);
                entity.HasIndex(e => e.Code).IsUnique().HasFilter("[Code] IS NOT NULL").HasDatabaseName("UQ_Plans_Code");
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).IsRequired().HasMaxLength(500);
                entity.Property(e => e.PriceMonthly).IsRequired().HasPrecision(18, 2);
                entity.Property(e => e.PriceYearly).IsRequired().HasPrecision(18, 2);
                entity.Property(e => e.MaxMessageCount).IsRequired();
                entity.Property(e => e.MonthlyAiCreditUsd).HasPrecision(18, 8);
                entity.Property(e => e.MaxConnectedWebsites).IsRequired();
                entity.Property(e => e.MaxUserCount).IsRequired();
                entity.Property(e => e.MaxConnectedSocialMediaAccountCount).IsRequired();
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();
            });

            modelBuilder.Entity<PlanApp>(entity =>
            {
                entity.ToTable("PlanApps");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.AppCode).IsRequired().HasMaxLength(50);
                entity.HasIndex(e => new { e.PlanId, e.AppCode }).IsUnique();
                entity.HasOne(e => e.Plan)
                    .WithMany(p => p.PlanApps)
                    .HasForeignKey(e => e.PlanId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<SubscriptionPaymentItem>(entity =>
            {
                entity.ToTable("SubscriptionPaymentItems");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.ProductCode).HasMaxLength(40);
                entity.Property(e => e.ProductName).HasMaxLength(200);
                entity.Property(e => e.ListPrice).HasPrecision(18, 2);
                entity.Property(e => e.ListCurrency).HasMaxLength(10);
                entity.Property(e => e.NetAmount).HasPrecision(18, 2);
                entity.HasOne<SubscriptionPayment>()
                    .WithMany(p => p.Items)
                    .HasForeignKey(e => e.PaymentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PayTrSetting>(entity =>
            {
                entity.ToTable("PayTrSettings");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.MerchantId).IsRequired().HasMaxLength(50);
                entity.Property(e => e.MerchantKey).IsRequired().HasMaxLength(100);
                entity.Property(e => e.MerchantSalt).IsRequired().HasMaxLength(100);
                entity.Property(e => e.SimulationEmails).HasMaxLength(1000);
                entity.Ignore(e => e.SimulationEmailList);
            });

            modelBuilder.Entity<SubscriptionCard>(entity =>
            {
                entity.ToTable("SubscriptionCards");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.UToken).IsRequired().HasMaxLength(500);
                entity.Property(e => e.CToken).IsRequired().HasMaxLength(500);
                entity.Property(e => e.Last4).IsRequired().HasMaxLength(4);
                entity.Property(e => e.CardSchema).HasMaxLength(30);
                entity.Property(e => e.BankName).HasMaxLength(100);
                entity.Property(e => e.UserIp).HasMaxLength(45);
                entity.Property(e => e.IsActive).HasDefaultValue(true);
                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_SubscriptionCards_CompanyId");
            });

            modelBuilder.Entity<SubscriptionBankAccount>(entity =>
            {
                entity.ToTable("SubscriptionBankAccounts");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.BankName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.AccountName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Iban).IsRequired().HasMaxLength(34);
                entity.Property(e => e.IsActive).HasDefaultValue(true);
            });

            modelBuilder.Entity<SubscriptionVoucher>(entity =>
            {
                entity.ToTable("SubscriptionVouchers");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Code).IsRequired().HasMaxLength(30);
                entity.Property(e => e.Name).HasMaxLength(200);
                entity.Property(e => e.DiscountType).IsRequired().HasMaxLength(10);
                entity.Property(e => e.DiscountValue).HasPrecision(18, 2);
                entity.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(10);
                entity.Property(e => e.MinAmount).HasPrecision(18, 2);
                entity.Property(e => e.StartDate).HasColumnType("date");
                entity.Property(e => e.EndDate).HasColumnType("date");
                entity.Property(e => e.IsActive).HasDefaultValue(true);
                entity.HasIndex(e => e.Code).IsUnique().HasDatabaseName("UX_SubscriptionVouchers_Code");
            });

            modelBuilder.Entity<AiCreditSetting>(entity =>
            {
                entity.ToTable("AiCreditSettings");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.Property(e => e.ProductCode).IsRequired().HasMaxLength(40);
                entity.Property(e => e.MarginPercent).HasPrecision(5, 2);
                entity.Property(e => e.CreditsPerUsd).HasPrecision(18, 4);
                entity.Property(e => e.MinLoadUsd).HasPrecision(18, 2);
                entity.Property(e => e.MaxLoadUsd).HasPrecision(18, 2);
                entity.Property(e => e.PresetUsdAmounts).IsRequired().HasMaxLength(200);
                entity.Property(e => e.AnswerCostUsd).HasPrecision(18, 8);
            });

            modelBuilder.Entity<AiCreditWallet>(entity =>
            {
                entity.ToTable("AiCreditWallets");
                entity.HasKey(e => e.CompanyId);
                entity.Property(e => e.CompanyId).ValueGeneratedNever();
                entity.Property(e => e.LoadedUsd).HasPrecision(18, 8);
                entity.Property(e => e.LastLoadUsd).HasPrecision(18, 8);
                entity.Property(e => e.PeriodUsedUsd).HasPrecision(18, 8);
            });

            modelBuilder.Entity<AiCreditTransaction>(entity =>
            {
                entity.ToTable("AiCreditTransactions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.TypeCode).IsRequired().HasMaxLength(10);
                entity.Property(e => e.CreditUsd).HasPrecision(18, 8);
                entity.Property(e => e.Note).HasMaxLength(300);
            });

            modelBuilder.Entity<Subscription>(entity =>
            {
                entity.ToTable("Subscriptions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.PlanId).IsRequired();
                entity.Property(e => e.StartDate).IsRequired();
                entity.Property(e => e.EndDate).IsRequired();
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.IsCancelled).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.BillingPeriod).IsRequired().HasMaxLength(10);
                entity.Property(e => e.IsAutoRenew).HasDefaultValue(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Plan)
                    .WithMany(p => p.Subscriptions)
                    .HasForeignKey(e => e.PlanId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.CancelledUser)
                    .WithMany()
                    .HasForeignKey(e => e.CancelledUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_Subscriptions_CompanyId");
                entity.HasIndex(e => e.PlanId).HasDatabaseName("idx_Subscriptions_PlanId");
                entity.HasIndex(e => e.IsActive).HasDatabaseName("idx_Subscriptions_IsActive");
                entity.HasIndex(e => e.EndDate).HasDatabaseName("idx_Subscriptions_EndDate");
            });

            modelBuilder.Entity<SubscriptionPayment>(entity =>
            {
                entity.ToTable("SubscriptionPayments");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.Amount).IsRequired().HasPrecision(18, 2);
                entity.Property(e => e.Status).HasMaxLength(10);
                entity.Property(e => e.BillingPeriod).HasMaxLength(10);
                entity.Property(e => e.Description).HasMaxLength(200);
                entity.Property(e => e.ListPrice).HasPrecision(18, 2);
                entity.Property(e => e.ListCurrency).HasMaxLength(10);
                entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
                entity.Property(e => e.VatRate).HasPrecision(5, 2);
                entity.Property(e => e.NetAmount).HasPrecision(18, 2);
                entity.Property(e => e.AiCreditUsd).HasPrecision(18, 8);
                entity.Property(e => e.AiCreditMarginPercent).HasPrecision(5, 2);
                entity.Property(e => e.AiCreditUsdRate).HasPrecision(18, 6);
                entity.Property(e => e.VoucherCode).HasMaxLength(30);
                entity.Property(e => e.DiscountAmount).HasPrecision(18, 2);
                entity.Property(e => e.StoreCard).HasDefaultValue(false);
                entity.Property(e => e.UserIp).HasMaxLength(45);
                entity.Property(e => e.Currency).IsRequired().HasMaxLength(10).HasDefaultValue("USD");
                entity.Property(e => e.PaymentMethod).HasMaxLength(50);
                entity.Property(e => e.PaymentDate).IsRequired();
                entity.Property(e => e.IsSuccess).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.ErrorMessage).HasMaxLength(500);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Subscription)
                    .WithMany(s => s.SubscriptionPayments)
                    .HasForeignKey(e => e.SubscriptionId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Çek silinince ödemede kodu kalır (kullanılmış çek silinmez; yalnız yarım kalan ödemelerin bağı kopar)
                entity.HasOne<SubscriptionVoucher>()
                    .WithMany()
                    .HasForeignKey(e => e.VoucherId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_SubscriptionPayments_CompanyId");
                entity.HasIndex(e => e.SubscriptionId).HasDatabaseName("idx_SubscriptionPayments_SubscriptionId");
                entity.HasIndex(e => e.VoucherId).HasDatabaseName("idx_SubscriptionPayments_VoucherId");
                entity.HasIndex(e => e.IsSuccess).HasDatabaseName("idx_SubscriptionPayments_IsSuccess");
            });

            modelBuilder.Entity<SubscriptionUsage>(entity =>
            {
                entity.ToTable("SubscriptionUsages");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.SubscriptionId).IsRequired();
                entity.Property(e => e.PeriodStart).IsRequired();
                entity.Property(e => e.PeriodEnd).IsRequired();
                entity.Property(e => e.UsedMessage).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Subscription)
                    .WithMany(s => s.SubscriptionUsages)
                    .HasForeignKey(e => e.SubscriptionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_SubscriptionUsages_CompanyId");
                entity.HasIndex(e => e.SubscriptionId).HasDatabaseName("idx_SubscriptionUsages_SubscriptionId");
                entity.HasIndex(e => e.PeriodStart).HasDatabaseName("idx_SubscriptionUsages_PeriodStart");
            });

            modelBuilder.Entity<Neighbourhood>(entity =>
            {
                entity.ToTable("Neighbourhoods");
                entity.HasKey(n => n.Id);

                entity.Property(n => n.Name).IsRequired().HasMaxLength(100);
                entity.Property(n => n.IsActive).IsRequired();

                entity.HasOne(n => n.District)
                    .WithMany(d => d.Neighbourhoods)
                    .HasForeignKey(n => n.DistrictId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(n => n.DistrictId)
                    .HasDatabaseName("idx_Neighbourhoods_DistrictId");

                entity.HasIndex(n => n.Name)
                    .HasDatabaseName("idx_Neighbourhoods_Name");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // REGISTER INVITATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<RegisterInvitation>(entity =>
            {
                entity.ToTable("RegisterInvitations");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
                entity.Property(e => e.Token).IsRequired().HasMaxLength(500);
                entity.Property(e => e.IsUsed).IsRequired();
                entity.Property(e => e.IsActive).IsRequired();
                entity.Property(e => e.ExpiredDate).IsRequired();

                entity.HasIndex(e => e.Token)
                    .IsUnique()
                    .HasDatabaseName("UQ_RegisterInvitations_Token");

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.InvitedByUser)
                    .WithMany()
                    .HasForeignKey(e => e.InvitedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                 entity.HasOne(e => e.Role)
                    .WithMany()
                    .HasForeignKey(e => e.RoleId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_RegisterInvitations_CompanyId");

                entity.HasIndex(e => e.Email)
                    .HasDatabaseName("idx_RegisterInvitations_Email");

                entity.HasIndex(e => e.ExpiredDate)
                    .HasDatabaseName("idx_RegisterInvitations_ExpiredDate");

                entity.HasIndex(e => e.IsUsed)
                    .HasDatabaseName("idx_RegisterInvitations_IsUsed");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // CONVERSATION TYPE CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<ConversationType>(entity =>
            {
                entity.ToTable("ConversationTypes");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.ConversationTypeCode).IsRequired().HasMaxLength(50);
                entity.Property(x => x.ConversationTypeDescription).HasMaxLength(500);
                entity.Property(x => x.IsActive).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasIndex(x => x.ConversationTypeCode)
                    .IsUnique()
                    .HasDatabaseName("UQ_ConversationTypes_Code");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // FEED SYNC JOB CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════


            // ══════════════════════════════════════════════════════════════════════════════
            // FILE STORAGE SETTINGS CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<CloudinarySetting>(entity =>
            {
                entity.ToTable("CloudinarySettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CloudName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ApiKey).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ApiSecret).IsRequired().HasMaxLength(200);
                entity.Property(e => e.IsActive).IsRequired();
                entity.Property(e => e.IsBlocked).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();
            });

            modelBuilder.Entity<AwsS3Setting>(entity =>
            {
                entity.ToTable("AwsS3Settings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Region).IsRequired().HasMaxLength(50);
                entity.Property(e => e.BucketName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.AccessKey).IsRequired().HasMaxLength(200);
                entity.Property(e => e.SecretKey).IsRequired().HasMaxLength(200);
                entity.Property(e => e.IsActive).IsRequired();
                entity.Property(e => e.IsBlocked).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();
            });

            base.OnModelCreating(modelBuilder);
        }
    }
}



