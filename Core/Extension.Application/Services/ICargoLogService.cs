using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;

namespace Extension.Application.Services
{
    /// <summary>
    /// Kargo oluşturma/iptal denemelerini (başarılı/hatalı) CargoLogs tablosuna yazar.
    /// </summary>
    public interface ICargoLogService
    {
        /// <summary>
        /// Log kaydını ayrı scope'ta yazar; yazılamazsa yalnızca ILogger'a düşer, çağıranı bozmaz.
        /// </summary>
        Task LogAsync(CargoLogEntry entry);
    }
}
