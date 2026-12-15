using System;
using System.Linq;
using Application.Services.Tenancy;
using Microsoft.EntityFrameworkCore;
using Wms.Application.Services;

namespace Wms.Persistance.Context
{
    /// <summary>
    /// Bir şirketin WMS kataloğunu (ürün, renk, barkod) firma veritabanından okur. Verisi ana veritabanında duran
    /// uygulamalar (Sipariş Takip &amp; İade) kataloğa bununla bakar; şirketi kendisi seçtiği için giriş istemeyen uçlarda da
    /// doğru veritabanına gider.
    /// </summary>
    public sealed class WmsCompanyCatalog(WmsDbContext context, IWmsTenantScope tenantScope, ICompanyDatabaseDirectory directory)
    {
        /// <summary>Şirketin kataloğu var mı; firma veritabanı olmayan şirkette okunmaz (<see cref="Set{TEntity}"/> hata verir).</summary>
        public bool Has(Guid companyId) => directory.HasDatabase(companyId);

        /// <summary>Şirketin veritabanındaki tablo (izlemesiz). Süzgece <c>CompanyId</c> yine yazılır.</summary>
        public IQueryable<TEntity> Set<TEntity>(Guid companyId) where TEntity : class
        {
            tenantScope.Use(companyId);
            return context.Set<TEntity>().AsNoTracking();
        }
    }
}
