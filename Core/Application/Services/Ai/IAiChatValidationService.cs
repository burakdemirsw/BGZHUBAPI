using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// AI Chat validasyon sonucu. Null döndüğünde validasyon başarılı demektir.
/// </summary>
public record AiChatValidationResult(
    bool IsBlocked,
    string Message,
    AiChatResponse? Response);

/// <summary>
/// Tek bir AI Chat validasyon kuralını temsil eder.
/// </summary>
public interface IAiChatValidator
{
    /// <summary>
    /// Validasyonun çalışma sırası. Düşük değer önce çalışır.
    /// </summary>
    int Order { get; }

    /// <summary>
    /// Validasyon kuralını çalıştırır. Null dönerse validasyon geçilmiştir.
    /// </summary>
    Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request);
}

/// <summary>
/// AI Chat validasyon servisi - Tüm validasyon kurallarını sırasıyla çalıştırır.
/// </summary>
public interface IAiChatValidationService
{
    /// <summary>
    /// Tüm validasyon kurallarını sırasıyla çalıştırır. İlk başarısız olan sonucu döner.
    /// </summary>
    Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request);
}
