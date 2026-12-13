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
/// Users'ı map'ler. Kanalların kendi tabloları adaptörlerde kendi bağlamlarından okunur.
/// </summary>
public class InboxDbContext(DbContextOptions<InboxDbContext> options) : DbContext(options)
{
    /// <summary>Ana sistem kullanıcıları — yalnız okuma.</summary>
    public DbSet<InboxUserRef> Users => Set<InboxUserRef>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        modelBuilder.Entity<InboxUserRef>(entity =>
        {
            entity.ToTable("Users", "dbo");
            entity.HasKey(e => e.Id);
        });
    }

    /// <summary>Ana sistem tablosunun bu bağlamdan değiştirilmesini engeller.</summary>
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
        if (ChangeTracker.Entries<InboxUserRef>().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Users Mesaj Merkezi tarafından değiştirilemez: ana sistemin tablosudur, yalnız okuma için map'lenmiştir.");
    }
}
