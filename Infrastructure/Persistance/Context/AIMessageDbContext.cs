using Microsoft.EntityFrameworkCore;
using Domain.Entities;
using IntegrationEntity = Domain.Entities.Integration;

namespace Persistance.Context
{
    public class AIMessageDbContext : DbContext
    {
        public AIMessageDbContext(DbContextOptions<AIMessageDbContext> options) : base(options)
        {
        }

        public DbSet<IntegrationEntity> Integrations { get; set; }
        public DbSet<IntegrationUser> IntegrationUsers { get; set; }
        public DbSet<IntegrationProperty> IntegrationProperties { get; set; }
        public DbSet<City> Cities { get; set; }
        public DbSet<Country> Countries { get; set; }
        public DbSet<District> Districts { get; set; }
        public DbSet<Neighbourhood> Neighbourhoods { get; set; }
        public DbSet<InvoiceType> InvoiceTypes { get; set; }
        public DbSet<Item> Items { get; set; }
        public DbSet<ItemDescription> ItemDescriptions { get; set; }
        public DbSet<ItemPrice> ItemPrices { get; set; }
        public DbSet<ItemPriceType> ItemPriceTypes { get; set; }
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
        public DbSet<SocialMediaAccount> SocialMediaAccounts { get; set; }
        public DbSet<UserSocialMediaAccount> UserSocialMediaAccounts { get; set; }
        public DbSet<UserSocialMediaAccountProperty> UserSocialMediaAccountProperties { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<AiAssistant> AiAssistants { get; set; }
        public DbSet<AiKnowledge> AiKnowledge { get; set; }
        public DbSet<AiKnowledgeType> AiKnowledgeTypes { get; set; }
        public DbSet<AiMessage> AiMessages { get; set; }
        public DbSet<AiModel> AiModels { get; set; }
        public DbSet<AiProvider> AiProviders { get; set; }
        public DbSet<AiSetting> AiSettings { get; set; }
        public DbSet<AiProviderSetting> AiProviderSettings { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Conversation> Conversations { get; set; }
        public DbSet<ConversationType> ConversationTypes { get; set; }
        public DbSet<AppLog> AppLogs { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<ProductEmbedding> ProductEmbeddings { get; set; }
        public DbSet<Prompt> Prompts { get; set; }
        public DbSet<PromptAiAssistant> PromptAiAssistants { get; set; }
        public DbSet<IntegrationType> IntegrationTypes { get; set; }
        public DbSet<IntegrationConnectionType> IntegrationConnectionTypes { get; set; }
        public DbSet<IntegrationConnection> IntegrationConnections { get; set; }
        public DbSet<UserIntegrationUserSocialMediaAccount> UserIntegrationUserSocialMediaAccounts { get; set; }
        public DbSet<CustomerType> CustomerTypes { get; set; }
        public DbSet<ContactType> ContactTypes { get; set; }
        public DbSet<AddressType> AddressTypes { get; set; }
        public DbSet<TaxOffice> TaxOffices { get; set; }
        public DbSet<CustomerDescription> CustomerDescriptions { get; set; }
        public DbSet<CustomerAddress> CustomerAddresses { get; set; }
        public DbSet<CustomerContact> CustomerContacts { get; set; }
        public DbSet<Tag> Tags { get; set; }
        public DbSet<ConversationTag> ConversationTags { get; set; }
        public DbSet<ConversationNote> ConversationNotes { get; set; }

        // Order Management
        public DbSet<OrderStatus> OrderStatuses { get; set; }
        public DbSet<PaymentType> PaymentTypes { get; set; }
        public DbSet<PaymentStatus> PaymentStatuses { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<OrderPayment> OrderPayments { get; set; }

        // Company
        public DbSet<Company> Companies { get; set; }
        public DbSet<CompanySetting> CompanySettings { get; set; }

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

        // Integration Customers
        public DbSet<IntegrationCustomer> IntegrationCustomers { get; set; }

        // Subscription Management
        public DbSet<Plan> Plans { get; set; }
        public DbSet<Subscription> Subscriptions { get; set; }
        public DbSet<SubscriptionPayment> SubscriptionPayments { get; set; }
        public DbSet<SubscriptionUsage> SubscriptionUsages { get; set; }

        // AI Request Logs
        public DbSet<AiRequestLog> AiRequestLogs { get; set; }

        // Feed Sync Jobs
        public DbSet<FeedSyncJob> FeedSyncJobs { get; set; }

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

            modelBuilder.Entity<IntegrationEntity>(entity =>
            {
                entity.ToTable("Integrations");
                entity.Property(i => i.PhotoUrl).HasMaxLength(500);
            });

            // IntegrationUser configuration
            modelBuilder.Entity<IntegrationUser>(entity =>
            {
                entity.ToTable("IntegrationUsers");
                entity.HasKey(iu => iu.Id);

                entity.Property(iu => iu.IntegrationId).IsRequired();
                entity.Property(iu => iu.UserId).IsRequired();
                entity.Property(iu => iu.IsBlocked).IsRequired();

                entity.HasOne(iu => iu.Integration)
                    .WithMany(i => i.IntegrationUsers)
                    .HasForeignKey(iu => iu.IntegrationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(iu => iu.User)
                    .WithMany(u => u.IntegrationUsers)
                    .HasForeignKey(iu => iu.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(iu => iu.Company)
                    .WithMany(c => c.IntegrationUsers)
                    .HasForeignKey(iu => iu.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(iu => iu.IntegrationId)
                    .HasDatabaseName("idx_IntegrationUsers_IntegrationId");

                entity.HasIndex(iu => iu.UserId)
                    .HasDatabaseName("idx_IntegrationUsers_UserId");

                entity.HasIndex(iu => iu.CompanyId)
                    .HasDatabaseName("idx_IntegrationUsers_CompanyId");
            });

            // IntegrationProperty configuration
            modelBuilder.Entity<IntegrationProperty>(entity =>
            {
                entity.ToTable("IntegrationProperties");
                entity.HasKey(ip => ip.Id);

                entity.Property(ip => ip.UserId).IsRequired();
                entity.Property(ip => ip.CompanyId).IsRequired();
                entity.Property(ip => ip.Key).IsRequired().HasMaxLength(100);
                entity.Property(ip => ip.Value).IsRequired().HasMaxLength(500);
                entity.Property(ip => ip.IsBlocked).IsRequired();

                entity.HasOne(ip => ip.User)
                    .WithMany(u => u.IntegrationProperties)
                    .HasForeignKey(ip => ip.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(ip => ip.IntegrationUser)
                    .WithMany(iu => iu.IntegrationProperties)
                    .HasForeignKey(ip => ip.IntegrationUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(ip => ip.Company)
                    .WithMany(c => c.IntegrationProperties)
                    .HasForeignKey(ip => ip.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(ip => ip.UserId)
                    .HasDatabaseName("idx_IntegrationProperties_UserId");

                entity.HasIndex(ip => ip.IntegrationUserId)
                    .HasDatabaseName("idx_IntegrationProperties_IntegrationUserId");

                entity.HasIndex(ip => ip.CompanyId)
                    .HasDatabaseName("idx_IntegrationProperties_CompanyId");
            });

            modelBuilder.Entity<City>().ToTable("Cities");
            modelBuilder.Entity<Country>().ToTable("Countries");
            modelBuilder.Entity<District>().ToTable("Districts");
            modelBuilder.Entity<InvoiceType>().ToTable("InvoiceTypes");
            modelBuilder.Entity<Item>().ToTable("Items");
            modelBuilder.Entity<ItemDescription>().ToTable("ItemDescriptions");
            modelBuilder.Entity<ItemPrice>().ToTable("ItemPrices");
            modelBuilder.Entity<ItemPriceType>().ToTable("ItemPriceTypes");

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
            modelBuilder.Entity<SocialMediaAccount>(entity =>
            {
                entity.ToTable("SocialMediaAccounts");
                entity.Property(a => a.PhotoUrl).HasMaxLength(500);
            });
            modelBuilder.Entity<UserSocialMediaAccount>(entity =>
            {
                entity.ToTable("UserSocialMediaAccounts");
                entity.Property(e => e.CompanyId).IsRequired();
                entity.HasOne(e => e.Company)
                    .WithMany(c => c.UserSocialMediaAccounts)
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<UserSocialMediaAccountProperty>().ToTable("UserSocialMediaAccountsProperties");
            modelBuilder.Entity<Message>().ToTable("Messages");
            modelBuilder.Entity<AiAssistant>().ToTable("AiAssistants");
            modelBuilder.Entity<AiMessage>().ToTable("AiMessages");
            modelBuilder.Entity<AiModel>().ToTable("AiModels");
            modelBuilder.Entity<AiProvider>().ToTable("AiProviders");
            modelBuilder.Entity<AiSetting>().ToTable("AiSettings");
            modelBuilder.Entity<AiProviderSetting>().ToTable("AiProviderSettings");

            // Customer configuration
            modelBuilder.Entity<Customer>(entity =>
            {
                entity.ToTable("Customers");
                entity.HasKey(c => c.Id);

                entity.Property(c => c.UserId).IsRequired();
                entity.Property(c => c.SocialMediaAccountId).IsRequired();
                entity.Property(c => c.CompanyId).IsRequired();
                entity.Property(c => c.CustomerTypeId).IsRequired();
                entity.Property(c => c.PlatformAccountId).IsRequired().HasMaxLength(255);
                entity.Property(c => c.PlatformUsername).IsRequired().HasMaxLength(255);
                entity.Property(c => c.PlatformName).IsRequired().HasMaxLength(255);
                entity.Property(c => c.Status).IsRequired();
                entity.Property(c => c.IsBlocked).IsRequired();
                entity.Property(c => c.CreatedDate).IsRequired();
                entity.Property(c => c.UpdatedDate).IsRequired();

                entity.HasOne(c => c.User)
                    .WithMany()
                    .HasForeignKey(c => c.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.Company)
                    .WithMany(co => co.Customers)
                    .HasForeignKey(c => c.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.CustomerType)
                    .WithMany(ct => ct.Customers)
                    .HasForeignKey(c => c.CustomerTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.SocialMediaAccount)
                    .WithMany()
                    .HasForeignKey(c => c.SocialMediaAccountId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(c => c.UserId)
                    .HasDatabaseName("idx_Customers_UserId");

                entity.HasIndex(c => c.CompanyId)
                    .HasDatabaseName("idx_Customers_CompanyId");

                entity.HasIndex(c => c.CustomerTypeId)
                    .HasDatabaseName("idx_Customers_CustomerTypeId");

                entity.HasIndex(c => c.SocialMediaAccountId)
                    .HasDatabaseName("idx_Customers_SocialMediaAccountId");

                entity.HasIndex(c => c.PlatformAccountId)
                    .HasDatabaseName("idx_Customers_PlatformAccountId");
            });

                        // Conversation configuration
                                    modelBuilder.Entity<Conversation>(entity =>
                                    {
                                        entity.ToTable("Conversations");
                                        entity.HasKey(c => c.Id);

                                        entity.Property(c => c.UserIntegrationUserSocialMediaAccountId).IsRequired();
                                        entity.Property(c => c.CustomerId).IsRequired();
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

                                        entity.HasOne(c => c.UserIntegrationUserSocialMediaAccount)
                                            .WithMany()
                                            .HasForeignKey(c => c.UserIntegrationUserSocialMediaAccountId)
                                            .OnDelete(DeleteBehavior.Restrict);

                                        entity.HasOne(c => c.Customer)
                                            .WithMany()
                                            .HasForeignKey(c => c.CustomerId)
                                            .OnDelete(DeleteBehavior.Restrict);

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

                                        entity.HasIndex(c => c.UserIntegrationUserSocialMediaAccountId)
                                            .HasDatabaseName("idx_Conversations_UserIntegrationUserSocialMediaAccountId");

                                        entity.HasIndex(c => c.CustomerId)
                                            .HasDatabaseName("idx_Conversations_CustomerId");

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
            modelBuilder.Entity<IntegrationType>(entity =>
            {
                entity.ToTable("IntegrationTypes");
                entity.HasKey(t => t.Id);

                entity.Property(t => t.IntegrationTypeCode).IsRequired().HasMaxLength(50);
                entity.Property(t => t.Name).IsRequired().HasMaxLength(100);
                entity.Property(t => t.Description).HasMaxLength(500);
                entity.Property(t => t.IsBlocked).IsRequired();
                entity.Property(t => t.CreatedDate).IsRequired();
                entity.Property(t => t.UpdatedDate).IsRequired();

                entity.HasIndex(t => t.IntegrationTypeCode)
                    .IsUnique()
                    .HasDatabaseName("UQ_IntegrationTypes_IntegrationTypeCode");

                entity.HasIndex(t => t.IntegrationTypeCode)
                    .HasDatabaseName("idx_IntegrationTypes_IntegrationTypeCode");
            });

            // Integration configuration
            modelBuilder.Entity<IntegrationEntity>(entity =>
            {
                entity.ToTable("Integrations");
                entity.Ignore(i => i.Notifications); // Notification entity'sinde IntegrationId yok, ilişkiyi ignore et

                // Integration -> IntegrationType relationship
                entity.HasOne(i => i.IntegrationType)
                    .WithMany(t => t.Integrations)
                    .HasForeignKey(i => i.IntegrationTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(i => i.IntegrationTypeId)
                    .HasDatabaseName("idx_Integrations_IntegrationTypeId");
            });

            // IntegrationConnectionType configuration
            modelBuilder.Entity<IntegrationConnectionType>(entity =>
            {
                entity.ToTable("IntegrationConnectionTypes");
                entity.HasKey(t => t.Id);

                entity.Property(t => t.ConnectionTypeCode).IsRequired().HasMaxLength(50);
                entity.Property(t => t.Name).IsRequired().HasMaxLength(100);
                entity.Property(t => t.Description).HasMaxLength(500);
                entity.Property(t => t.IsBlocked).IsRequired();
                entity.Property(t => t.CreatedDate).IsRequired();
                entity.Property(t => t.UpdatedDate).IsRequired();

                entity.HasIndex(t => t.ConnectionTypeCode)
                    .IsUnique()
                    .HasDatabaseName("UQ_IntegrationConnectionTypes_ConnectionTypeCode");
            });

            // IntegrationConnection configuration
            modelBuilder.Entity<IntegrationConnection>(entity =>
            {
                entity.ToTable("IntegrationConnections");
                entity.HasKey(c => c.Id);

                entity.Property(c => c.UserId).IsRequired(false);
                entity.Property(c => c.CompanyId).IsRequired();
                entity.Property(c => c.IntegrationUserId).IsRequired();
                entity.Property(c => c.ConnectionTypeId).IsRequired();
                entity.Property(c => c.Name).IsRequired().HasMaxLength(100);
                entity.Property(c => c.Url).IsRequired().HasMaxLength(2000);
                entity.Property(c => c.IsBlocked).IsRequired();
                entity.Property(c => c.CreatedDate).IsRequired();
                entity.Property(c => c.UpdatedDate).IsRequired();

                entity.HasOne(c => c.User)
                    .WithMany()
                    .HasForeignKey(c => c.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.Company)
                    .WithMany(c => c.IntegrationConnections)
                    .HasForeignKey(c => c.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.IntegrationUser)
                    .WithMany()
                    .HasForeignKey(c => c.IntegrationUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.ConnectionType)
                    .WithMany(t => t.IntegrationConnections)
                    .HasForeignKey(c => c.ConnectionTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(c => c.CompanyId)
                    .HasDatabaseName("idx_IntegrationConnections_CompanyId");

                entity.HasIndex(c => c.IntegrationUserId)
                    .HasDatabaseName("idx_IntegrationConnections_IntegrationUserId");

                entity.HasIndex(c => c.ConnectionTypeId)
                    .HasDatabaseName("idx_IntegrationConnections_ConnectionTypeId");
            });

            // UserIntegrationUserSocialMediaAccount configuration
            modelBuilder.Entity<UserIntegrationUserSocialMediaAccount>(entity =>
            {
                entity.ToTable("UserIntegrationUserSocialMediaAccounts");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.CompanyId).IsRequired();
                entity.Property(x => x.IntegrationUserId).IsRequired();
                entity.Property(x => x.UserSocialMediaAccountId).IsRequired();
                entity.Property(x => x.UserId).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasIndex(x => new { x.IntegrationUserId, x.UserSocialMediaAccountId, x.UserId })
                    .IsUnique()
                    .HasDatabaseName("UQ_UserIntegrationUserSocialMediaAccounts");

                entity.HasIndex(x => x.CompanyId)
                    .HasDatabaseName("idx_UserIntegrationUserSocialMediaAccounts_CompanyId");

                entity.HasIndex(x => x.IntegrationUserId)
                    .HasDatabaseName("idx_UserIntegrationUserSocialMediaAccounts_IntegrationUserId");

                entity.HasIndex(x => x.UserSocialMediaAccountId)
                    .HasDatabaseName("idx_UserIntegrationUserSocialMediaAccounts_UserSocialMediaAccountId");

                entity.HasIndex(x => x.UserId)
                    .HasDatabaseName("idx_UserIntegrationUserSocialMediaAccounts_UserId");

                entity.HasOne(x => x.Company)
                    .WithMany(c => c.UserIntegrationUserSocialMediaAccounts)
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.IntegrationUser)
                    .WithMany(iu => iu.UserIntegrationUserSocialMediaAccounts)
                    .HasForeignKey(x => x.IntegrationUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.UserSocialMediaAccount)
                    .WithMany(usma => usma.UserIntegrationUserSocialMediaAccounts)
                    .HasForeignKey(x => x.UserSocialMediaAccountId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // CustomerType configuration
            modelBuilder.Entity<CustomerType>(entity =>
            {
                entity.ToTable("CustomerTypes");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.CustomerTypeCode).IsRequired().HasMaxLength(50);
                entity.Property(x => x.CustomerTypeDescription).HasMaxLength(500);
                entity.Property(x => x.IsActive).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasIndex(x => x.CustomerTypeCode)
                    .IsUnique()
                    .HasDatabaseName("UQ_CustomerTypes_Code");
            });

            // ContactType configuration
            modelBuilder.Entity<ContactType>(entity =>
            {
                entity.ToTable("ContactTypes");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
                entity.Property(x => x.Description).HasMaxLength(500);
                entity.Property(x => x.IsBlocked).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();
            });

            // AddressType configuration
            modelBuilder.Entity<AddressType>(entity =>
            {
                entity.ToTable("AddressTypes");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
                entity.Property(x => x.Description).HasMaxLength(500);
                entity.Property(x => x.IsBlocked).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();
            });

            // CustomerDescription configuration
            modelBuilder.Entity<CustomerDescription>(entity =>
            {
                entity.ToTable("CustomerDescriptions");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.CustomerId).IsRequired();
                entity.Property(x => x.LangCode).IsRequired().HasMaxLength(10);
                entity.Property(x => x.FirstName).IsRequired().HasMaxLength(100);
                entity.Property(x => x.LastName).HasMaxLength(100);
                entity.Property(x => x.Description).HasColumnName("CustomerDescription");
                entity.Property(x => x.TaxOfficeCode).HasMaxLength(50);
                entity.Property(x => x.IsIndividualCustomer).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasOne(x => x.Customer)
                    .WithMany(c => c.Descriptions)
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.CustomerId)
                    .HasDatabaseName("idx_CustomerDescriptions_CustomerId");
            });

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
            modelBuilder.Entity<CustomerAddress>(entity =>
            {
                entity.ToTable("CustomerAddresses");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.CustomerId).IsRequired();
                entity.Property(x => x.AddressTypeId).IsRequired();
                entity.Property(x => x.CountryId).IsRequired();
                entity.Property(x => x.CityId).IsRequired();
                entity.Property(x => x.AddressLine).IsRequired().HasMaxLength(500);
                entity.Property(x => x.PostalCode).HasMaxLength(20);
                entity.Property(x => x.IsDefault).IsRequired();
                entity.Property(x => x.IsBlocked).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasOne(x => x.Customer)
                    .WithMany(c => c.Addresses)
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.AddressType)
                    .WithMany(t => t.CustomerAddresses)
                    .HasForeignKey(x => x.AddressTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Country)
                    .WithMany()
                    .HasForeignKey(x => x.CountryId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.City)
                    .WithMany()
                    .HasForeignKey(x => x.CityId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.District)
                    .WithMany()
                    .HasForeignKey(x => x.DistrictId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.CustomerId)
                    .HasDatabaseName("idx_CustomerAddresses_CustomerId");
            });

            // CustomerContact configuration
            modelBuilder.Entity<CustomerContact>(entity =>
            {
                entity.ToTable("CustomerContacts");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.CustomerId).IsRequired();
                entity.Property(x => x.ContactTypeId).IsRequired();
                entity.Property(x => x.Value).IsRequired().HasMaxLength(250);
                entity.Property(x => x.IsDefault).IsRequired();
                entity.Property(x => x.IsBlocked).IsRequired();
                entity.Property(x => x.CreatedDate).IsRequired();
                entity.Property(x => x.UpdatedDate).IsRequired();

                entity.HasOne(x => x.Customer)
                    .WithMany(c => c.Contacts)
                    .HasForeignKey(x => x.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.ContactType)
                    .WithMany(t => t.CustomerContacts)
                    .HasForeignKey(x => x.ContactTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.CustomerId)
                    .HasDatabaseName("idx_CustomerContacts_CustomerId");
            });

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
            modelBuilder.Entity<IntegrationUser>()
                .HasOne(au => au.Integration)
                .WithMany(a => a.IntegrationUsers)
                .HasForeignKey(au => au.IntegrationId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<IntegrationUser>()
                .HasOne(au => au.User)
                .WithMany(u => u.IntegrationUsers)
                .HasForeignKey(au => au.UserId)
                .OnDelete(DeleteBehavior.Restrict);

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
            modelBuilder.Entity<UserSocialMediaAccountProperty>()
                .HasOne(smap => smap.UserSocialMediaAccount)
                .WithMany(usma => usma.UserSocialMediaAccountProperties)
                .HasForeignKey(smap => smap.UserSocialMediaAccountId)
                .OnDelete(DeleteBehavior.Restrict);
// Message configuration
            modelBuilder.Entity<Message>(entity =>
            {
                entity.ToTable("Messages");
                entity.HasKey(m => m.Id);

                entity.Property(m => m.PlatformMessageId).HasMaxLength(500);
                entity.Property(m => m.MessageContent).HasColumnName("Message");
                entity.Property(m => m.Source).HasMaxLength(255);
                entity.Property(m => m.FileType).HasMaxLength(255);
                entity.Property(m => m.IsRead).IsRequired();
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
                entity.Property(k => k.IntegrationUserId);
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

                entity.HasOne(k => k.IntegrationUser)
                    .WithMany()
                    .HasForeignKey(k => k.IntegrationUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(k => k.KnowledgeType)
                    .WithMany()
                    .HasForeignKey(k => k.AiKnowledgeTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(k => k.CompanyId)
                    .HasDatabaseName("idx_AiKnowledge_CompanyId");

                entity.HasIndex(k => k.AiAssistantId)
                    .HasDatabaseName("idx_AiKnowledge_AiAssistantId");

                entity.HasIndex(k => k.IntegrationUserId)
                    .HasDatabaseName("idx_AiKnowledge_IntegrationUserId");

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

                entity.Property(s => s.SettingDescription).IsRequired().HasMaxLength(500);
                entity.Property(s => s.Definition).HasMaxLength(int.MaxValue);
                entity.Property(s => s.Value).HasMaxLength(50);
                entity.Property(s => s.IsBlocked).IsRequired();
                entity.Property(s => s.CreatedDate).IsRequired();
                entity.Property(s => s.UpdatedDate).IsRequired();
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

            // Conversation -> Customer
            modelBuilder.Entity<Conversation>()
                .HasOne(c => c.Customer)
                .WithMany()
                .HasForeignKey(c => c.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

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
            modelBuilder.Entity<ItemDescription>()
                .HasOne(id => id.Item)
                .WithMany(i => i.ItemDescriptions)
                .HasForeignKey(id => id.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ItemPrice -> Item
            modelBuilder.Entity<ItemPrice>()
                .HasOne(ip => ip.Item)
                .WithMany(i => i.ItemPrices)
                .HasForeignKey(ip => ip.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ItemPrice -> ItemPriceType
            modelBuilder.Entity<ItemPrice>()
                .HasOne(ip => ip.PriceType)
                .WithMany(pt => pt.ItemPrices)
                .HasForeignKey(ip => ip.PriceTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            // ItemPrice.Price precision
            modelBuilder.Entity<ItemPrice>()
                .Property(ip => ip.Price)
                .HasPrecision(18, 4);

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

            modelBuilder.Entity<UserInvoice>()
                .HasOne(ui => ui.InvoiceType)
                .WithMany(it => it.UserInvoices)
                .HasForeignKey(ui => ui.InvoiceTypeId)
                .OnDelete(DeleteBehavior.Restrict);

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

            modelBuilder.Entity<Product>(entity =>
            {
                entity.ToTable("Products");
                entity.HasKey(p => p.Id);

                entity.Property(p => p.ProductCode)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(p => p.Name)
                    .IsRequired()
                    .HasMaxLength(500);

                entity.Property(p => p.Description);

                entity.Property(p => p.ImageUrl)
                    .HasMaxLength(1000);

                entity.Property(p => p.ProductUrl)
                    .HasMaxLength(1000);

                entity.Property(p => p.Brand)
                    .HasMaxLength(200);

                entity.Property(p => p.Category)
                    .HasMaxLength(500);

                entity.Property(p => p.Price)
                    .HasPrecision(18, 2);

                entity.Property(p => p.SalePrice)
                    .HasPrecision(18, 2);

                entity.Property(p => p.Currency)
                    .HasMaxLength(10)
                    .HasDefaultValue("TRY");

                entity.Property(p => p.Availability)
                    .HasMaxLength(50);

                entity.Property(p => p.Condition)
                    .HasMaxLength(50);

                entity.Property(p => p.ItemGroupId)
                    .HasMaxLength(100);

                entity.Property(p => p.Color)
                    .HasMaxLength(100);

                entity.Property(p => p.Size)
                    .HasMaxLength(50);

                entity.Property(p => p.Barcode)
                    .HasMaxLength(100);

                entity.Property(p => p.ItemCode)
                    .HasMaxLength(100);

                entity.Property(p => p.ItemIntegrationId)
                    .IsRequired();

                entity.Property(p => p.Stock)
                    .HasColumnName("Stock")
                    .HasColumnType("int")
                    .IsRequired();

                entity.Property(p => p.AdditionalImages);

                entity.Property(p => p.ContentHash)
                    .HasMaxLength(64);

                entity.Property(p => p.IsActive)
                    .IsRequired();

                entity.Property(p => p.CreatedDate).IsRequired();
                entity.Property(p => p.UpdatedDate).IsRequired();

                // Index on ProductCode for fast lookup
                entity.HasIndex(p => p.ProductCode)
                    .HasDatabaseName("IDX_Products_ProductCode");

                // Index on IntegrationUserId for filtering
                entity.HasIndex(p => p.IntegrationUserId)
                    .HasDatabaseName("IDX_Products_IntegrationUserId");

                // Index on CompanyId for filtering
                entity.HasIndex(p => p.CompanyId)
                    .HasDatabaseName("IDX_Products_CompanyId");

                // Index on Barcode for lookup
                entity.HasIndex(p => p.Barcode)
                    .HasDatabaseName("IDX_Products_Barcode");

                // Index on ItemCode for lookup
                entity.HasIndex(p => p.ItemCode)
                    .HasDatabaseName("IDX_Products_ItemCode");

                // Index on ItemIntegrationId for lookup
                entity.HasIndex(p => p.ItemIntegrationId)
                    .HasDatabaseName("IDX_Products_ItemIntegrationId");

                // Unique index: CompanyId + Barcode
                entity.HasIndex(p => new { p.CompanyId, p.Barcode })
                    .IsUnique()
                    .HasFilter("[Barcode] IS NOT NULL")
                    .HasDatabaseName("IX_Products_CompanyId_Barcode");

                // Unique index: CompanyId + ItemIntegrationId
                entity.HasIndex(p => new { p.CompanyId, p.ItemIntegrationId })
                    .IsUnique()
                    .HasFilter("[ItemIntegrationId] <> 0")
                    .HasDatabaseName("IX_Products_CompanyId_ItemIntegrationId");

                // Index on ItemGroupId
                entity.HasIndex(p => p.ItemGroupId)
                    .HasDatabaseName("IDX_Products_ItemGroupId");

                // Relationship with IntegrationUser
                entity.HasOne(p => p.IntegrationUser)
                    .WithMany()
                    .HasForeignKey(p => p.IntegrationUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Relationship with Company
                entity.HasOne(p => p.Company)
                    .WithMany()
                    .HasForeignKey(p => p.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ProductEmbedding>(entity =>
            {
                entity.ToTable("ProductEmbeddings");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.ProductId).IsRequired();
                entity.Property(e => e.CompanyId).IsRequired();

                entity.Property(e => e.QdrantPointId).IsRequired();

                entity.Property(e => e.EmbeddingDimension)
                    .IsRequired()
                    .HasDefaultValue(512);

                entity.Property(e => e.ModelVersion)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.EmbeddedAt).IsRequired();
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                // One-to-one relationship with Product
                entity.HasOne(e => e.Product)
                    .WithMany()
                    .HasForeignKey(e => e.ProductId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Relationship with Company
                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Unique constraint on ProductId
                entity.HasIndex(e => e.ProductId)
                    .IsUnique()
                    .HasDatabaseName("UQ_ProductEmbeddings_ProductId");

                // Index on CompanyId for filtering
                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("IDX_ProductEmbeddings_CompanyId");
            });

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

            modelBuilder.Entity<OrderStatus>(entity =>
            {
                entity.ToTable("OrderStatuses");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
            });

            modelBuilder.Entity<PaymentType>(entity =>
            {
                entity.ToTable("PaymentTypes");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
            });

            modelBuilder.Entity<PaymentStatus>(entity =>
            {
                entity.ToTable("PaymentStatuses");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
            });

            modelBuilder.Entity<Order>(entity =>
            {
                entity.ToTable("Orders");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.IntegrationUserId).IsRequired();
                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.UserId).IsRequired();
                entity.Property(e => e.CustomerId).IsRequired();
                entity.Property(e => e.OrderStatusId).IsRequired();
                entity.Property(e => e.ConversationId).IsRequired();

                entity.Property(e => e.IntegrationOrderNo).HasMaxLength(100);
                entity.Property(e => e.IntegrationOrderId).HasMaxLength(100);
                entity.Property(e => e.OrderDate).IsRequired();
                entity.Property(e => e.OrderTime).IsRequired();
                entity.Property(e => e.Description).HasMaxLength(200);
                entity.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(10).HasDefaultValue("TRY");

                entity.Property(e => e.IsCompleted).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.IsCancel).IsRequired().HasDefaultValue(false);
                entity.Property(e => e.IsCreatedByAgent).IsRequired().HasDefaultValue(false);

                entity.HasIndex(e => e.IntegrationOrderNo).IsUnique().HasDatabaseName("UQ_Orders_OrderNo");

                entity.HasOne(e => e.IntegrationUser)
                    .WithMany()
                    .HasForeignKey(e => e.IntegrationUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Customer)
                    .WithMany()
                    .HasForeignKey(e => e.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.OrderStatus)
                    .WithMany(s => s.Orders)
                    .HasForeignKey(e => e.OrderStatusId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.PaymentType)
                    .WithMany(p => p.Orders)
                    .HasForeignKey(e => e.PaymentTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Address)
                    .WithMany()
                    .HasForeignKey(e => e.AddressId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Conversation)
                    .WithMany()
                    .HasForeignKey(e => e.ConversationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.IntegrationUserId).HasDatabaseName("idx_Orders_IntegrationUserId");
                entity.HasIndex(e => e.CompanyId).HasDatabaseName("idx_Orders_CompanyId");
                entity.HasIndex(e => e.UserId).HasDatabaseName("idx_Orders_UserId");
                entity.HasIndex(e => e.CustomerId).HasDatabaseName("idx_Orders_CustomerId");
                entity.HasIndex(e => e.OrderStatusId).HasDatabaseName("idx_Orders_OrderStatusId");
                entity.HasIndex(e => e.OrderDate).HasDatabaseName("idx_Orders_OrderDate");
                entity.HasIndex(e => e.ConversationId).HasDatabaseName("idx_Orders_ConversationId");
            });

            modelBuilder.Entity<OrderItem>(entity =>
            {
                entity.ToTable("OrderItems");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.OrderId).IsRequired();
                entity.Property(e => e.ProductId).IsRequired();
                entity.Property(e => e.Quantity).IsRequired().HasDefaultValue(1);
                entity.Property(e => e.UnitPrice).IsRequired().HasPrecision(18, 4);
                entity.Property(e => e.DiscountRate).IsRequired().HasPrecision(5, 2).HasDefaultValue(0m);
                entity.Property(e => e.DiscountTotal).IsRequired().HasPrecision(18, 4).HasDefaultValue(0m);
                entity.Property(e => e.TaxRate).IsRequired().HasPrecision(5, 2).HasDefaultValue(0m);
                entity.Property(e => e.TaxTotal).IsRequired().HasPrecision(18, 4).HasDefaultValue(0m);
                entity.Property(e => e.TotalPrice).IsRequired().HasPrecision(18, 4);

                entity.HasOne(e => e.Order)
                    .WithMany(o => o.OrderItems)
                    .HasForeignKey(e => e.OrderId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Product)
                    .WithMany()
                    .HasForeignKey(e => e.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.OrderId).HasDatabaseName("idx_OrderItems_OrderId");
                entity.HasIndex(e => e.ProductId).HasDatabaseName("idx_OrderItems_ProductId");
            });

            modelBuilder.Entity<OrderPayment>(entity =>
            {
                entity.ToTable("OrderPayments");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Amount).HasPrecision(18, 4);
                entity.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(10).HasDefaultValue("TRY");
                entity.Property(e => e.ReferenceNo).HasMaxLength(100);
                entity.Property(e => e.Note).HasMaxLength(500);

                entity.HasOne(e => e.Order)
                    .WithMany(o => o.OrderPayments)
                    .HasForeignKey(e => e.OrderId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.PaymentType)
                    .WithMany(p => p.OrderPayments)
                    .HasForeignKey(e => e.PaymentTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.PaymentStatus)
                    .WithMany(p => p.OrderPayments)
                    .HasForeignKey(e => e.PaymentStatusId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.OrderId).HasDatabaseName("idx_OrderPayments_OrderId");
                entity.HasIndex(e => e.PaymentStatusId).HasDatabaseName("idx_OrderPayments_StatusId");
                entity.HasIndex(e => e.PaymentDate).HasDatabaseName("idx_OrderPayments_PaymentDate");
            });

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

            modelBuilder.Entity<IntegrationCustomer>(entity =>
            {
                entity.ToTable("IntegrationCustomers");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.IntegrationUserId).IsRequired();
                entity.Property(e => e.CustomerId).IsRequired();
                entity.Property(e => e.CreatedUserId).HasMaxLength(100);
                entity.Property(e => e.CreatedAddressId).HasMaxLength(100);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.IntegrationUser)
                    .WithMany()
                    .HasForeignKey(e => e.IntegrationUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Customer)
                    .WithMany()
                    .HasForeignKey(e => e.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.IntegrationUserId, e.CustomerId })
                    .IsUnique()
                    .HasDatabaseName("UQ_IntegrationCustomers");

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_IntegrationCustomers_CompanyId");

                entity.HasIndex(e => e.IntegrationUserId)
                    .HasDatabaseName("idx_IntegrationCustomers_IntegrationUserId");

                entity.HasIndex(e => e.CustomerId)
                    .HasDatabaseName("idx_IntegrationCustomers_CustomerId");
            });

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

            modelBuilder.Entity<FeedSyncJob>(entity =>
            {
                entity.ToTable("FeedSyncJobs");
                entity.HasKey(e => e.Id);

                entity.Property(e => e.CompanyId).IsRequired();
                entity.Property(e => e.FeedUrl).IsRequired().HasMaxLength(2000);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(20).HasDefaultValue("Pending");
                entity.Property(e => e.ProgressPercent).IsRequired().HasDefaultValue(0f);
                entity.Property(e => e.TotalInFeed).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.ProcessedCount).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.IndexedCount).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.NewProductCount).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.UpdatedProductCount).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.ErrorCount).IsRequired().HasDefaultValue(0);
                entity.Property(e => e.ErrorMessages);
                entity.Property(e => e.StartedAt);
                entity.Property(e => e.CompletedAt);
                entity.Property(e => e.CreatedDate).IsRequired();
                entity.Property(e => e.UpdatedDate).IsRequired();

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("idx_FeedSyncJobs_CompanyId");

                entity.HasIndex(e => e.IntegrationId)
                    .HasDatabaseName("idx_FeedSyncJobs_IntegrationId");

                entity.HasIndex(e => e.IntegrationUserId)
                    .HasDatabaseName("idx_FeedSyncJobs_IntegrationUserId");

                entity.HasIndex(e => e.Status)
                    .HasDatabaseName("idx_FeedSyncJobs_Status");

                entity.HasIndex(e => e.CreatedDate)
                    .IsDescending()
                    .HasDatabaseName("idx_FeedSyncJobs_CreatedDate");
            });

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



