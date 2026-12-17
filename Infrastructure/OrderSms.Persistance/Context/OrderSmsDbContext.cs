using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrderSms.Domain.Entities.ReadOnly;

namespace OrderSms.Persistance.Context;

/// <summary>
/// E-Ticaret SMS uygulamasının veri erişim bağlamı. Ana sistemle <b>aynı veritabanını</b> kullanır ancak yalnız dbo.OrderSms*
/// tablolarını ve ana sistemin salt okunur Users / Companies / CompanyExtensions / ExtensionDefinitions tablolarını
/// map'ler. AIMessageDbContext, WmsDbContext ve StorefrontDbContext'e dokunulmaz.
/// </summary>
public class OrderSmsDbContext : DbContext
{
    public OrderSmsDbContext(DbContextOptions<OrderSmsDbContext> options) : base(options)
    {
    }

    /// <summary>Ana sistem kullanıcıları — yalnız okuma.</summary>
    public DbSet<OrderSmsUserRef> Users => Set<OrderSmsUserRef>();

    /// <summary>Şirketler — yalnız okuma.</summary>
    public DbSet<OrderSmsCompanyRef> Companies => Set<OrderSmsCompanyRef>();

    /// <summary>Şirketlerin eklentileri — yalnız okuma.</summary>
    public DbSet<OrderSmsCompanyExtensionRef> CompanyExtensions => Set<OrderSmsCompanyExtensionRef>();

    /// <summary>Eklenti bağlantılarının bildirim (webhook) bilgileri — yalnız okuma.</summary>
    public DbSet<OrderSmsWebhookRef> CompanyExtensionWebhooks => Set<OrderSmsWebhookRef>();

    /// <summary>Eklentilerden gelen bildirimler — yalnız okuma.</summary>
    public DbSet<OrderSmsExtensionWebhookEventRef> ExtensionWebhookEvents => Set<OrderSmsExtensionWebhookEventRef>();

    /// <summary>Web Sitesi AI Asistanı ayarları — yalnız okuma (siparişlerinin kaynağı).</summary>
    public DbSet<OrderSmsAssistantWidgetRef> AssistantWidgets => Set<OrderSmsAssistantWidgetRef>();

    /// <summary>Eklenti tanımları — yalnız okuma.</summary>
    public DbSet<OrderSmsExtensionRef> ExtensionDefinitions => Set<OrderSmsExtensionRef>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // E-Ticaret SMS tablolarının eşlemeleri Configurations klasöründedir.
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        modelBuilder.Entity<OrderSmsUserRef>(entity =>
        {
            entity.ToTable("Users", "dbo");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<OrderSmsCompanyRef>(entity =>
        {
            entity.ToTable("Companies", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<OrderSmsCompanyExtensionRef>(entity =>
        {
            entity.ToTable("CompanyExtensions", "dbo");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<OrderSmsWebhookRef>(entity =>
        {
            entity.ToTable("CompanyExtensionWebhooks", "dbo");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<OrderSmsExtensionWebhookEventRef>(entity =>
        {
            entity.ToTable("ExtensionWebhookEvents", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ProviderCode).HasMaxLength(50);
            entity.Property(e => e.Resource).HasMaxLength(30);
            entity.Property(e => e.ExternalId).HasMaxLength(100);
            entity.Property(e => e.Payload).HasMaxLength(4000);
            entity.Property(e => e.ResultMessage).HasMaxLength(1000);
        });

        modelBuilder.Entity<OrderSmsAssistantWidgetRef>(entity =>
        {
            entity.ToTable("StorefrontWidgets", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.OrderSourceName).HasMaxLength(50);
        });

        modelBuilder.Entity<OrderSmsExtensionRef>(entity =>
        {
            entity.ToTable("ExtensionDefinitions", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).HasMaxLength(50);
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.CategoryCode).HasMaxLength(50);
        });
    }

    /// <summary>Ana sistem tablolarının bu bağlamdan değiştirilmesini engeller.</summary>
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfReadOnlyEntityChanged();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        ThrowIfReadOnlyEntityChanged();
        return base.SaveChanges();
    }

    private void ThrowIfReadOnlyEntityChanged()
    {
        var changed = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => e.Entity)
            .FirstOrDefault(e => e is OrderSmsUserRef or OrderSmsCompanyRef or OrderSmsCompanyExtensionRef or OrderSmsWebhookRef
                or OrderSmsExtensionWebhookEventRef or OrderSmsAssistantWidgetRef or OrderSmsExtensionRef);

        if (changed is not null)
            throw new InvalidOperationException(
                $"{changed.GetType().Name} E-Ticaret SMS uygulaması tarafından değiştirilemez: ana sistemin tablosudur, yalnız okuma için map'lenmiştir.");
    }
}
