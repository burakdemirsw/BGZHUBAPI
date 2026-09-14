using Microsoft.EntityFrameworkCore;
using Domain.Entities;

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
        public DbSet<RequestCategory> RequestCategories { get; set; }
        public DbSet<RequestPriority> RequestPriorities { get; set; }
        public DbSet<RequestStatus> RequestStatuses { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<RoleUser> RoleUsers { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserCompany> UserCompanies { get; set; }
        public DbSet<UserInvoice> UserInvoices { get; set; }
        public DbSet<UserRequest> UserRequests { get; set; }
        public DbSet<UserRequestMessage> UserRequestMessages { get; set; }
        public DbSet<Menu> Menus { get; set; }
        public DbSet<RoleMenu> RoleMenus { get; set; }
        public DbSet<MailSetting> MailSettings { get; set; }
        public DbSet<NetGsmSetting> NetGsmSettings { get; set; }
        public DbSet<Team> Teams { get; set; }
        public DbSet<TeamInvitation> TeamInvitations { get; set; }
        public DbSet<TeamSetting> TeamSettings { get; set; }
        public DbSet<TeamUser> TeamUsers { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<AiAssistant> AiAssistants { get; set; }
        public DbSet<AiKnowledge> AiKnowledge { get; set; }
        public DbSet<AiKnowledgeType> AiKnowledgeTypes { get; set; }
        public DbSet<AiMessage> AiMessages { get; set; }
        public DbSet<AiModel> AiModels { get; set; }
        public DbSet<AiProvider> AiProviders { get; set; }
        public DbSet<AiSetting> AiSettings { get; set; }
        public DbSet<AiProviderSetting> AiProviderSettings { get; set; }
        public DbSet<Conversation> Conversations { get; set; }
        public DbSet<ConversationType> ConversationTypes { get; set; }
        public DbSet<AppLog> AppLogs { get; set; }
        public DbSet<Prompt> Prompts { get; set; }
        public DbSet<PromptAiAssistant> PromptAiAssistants { get; set; }
        public DbSet<TaxOffice> TaxOffices { get; set; }
        public DbSet<Tag> Tags { get; set; }
        public DbSet<ConversationTag> ConversationTags { get; set; }
        public DbSet<ConversationNote> ConversationNotes { get; set; }

        // Order Management

        // Company
        public DbSet<Company> Companies { get; set; }
        public DbSet<CompanySetting> CompanySettings { get; set; }
        public DbSet<CompanyNebimConnection> CompanyNebimConnections { get; set; }
        public DbSet<NebimMissingToolRequest> NebimMissingToolRequests { get; set; }
        public DbSet<NebimCustomQueryExecutionLog> NebimCustomQueryExecutionLogs { get; set; }
        public DbSet<NebimQuery> NebimQueries { get; set; }
        public DbSet<NebimQueryCategory> NebimQueryCategories { get; set; }
        public DbSet<NebimQueryCategoryMap> NebimQueryCategoryMaps { get; set; }
        public DbSet<NebimQueryParameter> NebimQueryParameters { get; set; }
        public DbSet<NebimQueryExecutionLog> NebimQueryExecutionLogs { get; set; }

        // Segment
        public DbSet<Segment> Segments { get; set; }
        public DbSet<ConversationSegment> ConversationSegments { get; set; }

        // Conversation Lists
        public DbSet<ConversationListDescription> ConversationListDescriptions { get; set; }
        public DbSet<ConversationList> ConversationLists { get; set; }

        // Shortcuts
        public DbSet<ShortcutType> ShortcutTypes { get; set; }
        public DbSet<Shortcut> Shortcuts { get; set; }

        // Prompt Types
        public DbSet<PromptType> PromptTypes { get; set; }

        // User Types
        public DbSet<UserType> UserTypes { get; set; }

        // Extension Management
        public DbSet<ExtensionDefinition> ExtensionDefinitions { get; set; }
        public DbSet<ExtensionSettingDefinition> ExtensionSettingDefinitions { get; set; }
        public DbSet<CompanyExtension> CompanyExtensions { get; set; }
        public DbSet<CompanyExtensionSetting> CompanyExtensionSettings { get; set; }
        public DbSet<ConversationMessageExtension> ConversationMessageExtensions { get; set; }
        public DbSet<ConversationToolCall> ConversationToolCalls { get; set; }

        // Subscription Management
        public DbSet<Plan> Plans { get; set; }
        public DbSet<Subscription> Subscriptions { get; set; }
        public DbSet<SubscriptionPayment> SubscriptionPayments { get; set; }
        public DbSet<SubscriptionUsage> SubscriptionUsages { get; set; }

        // AI Request Logs
        public DbSet<AiRequestLog> AiRequestLogs { get; set; }

        // Extension Request Logs
        public DbSet<ExtensionRequestLog> ExtensionRequestLogs { get; set; }

        // Feed Sync Jobs

        // Register Invitations
        public DbSet<RegisterInvitation> RegisterInvitations { get; set; }

        // File Storage Settings
        public DbSet<CloudinarySetting> CloudinarySettings { get; set; }
        public DbSet<AwsS3Setting> AwsS3Settings { get; set; }

        // Qdrant Settings
        public DbSet<QdrantSetting> QdrantSettings { get; set; }

        // Qdrant Collections (companyId bazlı collection takibi)
        public DbSet<QdrantCollection> QdrantCollections { get; set; }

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
            modelBuilder.Entity<RequestCategory>().ToTable("RequestCategories");
            modelBuilder.Entity<RequestPriority>().ToTable("RequestPriorities");
            modelBuilder.Entity<RequestStatus>().ToTable("RequestStatuses");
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
            modelBuilder.Entity<UserCompany>().ToTable("UserCompanies");
            modelBuilder.Entity<UserInvoice>().ToTable("UserInvoices");
            modelBuilder.Entity<UserRequest>().ToTable("UserRequests");
            modelBuilder.Entity<UserRequestMessage>().ToTable("UserRequestMessages");
            modelBuilder.Entity<Menu>(entity =>
            {
                entity.ToTable("Menus");
                entity.Property(m => m.ColorCode).HasMaxLength(20);
                entity.Property(m => m.IsInvisible).IsRequired().HasDefaultValue(false);
            });
            modelBuilder.Entity<RoleMenu>().ToTable("RoleMenus");
            modelBuilder.Entity<MailSetting>().ToTable("MailSettings");
            modelBuilder.Entity<NetGsmSetting>().ToTable("NetGsmSettings");

            // Team configuration
            modelBuilder.Entity<Team>(entity =>
            {
                entity.ToTable("Teams");
                entity.HasKey(t => t.Id);

                entity.Property(t => t.CreatorId).IsRequired();
                entity.Property(t => t.CompanyId).IsRequired();
                entity.Property(t => t.TeamName).IsRequired();
                entity.Property(t => t.ProfilePictureUrl).HasMaxLength(500);
                entity.Property(t => t.IsBlocked).IsRequired();

                entity.HasOne(t => t.Creator)
                    .WithMany()
                    .HasForeignKey(t => t.CreatorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(t => t.Company)
                    .WithMany(c => c.Teams)
                    .HasForeignKey(t => t.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(t => t.CompanyId)
                    .HasDatabaseName("idx_Teams_CompanyId");

                entity.HasIndex(t => t.CreatorId)
                    .HasDatabaseName("idx_Teams_CreatorId");
            });

            modelBuilder.Entity<TeamInvitation>(entity =>
            {
                entity.ToTable("TeamInvitations");
                entity.HasKey(ti => ti.Id);

                entity.Property(ti => ti.TeamId).IsRequired();
                entity.Property(ti => ti.CompanyId).IsRequired();
                entity.Property(ti => ti.InvitingUserId).IsRequired();
                entity.Property(ti => ti.InvitedUserId).IsRequired();
                entity.Property(ti => ti.InvitationCode).HasMaxLength(500);
                entity.Property(ti => ti.Status).IsRequired();
                entity.Property(ti => ti.ExpiredDate);
                entity.Property(ti => ti.IsBlocked).IsRequired();

                entity.HasOne(ti => ti.Team)
                    .WithMany(t => t.TeamInvitations)
                    .HasForeignKey(ti => ti.TeamId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(ti => ti.Company)
                    .WithMany()
                    .HasForeignKey(ti => ti.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(ti => ti.InvitingUser)
                    .WithMany()
                    .HasForeignKey(ti => ti.InvitingUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(ti => ti.InvitedUser)
                    .WithMany()
                    .HasForeignKey(ti => ti.InvitedUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(ti => ti.TeamId)
                    .HasDatabaseName("idx_TeamInvitations_TeamId");

                entity.HasIndex(ti => ti.CompanyId)
                    .HasDatabaseName("idx_TeamInvitations_CompanyId");

                entity.HasIndex(ti => ti.InvitingUserId)
                    .HasDatabaseName("idx_TeamInvitations_InvitingUserId");

                entity.HasIndex(ti => ti.InvitedUserId)
                    .HasDatabaseName("idx_TeamInvitations_InvitedUserId");
            });
            modelBuilder.Entity<TeamSetting>().ToTable("TeamSettings");
            modelBuilder.Entity<Message>().ToTable("Messages");
            modelBuilder.Entity<AiAssistant>().ToTable("AiAssistants");
            modelBuilder.Entity<AiMessage>().ToTable("AiMessages");
            modelBuilder.Entity<AiModel>().ToTable("AiModels");
            modelBuilder.Entity<AiProvider>().ToTable("AiProviders");
            modelBuilder.Entity<AiSetting>().ToTable("AiSettings");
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
                                        entity.Property(c => c.CreatedDate).IsRequired();
                                        entity.Property(c => c.UpdatedDate).IsRequired();

                                        entity.HasOne(c => c.LastMessage)
                                            .WithMany()
                                            .HasForeignKey(c => c.LastMessageId)
                                            .OnDelete(DeleteBehavior.SetNull);

                                        entity.HasOne(c => c.Company)
                                            .WithMany(co => co.Conversations)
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

            // TaxOffice configuration
            modelBuilder.Entity<TaxOffice>(entity =>
            {
                entity.ToTable("TaxOffices");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.TaxOfficeDescription).IsRequired().HasMaxLength(200);
                entity.Property(x => x.IsBlocked).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();
            });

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
                    .WithMany(c => c.ConversationTags)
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
                    .WithMany(c => c.ConversationNotes)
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


// Team -> User (Creator)
            modelBuilder.Entity<Team>()
                .HasOne(t => t.Creator)
                .WithMany()
                .HasForeignKey(t => t.CreatorId)
                .OnDelete(DeleteBehavior.Restrict);

            // TeamInvitation -> Team
            modelBuilder.Entity<TeamInvitation>()
                .HasOne(ti => ti.Team)
                .WithMany(t => t.TeamInvitations)
                .HasForeignKey(ti => ti.TeamId)
                .OnDelete(DeleteBehavior.Restrict);

            // TeamInvitation -> InvitingUser
            modelBuilder.Entity<TeamInvitation>()
                .HasOne(ti => ti.InvitingUser)
                .WithMany()
                .HasForeignKey(ti => ti.InvitingUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // TeamInvitation -> InvitedUser
            modelBuilder.Entity<TeamInvitation>()
                .HasOne(ti => ti.InvitedUser)
                .WithMany()
                .HasForeignKey(ti => ti.InvitedUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // TeamSetting -> Team
            modelBuilder.Entity<TeamSetting>()
                .HasOne(ts => ts.Team)
                .WithMany(t => t.TeamSettings)
                .HasForeignKey(ts => ts.TeamId)
                .OnDelete(DeleteBehavior.Restrict);

            // TeamSetting unique constraint (TeamId, Prop)
            modelBuilder.Entity<TeamSetting>()
                .HasIndex(ts => new { ts.TeamId, ts.Prop })
                .IsUnique();

            // SocialMediaAccount -> User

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

            // AiAssistant configuration
            modelBuilder.Entity<AiAssistant>(entity =>
            {
                entity.ToTable("AiAssistants");
                entity.HasKey(a => a.Id);

                // Property configurations
                entity.Property(a => a.UserId).IsRequired();
                entity.Property(a => a.CompanyId).IsRequired();
                entity.Property(a => a.Name).IsRequired().HasMaxLength(191);
                entity.Property(a => a.Order).IsRequired().HasDefaultValue(0);
                entity.Property(a => a.AiProviderId).IsRequired();
                entity.Property(a => a.IsBlocked).IsRequired();
                entity.Property(a => a.AiModelId).IsRequired();
                entity.Property(a => a.CreatedDate).IsRequired();
                entity.Property(a => a.UpdatedDate).IsRequired();

                // Relationships
                entity.HasOne(a => a.User)
                    .WithMany()
                    .HasForeignKey(a => a.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.Company)
                    .WithMany(c => c.AiAssistants)
                    .HasForeignKey(a => a.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.AiProvider)
                    .WithMany(p => p.AiAssistants)
                    .HasForeignKey(a => a.AiProviderId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.AiModel)
                    .WithMany()
                    .HasForeignKey(a => a.AiModelId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(a => a.CompanyId)
                    .HasDatabaseName("idx_AiAssistants_CompanyId");
            });

            // AiKnowledge configuration
            modelBuilder.Entity<AiKnowledge>(entity =>
            {
                entity.ToTable("AiKnowledge");
                entity.HasKey(k => k.Id);

                entity.Property(k => k.CompanyId).IsRequired();
                entity.Property(k => k.UserId).IsRequired();
                entity.Property(k => k.AiAssistantId).IsRequired();
                entity.Property(k => k.ExtensionId).IsRequired();
                entity.Property(k => k.AiKnowledgeTypeId);
                entity.Property(k => k.Prop).IsRequired();
                entity.Property(k => k.Value).IsRequired();
                entity.Property(k => k.ShortDescription).HasMaxLength(500);
                entity.Property(k => k.CreatedDate).IsRequired();
                entity.Property(k => k.UpdatedDate).IsRequired();

                entity.HasOne(k => k.Company)
                    .WithMany()
                    .HasForeignKey(k => k.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(k => k.User)
                    .WithMany()
                    .HasForeignKey(k => k.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(k => k.Assistant)
                    .WithMany(a => a.AiKnowledges)
                    .HasForeignKey(k => k.AiAssistantId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(k => k.Extension)
                    .WithMany(e => e.AiKnowledges)
                    .HasForeignKey(k => k.ExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(k => k.KnowledgeType)
                    .WithMany()
                    .HasForeignKey(k => k.AiKnowledgeTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(k => k.CompanyId)
                    .HasDatabaseName("idx_AiKnowledge_CompanyId");

                entity.HasIndex(k => k.AiAssistantId)
                    .HasDatabaseName("idx_AiKnowledge_AiAssistantId");

                entity.HasIndex(k => k.ExtensionId)
                    .HasDatabaseName("idx_AiKnowledge_ExtensionId");

                entity.HasIndex(k => k.AiKnowledgeTypeId)
                    .HasDatabaseName("idx_AiKnowledge_AiKnowledgeTypeId");
            });

            // AiKnowledgeType configuration
            modelBuilder.Entity<AiKnowledgeType>(entity =>
            {
                entity.ToTable("AiKnowledgeTypes");
                entity.HasKey(t => t.Id);

                entity.Property(t => t.Type).IsRequired().HasMaxLength(50);
                entity.Property(t => t.IsBlocked).IsRequired();
                entity.Property(t => t.CreatedDate).IsRequired();
                entity.Property(t => t.UpdatedDate).IsRequired();

                entity.HasIndex(t => t.Type)
                    .IsUnique()
                    .HasDatabaseName("UQ_AiKnowledgeTypes_Type");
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
                entity.Property(m => m.InputTokenLimit);
                entity.Property(m => m.OutputTokenLimit);
                entity.Property(m => m.ContextWindow);
                entity.Property(m => m.InputPrice).HasPrecision(10, 6);
                entity.Property(m => m.OutputPrice).HasPrecision(10, 6);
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

            // AiSetting configuration
            modelBuilder.Entity<AiSetting>(entity =>
            {
                entity.ToTable("AiSettings");
                entity.HasKey(s => s.Id);

                entity.Property(s => s.AiModelId);
                entity.Property(s => s.SettingDescription).IsRequired().HasMaxLength(500);
                entity.Property(s => s.Definition).HasMaxLength(int.MaxValue);
                entity.Property(s => s.Value).HasMaxLength(50);
                entity.Property(s => s.IsBlocked).IsRequired();
                entity.Property(s => s.CreatedDate).IsRequired();
                entity.Property(s => s.UpdatedDate).IsRequired();

                entity.HasIndex(s => s.AiModelId)
                    .HasDatabaseName("IX_AiSettings_AiModelId");

                entity.HasOne(s => s.AiModel)
                    .WithMany(m => m.AiSettings)
                    .HasForeignKey(s => s.AiModelId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // AiProviderSetting configuration
            modelBuilder.Entity<AiProviderSetting>(entity =>
            {
                entity.ToTable("AiProviderSettings");
                entity.HasKey(ps => ps.Id);

                entity.Property(ps => ps.AiProviderId).IsRequired();
                entity.Property(ps => ps.SettingId).IsRequired();
                entity.Property(ps => ps.CreatedDate).IsRequired();
                entity.Property(ps => ps.UpdatedDate).IsRequired();

                entity.HasOne(ps => ps.AiProvider)
                    .WithMany(p => p.AiProviderSettings)
                    .HasForeignKey(ps => ps.AiProviderId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(ps => ps.AiSetting)
                    .WithMany(s => s.AiProviderSettings)
                    .HasForeignKey(ps => ps.SettingId)
                    .OnDelete(DeleteBehavior.Restrict);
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

                // AiMessage -> AiAssistant
                entity.HasOne(m => m.Assistant)
                    .WithMany(a => a.AiMessages)
                    .HasForeignKey(m => m.AssistantId)
                    .OnDelete(DeleteBehavior.Restrict);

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

            // UserCompany relationships
            modelBuilder.Entity<UserCompany>()
                .HasOne(uc => uc.User)
                .WithMany(u => u.UserCompanies)
                .HasForeignKey(uc => uc.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserCompany>()
                .HasOne(uc => uc.Country)
                .WithMany(co => co.UserCompanies)
                .HasForeignKey(uc => uc.CountryId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserCompany>()
                .HasOne(uc => uc.City)
                .WithMany(c => c.UserCompanies)
                .HasForeignKey(uc => uc.CityId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserCompany>()
                .HasOne(uc => uc.District)
                .WithMany(d => d.UserCompanies)
                .HasForeignKey(uc => uc.DistrictId)
                .OnDelete(DeleteBehavior.Restrict);

            // UserInvoice relationships
            modelBuilder.Entity<UserInvoice>()
                .HasOne(ui => ui.User)
                .WithMany(u => u.UserInvoices)
                .HasForeignKey(ui => ui.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserInvoice>()
                .HasOne(ui => ui.UserCompany)
                .WithMany(uc => uc.UserInvoices)
                .HasForeignKey(ui => ui.UserCompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            // UserInvoice -> InvoiceType (legacy, removed)

            modelBuilder.Entity<UserInvoice>()
                .HasOne(ui => ui.Country)
                .WithMany(co => co.UserInvoices)
                .HasForeignKey(ui => ui.CountryId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserInvoice>()
                .HasOne(ui => ui.City)
                .WithMany(c => c.UserInvoices)
                .HasForeignKey(ui => ui.CityId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserInvoice>()
                .HasOne(ui => ui.District)
                .WithMany(d => d.UserInvoices)
                .HasForeignKey(ui => ui.DistrictId)
                .OnDelete(DeleteBehavior.Restrict);

            // UserRequest relationships
            modelBuilder.Entity<UserRequest>()
                .HasOne(ur => ur.User)
                .WithMany(u => u.UserRequests)
                .HasForeignKey(ur => ur.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserRequest>()
                .HasOne(ur => ur.AssignedUser)
                .WithMany(u => u.AssignedUserRequests)
                .HasForeignKey(ur => ur.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserRequest>()
                .HasOne(ur => ur.Category)
                .WithMany(rc => rc.UserRequests)
                .HasForeignKey(ur => ur.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserRequest>()
                .HasOne(ur => ur.Status)
                .WithMany(rs => rs.UserRequests)
                .HasForeignKey(ur => ur.StatusId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserRequest>()
                .HasOne(ur => ur.Priority)
                .WithMany(rp => rp.UserRequests)
                .HasForeignKey(ur => ur.PriorityId)
                .OnDelete(DeleteBehavior.Restrict);

            // UserRequestMessage relationships
            modelBuilder.Entity<UserRequestMessage>()
                .HasOne(m => m.Request)
                .WithMany(ur => ur.Messages)
                .HasForeignKey(m => m.RequestId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserRequestMessage>()
                .HasOne(m => m.SenderUser)
                .WithMany(u => u.UserRequestMessages)
                .HasForeignKey(m => m.SenderUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ══════════════════════════════════════════════════════════════════════════════
            // PRODUCT & PRODUCT EMBEDDING CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════



            // ══════════════════════════════════════════════════════════════════════════════
            // PROMPT CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<Prompt>(entity =>
            {
                entity.ToTable("Prompts");
                entity.HasKey(p => p.Id);

                entity.Property(p => p.PromtTypeId);
                entity.Property(p => p.PromptText).IsRequired();
                entity.Property(p => p.ShortDescription).HasMaxLength(100);
                entity.Property(p => p.Order).IsRequired();
                entity.Property(p => p.IsFirst).IsRequired();
                entity.Property(p => p.UserId);
                entity.Property(p => p.CompanyId);
                entity.Property(p => p.CreatedDate).IsRequired();
                entity.Property(p => p.UpdatedDate).IsRequired();

                entity.HasOne(p => p.User)
                    .WithMany()
                    .HasForeignKey(p => p.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(p => p.Company)
                    .WithMany()
                    .HasForeignKey(p => p.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // PROMPT AI ASSISTANT CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<PromptAiAssistant>(entity =>
            {
                entity.ToTable("PromptAiAssistants");
                entity.HasKey(pa => pa.Id);

                entity.Property(pa => pa.PromptId).IsRequired();
                entity.Property(pa => pa.AiAssistantId).IsRequired();
                entity.Property(pa => pa.Order).IsRequired();
                entity.Property(pa => pa.IsFirst).IsRequired();
                entity.Property(pa => pa.UserId);
                entity.Property(pa => pa.CompanyId);
                entity.Property(pa => pa.CreatedDate).IsRequired();
                entity.Property(pa => pa.UpdatedDate).IsRequired();

                // Unique constraint on PromptId + AiAssistantId
                entity.HasIndex(pa => new { pa.PromptId, pa.AiAssistantId })
                    .IsUnique()
                    .HasDatabaseName("UQ_PromptAiAssistants_PromptId_AiAssistantId");

                // Relationship with Prompt
                entity.HasOne(pa => pa.Prompt)
                    .WithMany(p => p.PromptAiAssistants)
                    .HasForeignKey(pa => pa.PromptId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Relationship with AiAssistant
                entity.HasOne(pa => pa.AiAssistant)
                    .WithMany(a => a.PromptAiAssistants)
                    .HasForeignKey(pa => pa.AiAssistantId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Relationship with User
                entity.HasOne(pa => pa.User)
                    .WithMany()
                    .HasForeignKey(pa => pa.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Relationship with Company
                entity.HasOne(pa => pa.Company)
                    .WithMany()
                    .HasForeignKey(pa => pa.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Indexes
                entity.HasIndex(pa => pa.PromptId)
                    .HasDatabaseName("idx_PromptAiAssistants_PromptId");

                entity.HasIndex(pa => pa.AiAssistantId)
                    .HasDatabaseName("idx_PromptAiAssistants_AiAssistantId");
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // PROMPT TYPE CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<PromptType>(entity =>
            {
                entity.ToTable("PromptTypes");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Type).IsRequired().HasMaxLength(50);
                entity.Property(e => e.IsBlocked).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.Type)
                    .HasDatabaseName("idx_PromptTypes_Type");

                entity.HasIndex(e => e.IsBlocked)
                    .HasDatabaseName("idx_PromptTypes_IsBlocked");
            });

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
                entity.Property(e => e.NeighbourhoodId).HasColumnName("NeighborhoodId");

                entity.HasOne(e => e.Country)
                    .WithMany()
                    .HasForeignKey(e => e.CountryId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.City)
                    .WithMany()
                    .HasForeignKey(e => e.CityId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.District)
                    .WithMany()
                    .HasForeignKey(e => e.DistrictId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Neighbourhood)
                    .WithMany()
                    .HasForeignKey(e => e.NeighbourhoodId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.Name).HasDatabaseName("idx_Companies_Name");
                entity.HasIndex(e => e.TaxNumber).HasDatabaseName("idx_Companies_TaxNumber");
                entity.HasIndex(e => e.NeighbourhoodId).HasDatabaseName("idx_Companies_NeighbourhoodId");
            });

            // ==============================================================================
            // COMPANY SETTING CONFIGURATION
            // ==============================================================================

            modelBuilder.Entity<CompanySetting>(entity =>
            {
                entity.ToTable("CompanySettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.IsTwoFactorAuthEnabled).IsRequired();
                entity.Property(e => e.IsAutoReplyEnabled).IsRequired();
                entity.Property(e => e.IsUseWorkHours).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.WorkHoursStart).IsRequired(false);
                entity.Property(e => e.WorkHoursEnd).IsRequired(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany(c => c.CompanySettings)
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .IsUnique()
                    .HasDatabaseName("UQ_CompanySettings_CompanyId");
            });

            // ======================================================================
            // COMPANY EXTENSION CONFIGURATION
            // ======================================================================

            modelBuilder.Entity<ExtensionDefinition>(entity =>
            {
                entity.ToTable("ExtensionDefinitions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Category).IsRequired().HasMaxLength(50);
                entity.Property(e => e.PhotoUrl).HasMaxLength(600);
                entity.Property(e => e.Mention).HasMaxLength(500);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.Code)
                    .IsUnique()
                    .HasDatabaseName("UQ_ExtensionDefinitions_Code");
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

                entity.HasIndex(e => new { e.ExtensionId, e.IsActive, e.SortOrder })
                    .HasDatabaseName("idx_ExtensionSettingDefinitions_ExtensionId_IsActive_SortOrder");
            });

            modelBuilder.Entity<CompanyExtension>(entity =>
            {
                entity.ToTable("CompanyExtensions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ExtensionId).IsRequired();
                entity.Property(e => e.IsEnabled).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.Priority).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany(c => c.CompanyExtensions)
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
                    .WithMany(c => c.CompanyExtensionSettings)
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

            modelBuilder.Entity<ConversationMessageExtension>(entity =>
            {
                entity.ToTable("ConversationMessageExtensions");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.MessageId).IsRequired();
                entity.Property(e => e.ExtensionId).IsRequired();
                entity.Property(e => e.MentionText).IsRequired().HasMaxLength(80);
                entity.Property(e => e.MentionOrder).IsRequired();
                entity.Property(e => e.StartIndex);
                entity.Property(e => e.Length);
                entity.Property(e => e.SelectionSource).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Confidence).HasColumnType("decimal(5,2)");
                entity.Property(e => e.IsPrimary).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Message)
                    .WithMany(m => m.MessageExtensions)
                    .HasForeignKey(e => e.MessageId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Extension)
                    .WithMany(e => e.ConversationMessageExtensions)
                    .HasForeignKey(e => e.ExtensionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.MessageId, e.MentionOrder })
                    .HasDatabaseName("idx_ConversationMessageExtensions_MessageId_MentionOrder");

                entity.HasIndex(e => new { e.MessageId, e.ExtensionId, e.MentionOrder })
                    .IsUnique()
                    .HasDatabaseName("UQ_ConversationMessageExtensions_MessageId_ExtensionId_MentionOrder");
            });

            modelBuilder.Entity<ConversationToolCall>(entity =>
            {
                entity.ToTable("ConversationToolCalls");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ConversationMessageExtensionId).IsRequired();
                entity.Property(e => e.ToolName).IsRequired().HasMaxLength(120);
                entity.Property(e => e.RequestJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.ResponseJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(30);
                entity.Property(e => e.LatencyMs);
                entity.Property(e => e.ErrorCode).HasMaxLength(80);
                entity.Property(e => e.ErrorMessage).HasMaxLength(1000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.ConversationMessageExtension)
                    .WithMany(e => e.ToolCalls)
                    .HasForeignKey(e => e.ConversationMessageExtensionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.ConversationMessageExtensionId, e.CreatedDate })
                    .HasDatabaseName("idx_ConversationToolCalls_MessageExtensionId_CreatedDate");
            });

            // ==============================================================================
            // COMPANY NEBIM CONNECTION CONFIGURATION
            // ==============================================================================

            modelBuilder.Entity<CompanyNebimConnection>(entity =>
            {
                entity.ToTable("CompanyNebimConnections");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ConnectionString).IsRequired().HasMaxLength(1024);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.CompanyId, e.IsActive })
                    .HasDatabaseName("idx_CompanyNebimConnections_CompanyId_IsActive");
            });

            modelBuilder.Entity<NebimMissingToolRequest>(entity =>
            {
                entity.ToTable("NebimMissingToolRequests");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ConversationId).IsRequired();
                entity.Property(e => e.UserMessageId).IsRequired();
                entity.Property(e => e.UserId);
                entity.Property(e => e.AssistantId);
                entity.Property(e => e.RequestText).IsRequired().HasMaxLength(4000);
                entity.Property(e => e.MatchedCategoryNamesJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.CandidateToolNamesJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.ReasonCode).IsRequired().HasMaxLength(100);
                entity.Property(e => e.IsResolved).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("IX_NebimMissingToolRequests_CompanyId");

                entity.HasIndex(e => e.ConversationId)
                    .HasDatabaseName("IX_NebimMissingToolRequests_ConversationId");

                entity.HasIndex(e => e.UserMessageId)
                    .IsUnique()
                    .HasDatabaseName("UX_NebimMissingToolRequests_UserMessageId");

                entity.HasIndex(e => new { e.IsResolved, e.CreatedDate })
                    .HasDatabaseName("IX_NebimMissingToolRequests_IsResolved_CreatedDate");
            });

            modelBuilder.Entity<NebimCustomQueryExecutionLog>(entity =>
            {
                entity.ToTable("NebimCustomQueryExecutionLogs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ConversationId).IsRequired();
                entity.Property(e => e.UserId);
                entity.Property(e => e.AssistantId);
                entity.Property(e => e.ToolName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.RouteType).IsRequired().HasMaxLength(30);
                entity.Property(e => e.RequestText).IsRequired().HasMaxLength(4000);
                entity.Property(e => e.TableName).HasMaxLength(256);
                entity.Property(e => e.PlanJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.SqlQuery).HasMaxLength(int.MaxValue);
                entity.Property(e => e.ResponseJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.DurationMs);
                entity.Property(e => e.RowCount);
                entity.Property(e => e.IsSuccess).IsRequired();
                entity.Property(e => e.ErrorMessage).HasMaxLength(2000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("IX_NebimCustomQueryExecutionLogs_CompanyId");

                entity.HasIndex(e => e.ConversationId)
                    .HasDatabaseName("IX_NebimCustomQueryExecutionLogs_ConversationId");

                entity.HasIndex(e => new { e.IsSuccess, e.CreatedDate })
                    .HasDatabaseName("IX_NebimCustomQueryExecutionLogs_IsSuccess_CreatedDate");
            });

            modelBuilder.Entity<NebimQuery>(entity =>
            {
                entity.ToTable("NebimQueries");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId);
                entity.Property(e => e.QueryKey).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ToolName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.ToolDescription).IsRequired().HasMaxLength(1000);
                entity.Property(e => e.QueryText).IsRequired().HasMaxLength(int.MaxValue);
                entity.Property(e => e.ResultMode).IsRequired().HasMaxLength(30);
                entity.Property(e => e.RouteType).IsRequired().HasMaxLength(30);
                entity.Property(e => e.SchemaJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.ExamplePrompt).HasMaxLength(500);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.IsReadOnly).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.TimeoutSeconds).IsRequired().HasDefaultValue(30);
                entity.Property(e => e.MaxRows);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.QueryKey, e.CompanyId })
                    .IsUnique()
                    .HasDatabaseName("UX_NebimQueries_QueryKey_CompanyId");

                entity.HasIndex(e => new { e.ToolName, e.CompanyId })
                    .IsUnique()
                    .HasDatabaseName("UX_NebimQueries_ToolName_CompanyId");
            });

            modelBuilder.Entity<NebimQueryCategory>(entity =>
            {
                entity.ToTable("NebimQueryCategories");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.Keywords).HasMaxLength(1000);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasIndex(e => e.Name)
                    .IsUnique()
                    .HasDatabaseName("UX_NebimQueryCategories_Name");
            });

            modelBuilder.Entity<NebimQueryCategoryMap>(entity =>
            {
                entity.ToTable("NebimQueryCategoryMaps");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NebimQueryId).IsRequired();
                entity.Property(e => e.NebimQueryCategoryId).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.NebimQuery)
                    .WithMany(q => q.CategoryMappings)
                    .HasForeignKey(e => e.NebimQueryId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.NebimQueryCategory)
                    .WithMany(c => c.QueryMappings)
                    .HasForeignKey(e => e.NebimQueryCategoryId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.NebimQueryId, e.NebimQueryCategoryId })
                    .IsUnique()
                    .HasDatabaseName("UX_NebimQueryCategoryMaps_Query_Category");

                entity.HasIndex(e => new { e.NebimQueryCategoryId, e.NebimQueryId })
                    .HasDatabaseName("IX_NebimQueryCategoryMaps_Category_Query");
            });

            modelBuilder.Entity<NebimQueryParameter>(entity =>
            {
                entity.ToTable("NebimQueryParameters");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.NebimQueryId).IsRequired();
                entity.Property(e => e.ParameterName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.JsonName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.DataType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Description).IsRequired().HasMaxLength(500);
                entity.Property(e => e.IsRequired).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.DefaultValue).HasMaxLength(200);
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.NebimQuery)
                    .WithMany(q => q.Parameters)
                    .HasForeignKey(e => e.NebimQueryId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(e => new { e.NebimQueryId, e.ParameterName })
                    .IsUnique()
                    .HasDatabaseName("UX_NebimQueryParameters_Query_Param");
            });

            modelBuilder.Entity<NebimQueryExecutionLog>(entity =>
            {
                entity.ToTable("NebimQueryExecutionLogs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.ConversationId);
                entity.Property(e => e.NebimQueryId).IsRequired();
                entity.Property(e => e.ToolName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.QueryKey).IsRequired().HasMaxLength(100);
                entity.Property(e => e.RouteType).IsRequired().HasMaxLength(30);
                entity.Property(e => e.RequestJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.ResponseJson).HasMaxLength(int.MaxValue);
                entity.Property(e => e.DurationMs);
                entity.Property(e => e.RowCount);
                entity.Property(e => e.IsSuccess).IsRequired();
                entity.Property(e => e.ErrorMessage).HasMaxLength(2000);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.NebimQuery)
                    .WithMany()
                    .HasForeignKey(e => e.NebimQueryId)
                    .OnDelete(DeleteBehavior.Restrict);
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
                    .WithMany(s => s.ConversationSegments)
                    .HasForeignKey(e => e.SegmentId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Company)
                    .WithMany(c => c.ConversationSegments)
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
                    .WithMany(c => c.ConversationListDescriptions)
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
                entity.Property(e => e.Endpoint).HasMaxLength(500);
                entity.Property(e => e.Model).HasMaxLength(100);
                entity.Property(e => e.IsSuccess).IsRequired();
                entity.Property(e => e.ErrorMessage).HasMaxLength(500);
                entity.Property(e => e.CostUsd).HasPrecision(18, 8);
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

                entity.HasOne(e => e.Assistant)
                    .WithMany()
                    .HasForeignKey(e => e.AssistantId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_AiRequestLogs_CompanyId");

                entity.HasIndex(e => e.UserId)
                    .HasDatabaseName("idx_AiRequestLogs_UserId");

                entity.HasIndex(e => e.ConversationId)
                    .HasDatabaseName("idx_AiRequestLogs_ConversationId");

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

            // ══════════════════════════════════════════════════════════════════════════════
            // SUBSCRIPTION MANAGEMENT CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<Plan>(entity =>
            {
                entity.ToTable("Plans");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).IsRequired().HasMaxLength(500);
                entity.Property(e => e.PriceMonthly).IsRequired().HasPrecision(18, 2);
                entity.Property(e => e.PriceYearly).IsRequired().HasPrecision(18, 2);
                entity.Property(e => e.MaxMessageCount).IsRequired();
                entity.Property(e => e.MaxConnectedWebsites).IsRequired();
                entity.Property(e => e.MaxUserCount).IsRequired();
                entity.Property(e => e.MaxConnectedSocialMediaAccountCount).IsRequired();
                entity.Property(e => e.SortOrder).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();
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
                entity.Property(e => e.SubscriptionId).IsRequired();
                entity.Property(e => e.Amount).IsRequired().HasPrecision(18, 2);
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

                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_SubscriptionPayments_CompanyId");
                entity.HasIndex(e => e.SubscriptionId).HasDatabaseName("idx_SubscriptionPayments_SubscriptionId");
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
            // TEAM USER CONFIGURATION
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<TeamUser>(entity =>
            {
                entity.ToTable("TeamUsers");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.TeamId).IsRequired();
                entity.Property(e => e.UserId).IsRequired();
                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.IsActive).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Team)
                    .WithMany(t => t.TeamUsers)
                    .HasForeignKey(e => e.TeamId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.User)
                    .WithMany(u => u.TeamUsers)
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Company)
                    .WithMany(c => c.TeamUsers)
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.TeamId, e.UserId })
                    .IsUnique()
                    .HasDatabaseName("UQ_TeamUsers_TeamId_UserId");

                entity.HasIndex(e => e.TeamId)
                    .HasDatabaseName("idx_TeamUsers_TeamId");

                entity.HasIndex(e => e.UserId)
                    .HasDatabaseName("idx_TeamUsers_UserId");

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_TeamUsers_CompanyId");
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

                entity.HasOne(e => e.Team)
                    .WithMany()
                    .HasForeignKey(e => e.TeamId)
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

            modelBuilder.Entity<QdrantSetting>(entity =>
            {
                entity.ToTable("QdrantSettings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.Host).IsRequired().HasMaxLength(500);
                entity.Property(e => e.Port).IsRequired();
                entity.Property(e => e.ApiKey).IsRequired().HasMaxLength(500);
                entity.Property(e => e.UseHttps).IsRequired();
                entity.Property(e => e.CollectionName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.EmbeddingDimension).IsRequired();
                entity.Property(e => e.IsActive).IsRequired();
                entity.Property(e => e.IsBlocked).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();
            });

            // ══════════════════════════════════════════════════════════════════════════════
            // QDRANT COLLECTION CONFIGURATION (CompanyId bazlı collection takibi)
            // ══════════════════════════════════════════════════════════════════════════════

            modelBuilder.Entity<QdrantCollection>(entity =>
            {
                entity.ToTable("QdrantCollections");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.CollectionName).IsRequired().HasMaxLength(300);
                entity.Property(e => e.CollectionType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.EmbeddingDimension).IsRequired().HasDefaultValue(512);
                entity.Property(e => e.PointCount).IsRequired().HasDefaultValue(0L);
                entity.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                entity.Property(e => e.IsBlocked).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany(c => c.QdrantCollections)
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Bir şirketin aynı tipte sadece bir collection'ı olabilir
                entity.HasIndex(e => new { e.CompanyId, e.CollectionType })
                    .IsUnique()
                    .HasDatabaseName("UQ_QdrantCollections_CompanyId_CollectionType");

                // CollectionName Qdrant'ta unique olmalı
                entity.HasIndex(e => e.CollectionName)
                    .IsUnique()
                    .HasDatabaseName("UQ_QdrantCollections_CollectionName");

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_QdrantCollections_CompanyId");

                entity.HasIndex(e => e.IsActive)
                    .HasDatabaseName("idx_QdrantCollections_IsActive");
            });

            base.OnModelCreating(modelBuilder);
        }
    }
}



