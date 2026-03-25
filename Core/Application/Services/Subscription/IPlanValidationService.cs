using System;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Aktif abonelik planının limitlerini doğrulayan servis arayüzü.
    /// </summary>
    public interface IPlanValidationService
    {
        /// <summary>
        /// Şirketin aktif aboneliğindeki kullanıcı sayısı limitini kontrol eder.
        /// Limit aşılmışsa AppException fırlatır.
        /// </summary>
        Task ValidateMaxUserCountAsync(Guid companyId);

        /// <summary>
        /// Şirketin aktif aboneliğindeki mesaj sayısı limitini kontrol eder.
        /// Limit aşılmışsa AppException fırlatır.
        /// </summary>
        Task ValidateMaxMessageCountAsync(Guid companyId);

        /// <summary>
        /// Şirketin aktif aboneliğindeki bağlı web sitesi sayısı limitini kontrol eder.
        /// Limit aşılmışsa AppException fırlatır.
        /// </summary>
        Task ValidateMaxConnectedWebsitesAsync(Guid companyId);

        /// <summary>
        /// Şirketin aktif aboneliğindeki sosyal medya hesabı sayısı limitini kontrol eder.
        /// Limit aşılmışsa AppException fırlatır.
        /// </summary>
        Task ValidateMaxConnectedSocialMediaAccountCountAsync(Guid companyId);
    }
}
