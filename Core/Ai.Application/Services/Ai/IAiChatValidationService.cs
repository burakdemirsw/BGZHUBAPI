using System.Threading.Tasks;

namespace Ai.Application.Services;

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
