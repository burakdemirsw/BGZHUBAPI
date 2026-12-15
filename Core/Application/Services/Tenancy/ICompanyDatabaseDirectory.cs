using System;

namespace Application.Services.Tenancy
{
    /// <summary>
    /// Firma veritabanı rehberi (<c>dbo.CompanyDatabases</c>): şirketin verisinin durduğu veritabanının bağlantısını verir.
    /// Firmaya ait veri (WMS) yalnız firma veritabanında durur; ana veritabanına düşülmez.
    /// </summary>
    /// <remarks>
    /// Rehber bellekte tutulur ve kısa aralıklarla yenilenir: her istek ana veritabanına gitmez. Kullanıcı adı / şifre
    /// rehberde durmaz, ana bağlantıdan alınır.
    /// </remarks>
    public interface ICompanyDatabaseDirectory
    {
        /// <summary>Ana veritabanının bağlantısı.</summary>
        string MainConnectionString { get; }

        /// <summary>
        /// Şirketin firma veritabanının bağlantısı. Aktif firma veritabanı yoksa (kayıt yok, hazırlanıyor ya da
        /// <paramref name="companyId"/> boş) <c>AppErrors.CompanyDatabaseMissing</c> (409), durdurulmuşsa
        /// <c>AppErrors.CompanyDatabaseSuspended</c> (503) fırlatır.
        /// </summary>
        string GetConnectionString(Guid? companyId);

        /// <summary>Şirketin aktif firma veritabanı var mı (durdurulmuş ya da hazırlanan sayılmaz).</summary>
        bool HasDatabase(Guid companyId);

        /// <summary>Kullanıcının şirketi; kullanıcı yoksa ya da şirketi yoksa <c>null</c>.</summary>
        Guid? FindUserCompanyId(Guid userId);

        /// <summary>Bellekteki rehberi atar; sonraki soruda veritabanından okunur.</summary>
        void Invalidate();
    }
}
