using Microsoft.EntityFrameworkCore;

namespace Wms.Persistance.Context
{
    /// <summary>
    /// <see cref="WmsDbContext"/>'in her zaman <b>ana veritabanına</b> (BgzHub) bağlanan hâli. Firma veritabanına taşınmayan
    /// WMS tabloları bununla okunur ve yazılır: yalnız Sipariş Takip &amp; İade'nin tabloları (<c>WmsHubEntities</c>). Ana
    /// sistemin <c>Users</c> tablosu da bununla okunur (sistem kullanıcısı). Tablo adları firma veritabanındaki gibi
    /// <c>Wms</c> öneksizdir (<c>ReturnClaims</c>; 2026-12-22'den önce <c>WmsReturnClaims</c>).
    /// </summary>
    public sealed class WmsHubDbContext : WmsDbContext
    {
        public WmsHubDbContext(DbContextOptions<WmsHubDbContext> options) : base(options)
        {
        }
    }
}
