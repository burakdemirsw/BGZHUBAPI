using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.BackgroundJobExtensionSettings;

namespace Extension.Application.Services
{
    /// <summary>
    /// Arka plan işi parametrelerinin şirket bazında ezilmesi (dbo.BackgroundJobExtensionSettings). Parametre, extension
    /// ayar tanımına Id ile bağlanır; şirketin o extension'daki ayar değeri parametrenin şirket değeri olur.
    /// </summary>
    public interface IBackgroundJobExtensionSettingService
    {
        Task<List<BackgroundJobExtensionSettingResponse>> GetLinksAsync(string jobCode, string jobSettingKey, CancellationToken cancellationToken = default);

        Task<BackgroundJobExtensionSettingResponse> AddLinkAsync(string jobCode, string jobSettingKey, CreateBackgroundJobExtensionSettingRequest request, CancellationToken cancellationToken = default);

        Task RemoveLinkAsync(Guid id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Hedef başına parametrenin geçerli değerini döner: şirketin bağlı extension ayarındaki değeri → o ayar tanımının
        /// varsayılanı → iş parametresinin değeri / varsayılanı. Parametre pasif veya tanımsızsa değer null'dır
        /// (çağıran appsettings değerini kullanır).
        /// </summary>
        Task<Dictionary<Guid, string?>> ResolveCompanyValuesAsync(string jobCode, string jobSettingKey, IReadOnlyCollection<CompanyExtensionTarget> targets, CancellationToken cancellationToken = default);
    }
}
