using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Domain.Entities.ReadOnly;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Context;

/// <summary>
/// Mesaj Merkezi veri erişim bağlamı. Ana sistemle aynı veritabanını kullanır; yalnız dbo.Inbox* tablolarını ve salt okunur
/// Users / CompanyExtensions / ExtensionDefinitions'ı map'ler. Kanalların kendi tabloları adaptörlerde kendi bağlamlarından
/// okunur.
/// </summary>
public class InboxDbContext(DbContextOptions<InboxDbContext> options) : DbContext(options)
{
    /// <summary>Ana sistem kullanıcıları — yalnız okuma.</summary>
    public DbSet<InboxUserRef> Users => Set<InboxUserRef>();

    /// <summary>Şirketlerin eklenti kayıtları — yalnız okuma.</summary>
    public DbSet<InboxCompanyExtensionRef> CompanyExtensions => Set<InboxCompanyExtensionRef>();

    /// <summary>Eklenti tanımları — yalnız okuma.</summary>
    public DbSet<InboxExtensionRef> ExtensionDefinitions => Set<InboxExtensionRef>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        modelBuilder.Entity<InboxUserRef>(entity =>
        {
            entity.ToTable("Users", "dbo");
            entity.HasKey(e => e.Id);
        });
        modelBuilder.Entity<InboxCompanyExtensionRef>(entity =>
        {
            entity.ToTable("CompanyExtensions", "dbo");
            entity.HasKey(e => e.Id);
        });
        modelBuilder.Entity<InboxExtensionRef>(entity =>
        {
            entity.ToTable("ExtensionDefinitions", "dbo");
            entity.HasKey(e => e.Id);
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
            .FirstOrDefault(e => e is InboxUserRef or InboxCompanyExtensionRef or InboxExtensionRef);
        if (changed is not null)
            throw new InvalidOperationException($"{changed.GetType().Name} Mesaj Merkezi tarafından değiştirilemez: ana sistemin tablosudur, yalnız okuma için map'lenmiştir.");
    }
}
