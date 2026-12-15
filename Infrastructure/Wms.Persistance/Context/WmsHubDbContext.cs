using Microsoft.EntityFrameworkCore;

namespace Wms.Persistance.Context
{
    /// <summary>
    /// <see cref="WmsDbContext"/>'in her zaman <b>ana veritabanına</b> (BgzHub) bağlanan hâli. Firma veritabanına taşınmayan
    /// WMS tabloları bununla okunur ve yazılır: şirketten bağımsız ortak tanımlar (il, ilçe, durum kodları…) ve Sipariş
    /// Takip &amp; İade'nin tabloları (<c>WmsHubEntities</c>).
    /// </summary>
    public sealed class WmsHubDbContext : WmsDbContext
    {
        public WmsHubDbContext(DbContextOptions<WmsHubDbContext> options) : base(options)
        {
        }
    }
}
