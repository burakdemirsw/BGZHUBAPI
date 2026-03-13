using System.Data.Entity;
using Domain.Entities;
using ApplicationEntity = Domain.Entities.Application;

namespace Persistance.Context
{
    public class AIMessageDbContext : DbContext
    {
        public AIMessageDbContext() : base("name=AIMessageConnection")
        {
        }

        public AIMessageDbContext(string connectionString) : base(connectionString)
        {
        }

        public DbSet<ApplicationEntity> Applications { get; set; }
        public DbSet<ApplicationUser> ApplicationUsers { get; set; }
        public DbSet<City> Cities { get; set; }
        public DbSet<Country> Countries { get; set; }
        public DbSet<District> Districts { get; set; }
        public DbSet<InvoiceType> InvoiceTypes { get; set; }
        public DbSet<Item> Items { get; set; }
        public DbSet<ItemDescription> ItemDescriptions { get; set; }
        public DbSet<ItemPrice> ItemPrices { get; set; }
        public DbSet<ItemPriceType> ItemPriceTypes { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<NotificationType> NotificationTypes { get; set; }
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
        public DbSet<AppLog> AppLogs { get; set; }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AppLog>().ToTable("AppLogs");
            modelBuilder.Entity<AppLog>().HasKey(l => l.Id);

            modelBuilder.Entity<ApplicationEntity>().ToTable("Applications");
            modelBuilder.Entity<ApplicationUser>().ToTable("ApplicationUsers");
            modelBuilder.Entity<City>().ToTable("Cities");
            modelBuilder.Entity<Country>().ToTable("Countries");
            modelBuilder.Entity<District>().ToTable("Districts");
            modelBuilder.Entity<InvoiceType>().ToTable("InvoiceTypes");
            modelBuilder.Entity<Item>().ToTable("Items");
            modelBuilder.Entity<ItemDescription>().ToTable("ItemDescriptions");
            modelBuilder.Entity<ItemPrice>().ToTable("ItemPrices");
            modelBuilder.Entity<ItemPriceType>().ToTable("ItemPriceTypes");
            modelBuilder.Entity<Notification>().ToTable("Notifications");
            modelBuilder.Entity<NotificationType>().ToTable("NotificationTypes");
            modelBuilder.Entity<RequestCategory>().ToTable("RequestCategories");
            modelBuilder.Entity<RequestPriority>().ToTable("RequestPriorities");
            modelBuilder.Entity<RequestStatus>().ToTable("RequestStatuses");
            modelBuilder.Entity<Role>().ToTable("Roles");
            modelBuilder.Entity<RoleUser>().ToTable("RoleUsers");
            modelBuilder.Entity<User>().ToTable("Users");
            modelBuilder.Entity<UserCompany>().ToTable("UserCompanies");
            modelBuilder.Entity<UserInvoice>().ToTable("UserInvoices");
            modelBuilder.Entity<UserRequest>().ToTable("UserRequests");
            modelBuilder.Entity<UserRequestMessage>().ToTable("UserRequestMessages");

            // ApplicationUser relationships
            modelBuilder.Entity<ApplicationUser>()
                .HasRequired(au => au.Application)
                .WithMany(a => a.ApplicationUsers)
                .HasForeignKey(au => au.ApplicationId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<ApplicationUser>()
                .HasRequired(au => au.User)
                .WithMany(u => u.ApplicationUsers)
                .HasForeignKey(au => au.UserId)
                .WillCascadeOnDelete(false);

            // City -> Country
            modelBuilder.Entity<City>()
                .HasRequired(c => c.Country)
                .WithMany(co => co.Cities)
                .HasForeignKey(c => c.CountryId)
                .WillCascadeOnDelete(false);

            // District -> City
            modelBuilder.Entity<District>()
                .HasRequired(d => d.City)
                .WithMany(c => c.Districts)
                .HasForeignKey(d => d.CityId)
                .WillCascadeOnDelete(false);

            // Item -> Application
            modelBuilder.Entity<Item>()
                .HasRequired(i => i.Application)
                .WithMany(a => a.Items)
                .HasForeignKey(i => i.ApplicationId)
                .WillCascadeOnDelete(false);

            // ItemDescription -> Item
            modelBuilder.Entity<ItemDescription>()
                .HasRequired(id => id.Item)
                .WithMany(i => i.ItemDescriptions)
                .HasForeignKey(id => id.ItemId)
                .WillCascadeOnDelete(false);

            // ItemPrice -> Item
            modelBuilder.Entity<ItemPrice>()
                .HasRequired(ip => ip.Item)
                .WithMany(i => i.ItemPrices)
                .HasForeignKey(ip => ip.ItemId)
                .WillCascadeOnDelete(false);

            // ItemPrice -> ItemPriceType
            modelBuilder.Entity<ItemPrice>()
                .HasRequired(ip => ip.PriceType)
                .WithMany(pt => pt.ItemPrices)
                .HasForeignKey(ip => ip.PriceTypeId)
                .WillCascadeOnDelete(false);

            // ItemPrice.Price precision
            modelBuilder.Entity<ItemPrice>()
                .Property(ip => ip.Price)
                .HasPrecision(18, 4);

            // Notification relationships
            modelBuilder.Entity<Notification>()
                .HasRequired(n => n.Application)
                .WithMany(a => a.Notifications)
                .HasForeignKey(n => n.ApplicationId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<Notification>()
                .HasRequired(n => n.NotificationType)
                .WithMany(nt => nt.Notifications)
                .HasForeignKey(n => n.NotificationTypeId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<Notification>()
                .HasRequired(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .WillCascadeOnDelete(false);

            // RoleUser relationships
            modelBuilder.Entity<RoleUser>()
                .HasRequired(ru => ru.Role)
                .WithMany(r => r.RoleUsers)
                .HasForeignKey(ru => ru.RoleId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<RoleUser>()
                .HasRequired(ru => ru.User)
                .WithMany(u => u.RoleUsers)
                .HasForeignKey(ru => ru.UserId)
                .WillCascadeOnDelete(false);

            // UserCompany relationships
            modelBuilder.Entity<UserCompany>()
                .HasRequired(uc => uc.User)
                .WithMany(u => u.UserCompanies)
                .HasForeignKey(uc => uc.UserId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserCompany>()
                .HasRequired(uc => uc.Application)
                .WithMany(a => a.UserCompanies)
                .HasForeignKey(uc => uc.ApplicationId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserCompany>()
                .HasRequired(uc => uc.Country)
                .WithMany(co => co.UserCompanies)
                .HasForeignKey(uc => uc.CountryId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserCompany>()
                .HasRequired(uc => uc.City)
                .WithMany(c => c.UserCompanies)
                .HasForeignKey(uc => uc.CityId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserCompany>()
                .HasOptional(uc => uc.District)
                .WithMany(d => d.UserCompanies)
                .HasForeignKey(uc => uc.DistrictId)
                .WillCascadeOnDelete(false);

            // UserInvoice relationships
            modelBuilder.Entity<UserInvoice>()
                .HasRequired(ui => ui.User)
                .WithMany(u => u.UserInvoices)
                .HasForeignKey(ui => ui.UserId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserInvoice>()
                .HasRequired(ui => ui.Application)
                .WithMany(a => a.UserInvoices)
                .HasForeignKey(ui => ui.ApplicationId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserInvoice>()
                .HasOptional(ui => ui.UserCompany)
                .WithMany(uc => uc.UserInvoices)
                .HasForeignKey(ui => ui.UserCompanyId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserInvoice>()
                .HasRequired(ui => ui.InvoiceType)
                .WithMany(it => it.UserInvoices)
                .HasForeignKey(ui => ui.InvoiceTypeId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserInvoice>()
                .HasRequired(ui => ui.Country)
                .WithMany(co => co.UserInvoices)
                .HasForeignKey(ui => ui.CountryId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserInvoice>()
                .HasRequired(ui => ui.City)
                .WithMany(c => c.UserInvoices)
                .HasForeignKey(ui => ui.CityId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserInvoice>()
                .HasOptional(ui => ui.District)
                .WithMany(d => d.UserInvoices)
                .HasForeignKey(ui => ui.DistrictId)
                .WillCascadeOnDelete(false);

            // UserRequest relationships
            modelBuilder.Entity<UserRequest>()
                .HasRequired(ur => ur.Application)
                .WithMany(a => a.UserRequests)
                .HasForeignKey(ur => ur.ApplicationId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserRequest>()
                .HasRequired(ur => ur.User)
                .WithMany(u => u.UserRequests)
                .HasForeignKey(ur => ur.UserId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserRequest>()
                .HasOptional(ur => ur.AssignedUser)
                .WithMany(u => u.AssignedUserRequests)
                .HasForeignKey(ur => ur.AssignedUserId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserRequest>()
                .HasRequired(ur => ur.Category)
                .WithMany(rc => rc.UserRequests)
                .HasForeignKey(ur => ur.CategoryId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserRequest>()
                .HasRequired(ur => ur.Status)
                .WithMany(rs => rs.UserRequests)
                .HasForeignKey(ur => ur.StatusId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserRequest>()
                .HasRequired(ur => ur.Priority)
                .WithMany(rp => rp.UserRequests)
                .HasForeignKey(ur => ur.PriorityId)
                .WillCascadeOnDelete(false);

            // UserRequestMessage relationships
            modelBuilder.Entity<UserRequestMessage>()
                .HasRequired(m => m.Request)
                .WithMany(ur => ur.Messages)
                .HasForeignKey(m => m.RequestId)
                .WillCascadeOnDelete(false);

            modelBuilder.Entity<UserRequestMessage>()
                .HasRequired(m => m.SenderUser)
                .WithMany(u => u.UserRequestMessages)
                .HasForeignKey(m => m.SenderUserId)
                .WillCascadeOnDelete(false);

            base.OnModelCreating(modelBuilder);
        }
    }
}
