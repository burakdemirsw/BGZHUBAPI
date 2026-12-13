#nullable enable

namespace Application.DTOs.Auth;

/// <summary>
/// Şifre sıfırlama kodu isteğinin yanıtı. Adres kayıtlı olsa da olmasa da aynıdır: kimin kullanıcı olduğu sızdırılmaz.
/// </summary>
/// <param name="ExpiresInSeconds">Gönderilen kodun geçerlilik süresi.</param>
/// <param name="ResendAfterSeconds">Yeni kod istenebilmesi için beklenecek süre.</param>
public sealed record PasswordResetRequestedResponse(int ExpiresInSeconds, int ResendAfterSeconds);
