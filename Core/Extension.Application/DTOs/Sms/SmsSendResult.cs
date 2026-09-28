namespace Extension.Application.DTOs.Sms;

/// <summary>
/// SMS gönderim denemesinin sonucu. Gönderim başarısız olsa bile çağıran akış (ör. doğrulama kodu)
/// kendi kararını verebilsin diye exception yerine sonuç döner.
/// </summary>
public sealed record SmsSendResult(
    bool IsSuccess,
    string? ProviderMessageId,
    string? ErrorCode,
    string? ErrorMessage);
