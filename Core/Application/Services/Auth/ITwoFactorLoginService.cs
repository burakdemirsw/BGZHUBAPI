using System;
using System.Threading.Tasks;
using Application.DTOs.Auth;
using Domain.Entities;

namespace Application.Services
{
    /// <summary>
    /// İki adımlı girişin e-posta kodu: üretir, gönderir, doğrular. Oturum açmaz (<see cref="IAuthService"/>).
    /// </summary>
    public interface ITwoFactorLoginService
    {
        /// <summary>Kullanıcının şirketinde iki adımlı doğrulama açık mı (şirket ayarı <c>two_factor_auth_enabled</c>)?</summary>
        Task<bool> IsRequiredAsync(User user);

        /// <summary>
        /// Şifresi doğrulanan kullanıcıya kod gönderir. Az önce gönderilmiş, hâlâ geçerli kod varsa yeni mail atmadan onu
        /// döner. Mail gönderilemezse <c>AppErrors.TwoFactorMailFailed</c>.
        /// </summary>
        Task<TwoFactorChallengeResponse> StartAsync(User user);

        /// <summary>Yarım kalan giriş için yeni kod gönderir; önceki kod geçersiz olur.</summary>
        Task<TwoFactorChallengeResponse> ResendAsync(Guid challengeId);

        /// <summary>Kodu doğrular ve tüketir; girişin sahibi kullanıcının kimliğini döner.</summary>
        Task<Guid> VerifyAsync(Guid challengeId, string? code);
    }
}
