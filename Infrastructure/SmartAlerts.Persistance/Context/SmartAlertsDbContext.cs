using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Domain.Entities.ReadOnly;

namespace SmartAlerts.Persistance.Context;

/// <summary>
/// Akıllı Uyarılar uygulamasının veri erişim bağlamı. Ana sistemle <b>aynı veritabanını</b> kullanır ancak yalnız
/// dbo.SmartAlert* tablolarını ve salt okunur Users / CompanyExtensions / ExtensionDefinitions / WmsReturnClaims*
/// tablolarını map'ler. Diğer bağlamlara dokunulmaz.
/// </summary>
public class SmartAlertsDbContext(DbContextOptions<SmartAlertsDbContext> options) : DbContext(options)
{
    /// <summary>Ana sistem kullanıcıları — yalnız okuma.</summary>
    public DbSet<SmartAlertUserRef> Users => Set<SmartAlertUserRef>();

    /// <summary>Şirketlerin eklentileri — yalnız okuma.</summary>
    public DbSet<SmartAlertCompanyExtensionRef> CompanyExtensions => Set<SmartAlertCompanyExtensionRef>();

    /// <summary>Eklenti tanımları — yalnız okuma.</summary>
    public DbSet<SmartAlertExtensionRef> ExtensionDefinitions => Set<SmartAlertExtensionRef>();

    /// <summary>İade talepleri — yalnız okuma.</summary>
    public DbSet<SmartAlertReturnClaimRef> ReturnClaims => Set<SmartAlertReturnClaimRef>();

    /// <summary>İade taleplerinin ürünleri — yalnız okuma.</summary>
    public DbSet<SmartAlertReturnClaimLineRef> ReturnClaimLines => Set<SmartAlertReturnClaimLineRef>();

    /// <summary>İade nedenleri — yalnız okuma.</summary>
    public DbSet<SmartAlertReturnReasonRef> ReturnReasons => Set<SmartAlertReturnReasonRef>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Akıllı Uyarılar tablolarının eşlemeleri Configurations klasöründedir.
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        modelBuilder.Entity<SmartAlertUserRef>().ToTable("Users", "dbo").HasKey(e => e.Id);
        modelBuilder.Entity<SmartAlertCompanyExtensionRef>().ToTable("CompanyExtensions", "dbo").HasKey(e => e.Id);
        modelBuilder.Entity<SmartAlertReturnClaimRef>().ToTable("WmsReturnClaims", "dbo").HasKey(e => e.Id);
        modelBuilder.Entity<SmartAlertReturnClaimLineRef>().ToTable("WmsReturnClaimLines", "dbo").HasKey(e => e.Id);
        modelBuilder.Entity<SmartAlertReturnReasonRef>().ToTable("WmsReturnClaimReasons", "dbo").HasKey(e => e.Id);
        modelBuilder.Entity<SmartAlertExtensionRef>().ToTable("ExtensionDefinitions", "dbo").HasKey(e => e.Id);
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
            .FirstOrDefault(e => e is SmartAlertUserRef or SmartAlertCompanyExtensionRef or SmartAlertExtensionRef
                or SmartAlertReturnClaimRef or SmartAlertReturnClaimLineRef or SmartAlertReturnReasonRef);

        if (changed is not null)
            throw new InvalidOperationException(
                $"{changed.GetType().Name} Akıllı Uyarılar uygulaması tarafından değiştirilemez: başka uygulamanın tablosudur, yalnız okuma için map'lenmiştir.");
    }
}
