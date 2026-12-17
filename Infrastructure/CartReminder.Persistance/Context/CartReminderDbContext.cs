using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Domain.Entities.ReadOnly;
using Microsoft.EntityFrameworkCore;

namespace CartReminder.Persistance.Context;

/// <summary>
/// Sepet Hatırlatma uygulamasının veri erişim bağlamı. Ana sistemle <b>aynı veritabanını</b> kullanır; yalnız dbo.CartReminder*
/// tablolarını ve ana sistemin salt okunur Users / Companies / CompanyExtensions / ExtensionDefinitions tablolarını map'ler.
/// </summary>
public class CartReminderDbContext : DbContext
{
    public CartReminderDbContext(DbContextOptions<CartReminderDbContext> options) : base(options)
    {
    }

    /// <summary>Ana sistem kullanıcıları — yalnız okuma.</summary>
    public DbSet<CartReminderUserRef> Users => Set<CartReminderUserRef>();

    /// <summary>Şirketler — yalnız okuma.</summary>
    public DbSet<CartReminderCompanyRef> Companies => Set<CartReminderCompanyRef>();

    /// <summary>Şirketlerin eklentileri — yalnız okuma.</summary>
    public DbSet<CartReminderCompanyExtensionRef> CompanyExtensions => Set<CartReminderCompanyExtensionRef>();

    /// <summary>Eklenti tanımları — yalnız okuma.</summary>
    public DbSet<CartReminderExtensionRef> ExtensionDefinitions => Set<CartReminderExtensionRef>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Uygulamanın kendi tablolarının eşlemeleri Configurations klasöründedir.
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        modelBuilder.Entity<CartReminderUserRef>(entity =>
        {
            entity.ToTable("Users", "dbo");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<CartReminderCompanyRef>(entity =>
        {
            entity.ToTable("Companies", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<CartReminderCompanyExtensionRef>(entity =>
        {
            entity.ToTable("CompanyExtensions", "dbo");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<CartReminderExtensionRef>(entity =>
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
            .FirstOrDefault(e => e is CartReminderUserRef or CartReminderCompanyRef or CartReminderCompanyExtensionRef or CartReminderExtensionRef);

        if (changed is not null)
            throw new InvalidOperationException(
                $"{changed.GetType().Name} Sepet Hatırlatma uygulaması tarafından değiştirilemez: ana sistemin tablosudur, yalnız okuma için map'lenmiştir.");
    }
}
