#nullable enable

using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// API'ye erişimi kalıcı olarak kapatılan IP'ler (dbo.BlockedIps).
    /// </summary>
    public interface IBlockedIpService
    {
        /// <summary>
        /// IP engelli mi. Liste bellekte tutulur ve dakikada bir yenilenir. Okunamazsa eldeki liste kullanılır, hiç
        /// yoksa false döner (veritabanı hatası API'yi herkese kapatmasın).
        /// </summary>
        Task<bool> IsBlockedAsync(string ipAddress);

        /// <summary>
        /// IP'yi engeller (kayıt varsa yeniden aktif eder); engel hemen geçerli olur. Yazılamazsa hatayı döner,
        /// başarılıysa null.
        /// </summary>
        Task<string?> BlockAsync(string ipAddress, string reason);
    }
}
