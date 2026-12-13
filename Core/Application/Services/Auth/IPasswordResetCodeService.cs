using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Auth;

namespace Application.Services
{
    /// <summary>
    /// "Şifremi unuttum" kodu: üretir, e-postayla gönderir, doğrular. Şifreyi değiştirmez (<see cref="IAuthService"/>).
    /// </summary>
    public interface IPasswordResetCodeService
    {
        /// <summary>
        /// Kod isteğini kuyruğa alır ve hemen döner. Adresin kayıtlı olup olmadığı, mailin gidip gitmediği yanıttan ve
        /// yanıt süresinden anlaşılmaz.
        /// </summary>
        PasswordResetRequestedResponse Request(string email);

        /// <summary>
        /// Kuyruktaki isteği işler: adres engellenmemiş bir kullanıcıya aitse ve sınırlar dolmadıysa kod gönderir.
        /// </summary>
        Task SendAsync(string email, CancellationToken cancellationToken);

        /// <summary>
        /// Kullanıcının bekleyen kodunu doğrular ve tüketir. Kod yok, hatalı, süresi ya da deneme hakkı dolmuşsa
        /// <c>AppErrors.PasswordResetCodeInvalid</c>.
        /// </summary>
        Task VerifyAsync(Guid userId, string? code);
    }
}
