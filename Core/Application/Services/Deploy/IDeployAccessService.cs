#nullable enable

using System.Collections.Generic;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Terminalden yayının veritabanındaki ayarları: izinli IP'ler (dbo.DeployAllowedIps) ve bildirim alıcıları
    /// (dbo.DeployNotifyEmails). Her çağrıda okunur, değişiklik hemen geçerli olur.
    /// </summary>
    public interface IDeployAccessService
    {
        /// <summary>
        /// Yayın koruma tablolarını (DeployAllowedIps, DeployNotifyEmails, BlockedIps) yoksa kurar
        /// (Migrations/2026-12-11/AddDeploySecurity.sql, gömülü). Uygulama açık kaldığı sürece bir kez çalışır; hata
        /// fırlatmaz, veritabanına ulaşılamazsa sonraki çağrıda tekrar dener.
        /// </summary>
        Task EnsureTablesAsync();

        /// <summary>
        /// Aktif izinli IP'ler. Aktif kayıt yoksa ya da tablo okunamazsa DeploySettings.DefaultAllowedIps döner (yayın
        /// sahibi veritabanı sorunu yüzünden dışarıda kalmasın).
        /// </summary>
        Task<IReadOnlyList<string>> GetAllowedIpsAsync();

        /// <summary>
        /// Aktif bildirim alıcıları. Kayıt yoksa ya da tablo okunamazsa boş döner.
        /// </summary>
        Task<IReadOnlyList<string>> GetNotifyEmailsAsync();
    }
}
