#nullable enable

using System.IO;
using System.Threading.Tasks;
using Application.DTOs.Deploy;

namespace Application.Services
{
    /// <summary>
    /// Client'ı (Angular build çıktısını) terminalden gelen paketle günceller (DeployController).
    /// </summary>
    public interface IClientPublishService
    {
        /// <summary>
        /// Zip paketini appsettings'teki Deploy:ClientFolderPath klasörüne açar; iki yayın önceki pakette kalmış
        /// kullanılmayan dosyaları siler.
        /// </summary>
        /// <param name="version">Gönderilen build'in sürümü (ör. 2.0.0.12); yayın kaydına yazılır.</param>
        Task<PublishClientResponse> PublishClientAsync(Stream package, string? version);
    }
}
