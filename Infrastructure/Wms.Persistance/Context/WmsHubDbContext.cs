using Microsoft.EntityFrameworkCore;

namespace Wms.Persistance.Context
{
    /// <summary>
    /// <see cref="WmsDbContext"/>'in her zaman <b>ana veritabanına</b> (BgzHub) bağlanan, tabloları <c>Wms</c> önekiyle okuyan hâli. Firma veritabanına taşınmayan
    /// WMS tabloları bununla okunur ve yazılır: yalnız Sipariş Takip &amp; İade'nin tabloları (<c>WmsHubEntities</c>). Ana
    /// sistemin <c>Users</c> tablosu da bununla okunur (sistem kullanıcısı).
    /// </summary>
    public sealed class WmsHubDbContext : WmsDbContext
    {
        public WmsHubDbContext(DbContextOptions<WmsHubDbContext> options) : base(options)
        {
        }

        /// <summary>Ana veritabanında tablolar <c>Wms</c> önekiyle durur.</summary>
        protected override bool UsesFirmTableNames => false;
    }
}
