namespace Extension.Application.DTOs.Sms;

/// <summary>
/// SMS gönderim denemesinin sonucu. Gönderim başarısız olsa bile çağıran akış (ör. doğrulama kodu)
/// kendi kararını verebilsin diye exception yerine sonuç döner.
/// </summary>
/// <param name="ProviderCode">Denenen sağlayıcı (telsam, netgsm); <c>ISmsSenderService</c> doldurur, sağlayıcıya gidilmediyse boştur.</param>
public sealed record SmsSendResult(
    bool IsSuccess,
    string? ProviderMessageId,
    string? ErrorCode,
    string? ErrorMessage,
    string? ProviderCode = null);
