using System.IO;
using System.Threading.Tasks;
using Application.DTOs.Deploy;

namespace Application.Services
{
    /// <summary>
    /// API'nin kendi dosyalarını terminalden gelen paketle günceller (DeployController).
    /// </summary>
    public interface IApiPublishService
    {
        /// <summary>
        /// Gönderilen dosya özetlerinden API klasöründe olmayan ya da farklı olanları döner. Sunucuya özel dosyalar
        /// (appsettings*.json, web.config, logs, yüklenen dosyalar) karşılaştırmaya girmez.
        /// </summary>
        Task<ApiDiffResponse> GetChangedFilesAsync(ApiDiffRequest request);

        /// <summary>
        /// Zip paketini API klasörüne yazar; değişen dosyaların eski hâllerini yedek klasörüne taşır. Yeni DLL'ler API
        /// yeniden başlayınca yüklenir, yeniden başlatmak çağıranın işidir.
        /// </summary>
        Task<PublishApiResponse> PublishApiAsync(Stream package);
    }
}
