using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Apps;

namespace Application.Services
{
    /// <summary>
    /// Uygulama (Applications) ve Uygulama-Kullanıcı (ApplicationUsers) yönetimi için birleşik servis.
    /// </summary>
    public interface IAppService
    {
        // ── Applications ──
        Task<List<AppResponse>> GetAllAsync();
        Task<AppResponse> GetByIdAsync(Guid id);
        Task<AppResponse> CreateAsync(CreateAppRequest request);
        Task UpdateAsync(Guid id, UpdateAppRequest request);
        Task DeleteAsync(Guid id);

        // ── ApplicationUsers ──
        Task<List<AppUserResponse>> GetUsersByApplicationIdAsync(Guid applicationId);
        Task<List<AppUserResponse>> GetApplicationsByUserIdAsync(Guid userId);
        Task<AppUserResponse> GetAppUserByIdAsync(Guid id);
        Task<AppUserResponse> CreateAppUserAsync(CreateAppUserRequest request);
        Task UpdateAppUserAsync(Guid id, UpdateAppUserRequest request);
        Task DeleteAppUserAsync(Guid id);

        /// <summary>
        /// Kullanıcıyı aktif bütün uygulamalara bağlar (yeni açılan kullanıcı Uygulamalar ekranında hepsini görür).
        /// Var olan bağa, pasife alınmış olanı dahil, dokunulmaz.
        /// </summary>
        Task LinkUserToActiveApplicationsAsync(Guid userId);

        /// <summary>
        /// Koda göre aktif uygulamanın Id'sini döner; yoksa veya pasifse <c>InvalidApplication</c> fırlatır.
        /// </summary>
        Task<Guid> GetActiveApplicationIdAsync(string applicationCode);

        /// <summary>
        /// Uygulama aktif değilse <c>InvalidApplication</c>, kullanıcının aktif bağı yoksa <c>ApplicationAccessDenied</c> fırlatır.
        /// </summary>
        Task EnsureUserCanAccessAsync(Guid userId, string applicationCode);
    }
}
