using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Company;

namespace Extension.Application.Services
{
    /// <summary>
    /// AI araçlarının izinleri. Bir araç sohbette ancak genel olarak açıksa (Sistem Yöneticisi) ve şirket izin verdiyse
    /// (şirketin seçimi, yoksa aracın varsayılanı) kullanılır.
    /// </summary>
    public interface IExtensionToolPermissionService
    {
        /// <summary>Kullanıcının şirketi için araçlar ve izinler. Sistem Yöneticisi bütün eklentileri, diğerleri şirketinde açık olanları görür.</summary>
        Task<ExtensionToolPermissionsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Kullanıcının şirketinde aracı açar / kapatır. Genel olarak kapalı araç açılamaz.</summary>
        Task<ExtensionToolPermissionResponse> SetCompanyPermissionAsync(Guid userId, SetExtensionToolPermissionRequest request, CancellationToken cancellationToken = default);

        /// <summary>Aracı bütün şirketler için açar / kapatır ve seçim yapmamış şirketlerdeki varsayılanı yazar.</summary>
        Task<ExtensionToolPermissionResponse> SetGlobalAsync(Guid userId, SetExtensionToolGlobalRequest request, CancellationToken cancellationToken = default);

        /// <summary>Şirketin eklentide sohbette kullanabildiği araç adları ve kapalı araçlar.</summary>
        Task<ExtensionToolAccess> GetToolAccessAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default);
    }
}
