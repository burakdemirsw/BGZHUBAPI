#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Domain.Entities;

namespace Application.Services
{
    /// <summary>Lisans ve kredi ödemelerinin PayTR mağazası (mağazaların kendi PayTR hesabıyla ilgisi yoktur).</summary>
    public interface IPayTrSettingsService
    {
        /// <summary>Kayıtlı ayar; hiç kaydedilmediyse kapalı ve boş ayar döner.</summary>
        Task<PayTrSetting> GetAsync(CancellationToken cancellationToken = default);

        Task<PayTrSettingsResponse> GetDetailAsync(CancellationToken cancellationToken = default);

        /// <summary>Kartla ödeme açılıyorsa bilgiler önce PayTR'de denenir; kabul edilmezse hiçbir şey kaydedilmez.</summary>
        Task<PayTrSettingsResponse> SaveAsync(
            SavePayTrSettingsRequest request, Guid userId, string? clientIp, string returnUrl, CancellationToken cancellationToken = default);

        /// <summary>Deneme ortamını açar / kapatır; PayTR bilgilerine dokunmaz, PayTR'de denenmez.</summary>
        Task<PayTrSettingsResponse> SaveSimulationAsync(SavePaymentSimulationRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Kart saklama ve otomatik yenilemeyi açar / kapatır; PayTR bilgilerine dokunmaz.</summary>
        Task<PayTrSettingsResponse> SaveAutoRenewAsync(SaveAutoRenewSettingRequest request, Guid userId, CancellationToken cancellationToken = default);
    }
}
