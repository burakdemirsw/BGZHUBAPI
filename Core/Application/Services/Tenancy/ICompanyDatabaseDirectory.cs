using System;

namespace Application.Services.Tenancy
{
    /// <summary>
    /// Firma veritabanı rehberi (<c>dbo.CompanyDatabases</c>): şirketin verisinin durduğu veritabanının bağlantısını verir.
    /// Kaydı olmayan ya da veritabanı henüz hazırlanan şirketin verisi ana veritabanındadır.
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
        /// Şirketin verisinin bağlantısı: aktif firma veritabanı varsa o, yoksa ana veritabanı. <paramref name="companyId"/>
        /// boşsa ana veritabanı. Firma veritabanı durdurulmuşsa <c>AppErrors.CompanyDatabaseSuspended</c> (503) fırlatır
        /// (ana veritabanına düşülmez: eski veriye yazılmasın).
        /// </summary>
        string GetConnectionString(Guid? companyId);

        /// <summary>Kullanıcının şirketi; kullanıcı yoksa ya da şirketi yoksa <c>null</c>.</summary>
        Guid? FindUserCompanyId(Guid userId);

        /// <summary>Bellekteki rehberi atar; sonraki soruda veritabanından okunur.</summary>
        void Invalidate();
    }
}
