using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Payment;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: mağazanın kartlı ödemeyi alacağı PayTR hesabı. Şirket kullanıcıdan çözülür; parola ve gizli anahtar geri dönmez.
/// </summary>
public interface IStorefrontPaymentAccountService
{
    Task<StorefrontPaymentAccountResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Bilgileri PayTR'de deneme formu açarak doğrular ve kaydeder; PayTR kabul etmezse kaydetmez.</summary>
    Task<StorefrontPaymentAccountResponse> SaveAsync(Guid userId, SaveStorefrontPaymentAccountRequest request, string? clientIp, CancellationToken cancellationToken = default);
}
