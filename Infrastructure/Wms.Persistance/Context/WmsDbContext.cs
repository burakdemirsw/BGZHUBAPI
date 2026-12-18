using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities.ReadOnly;

namespace Wms.Persistance.Context
{
    /// <summary>
    /// WMS veri erişim bağlamı: WMS tablolarını ve ana sistemin salt okunur Users / Companies görünümlerini map'ler.
    /// AIMessageDbContext'e dokunulmaz; iki bağlam yan yana yaşar.
    /// </summary>
    /// <remarks>
    /// <b>Şirketin firma veritabanına bağlanır</b> (<c>IWmsTenantScope</c>, <c>WmsTenantConnectionInterceptor</c>,
    /// <c>dbo.CompanyDatabases</c>); orada tablolar <c>Wms</c> öneksizdir (<see cref="WmsFirmTableNames"/>). Şirketten
    /// bağımsız ortak tanımlar (il, para birimi…) da firma veritabanındadır. Yalnız Sipariş Takip &amp; İade tabloları ana
    /// veritabanındadır (BgzHub, <c>Wms</c> önekli): onlar <see cref="WmsHubDbContext"/> ile okunur (<c>WmsHubEntities</c>).
    /// </remarks>
    public class WmsDbContext : DbContext
    {
        public WmsDbContext(DbContextOptions<WmsDbContext> options) : base(options)
        {
        }

        /// <summary>Türeyen bağlam (<see cref="WmsHubDbContext"/>) kendi seçenekleriyle kurulur.</summary>
        protected WmsDbContext(DbContextOptions options) : base(options)
        {
        }

        /// <summary>Tablo adları firma veritabanındaki gibi mi (öneksiz); ana veritabanı bağlamı <c>false</c> döner.</summary>
        protected virtual bool UsesFirmTableNames => true;

        /// <summary>Ana sistem kullanıcıları — yalnızca okuma (join / filtre / sıralama için).</summary>
        public DbSet<UserRef> Users => Set<UserRef>();

        /// <summary>Ana sistem şirketleri — yalnızca okuma.</summary>
        public DbSet<CompanyRef> Companies => Set<CompanyRef>();

        /// <summary>Extension tanımları (pazaryeri / website / kargo) — yalnızca okuma.</summary>
        public DbSet<ExtensionRef> ExtensionDefinitions => Set<ExtensionRef>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // WMS entity'lerinin konfigürasyonları üretilmiştir (Configurations klasörü).
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

            if (UsesFirmTableNames)
                WmsFirmTableNames.Apply(modelBuilder);

            // ── Ana sistemin salt okunur görünümleri ────────────────────────────────
            // Yazma yapılmaz; SaveChanges bir değişiklik görürse hata fırlatır (bkz. ThrowIfReadOnlyEntityChanged).
            modelBuilder.Entity<UserRef>(entity =>
            {
                entity.ToTable("Users", "dbo");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).HasMaxLength(100);
                entity.Property(e => e.LastName).HasMaxLength(100);
                entity.Property(e => e.Email).HasMaxLength(100);
                entity.Property(e => e.CreatedDate);
            });

            modelBuilder.Entity<CompanyRef>(entity =>
            {
                entity.ToTable("Companies", "dbo");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).HasMaxLength(250);
            });

            modelBuilder.Entity<ExtensionRef>(entity =>
            {
                entity.ToTable("ExtensionDefinitions", "dbo");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Code).HasMaxLength(50);
                entity.Property(e => e.Name).HasMaxLength(150);
            });
        }

        /// <summary>
        /// Ana sistem tablolarının WMS üzerinden değiştirilmesini engeller.
        /// Users / Companies buraya yalnızca okuma için map'lenmiştir; yazma ana sistemin işidir.
        /// </summary>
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
                .FirstOrDefault(e => e is UserRef or CompanyRef or ExtensionRef);

            if (changed is not null)
                throw new InvalidOperationException(
                    $"{changed.GetType().Name} WMS tarafından değiştirilemez: ana sistemin tablosudur, buraya yalnızca okuma için map'lenmiştir.");
        }
    }
}
