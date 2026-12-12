using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Domain.Entities.ReadOnly;

namespace Storefront.Persistance.Context;

/// <summary>
/// Site chatbotu (Storefront) veri erişim bağlamı. Ana sistemle <b>aynı veritabanını</b> kullanır ancak yalnız
/// dbo.Storefront* tablolarını, ana sistemin salt okunur Users / CompanyExtensions / ExtensionDefinitions tablolarını
/// ve ortak ilçe / mahalle listesini (WmsDistrict, WmsDistrictDesc, WmsQuarter) map'ler. AIMessageDbContext ve WmsDbContext'e dokunulmaz.
/// </summary>
public class StorefrontDbContext : DbContext
{
    public StorefrontDbContext(DbContextOptions<StorefrontDbContext> options) : base(options)
    {
    }

    /// <summary>Ana sistem kullanıcıları — yalnız okuma.</summary>
    public DbSet<StorefrontUserRef> Users => Set<StorefrontUserRef>();

    /// <summary>Şirketlerin eklentileri — yalnız okuma.</summary>
    public DbSet<StorefrontCompanyExtensionRef> CompanyExtensions => Set<StorefrontCompanyExtensionRef>();

    /// <summary>Eklenti tanımları — yalnız okuma.</summary>
    public DbSet<StorefrontExtensionRef> ExtensionDefinitions => Set<StorefrontExtensionRef>();

    /// <summary>İlçeler — yalnız okuma.</summary>
    public DbSet<StorefrontDistrictRef> Districts => Set<StorefrontDistrictRef>();

    /// <summary>İlçe adları — yalnız okuma.</summary>
    public DbSet<StorefrontDistrictDescRef> DistrictDescriptions => Set<StorefrontDistrictDescRef>();

    /// <summary>Mahalle ve köyler — yalnız okuma.</summary>
    public DbSet<StorefrontQuarterRef> Quarters => Set<StorefrontQuarterRef>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Storefront tablolarının eşlemeleri Configurations klasöründedir.
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        modelBuilder.Entity<StorefrontUserRef>(entity =>
        {
            entity.ToTable("Users", "dbo");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<StorefrontCompanyExtensionRef>(entity =>
        {
            entity.ToTable("CompanyExtensions", "dbo");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<StorefrontExtensionRef>(entity =>
        {
            entity.ToTable("ExtensionDefinitions", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).HasMaxLength(50);
            entity.Property(e => e.Name).HasMaxLength(150);
        });

        modelBuilder.Entity<StorefrontDistrictRef>(entity =>
        {
            entity.ToTable("WmsDistrict", "dbo");
            entity.HasKey(e => e.DistrictCode);
            entity.Property(e => e.DistrictCode).HasMaxLength(30);
            entity.Property(e => e.CityCode).HasMaxLength(10);
        });

        modelBuilder.Entity<StorefrontDistrictDescRef>(entity =>
        {
            entity.ToTable("WmsDistrictDesc", "dbo");
            entity.HasKey(e => new { e.DistrictCode, e.LangCode });
            entity.Property(e => e.DistrictCode).HasMaxLength(30);
            entity.Property(e => e.LangCode).HasMaxLength(10);
            entity.Property(e => e.DistrictDescription).HasMaxLength(100);
        });

        modelBuilder.Entity<StorefrontQuarterRef>(entity =>
        {
            entity.ToTable("WmsQuarter", "dbo");
            entity.HasKey(e => e.QuarterCode);
            entity.Property(e => e.QuarterCode).HasMaxLength(30);
            entity.Property(e => e.DistrictCode).HasMaxLength(30);
            entity.Property(e => e.QuarterName).HasMaxLength(100);
            entity.Property(e => e.TownName).HasMaxLength(100);
            entity.Property(e => e.PostalCode).HasMaxLength(10);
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
            .FirstOrDefault(e => e is StorefrontUserRef or StorefrontCompanyExtensionRef or StorefrontExtensionRef
                or StorefrontDistrictRef or StorefrontDistrictDescRef or StorefrontQuarterRef);

        if (changed is not null)
            throw new InvalidOperationException(
                $"{changed.GetType().Name} Storefront tarafından değiştirilemez: ana sistemin tablosudur, yalnız okuma için map'lenmiştir.");
    }
}
