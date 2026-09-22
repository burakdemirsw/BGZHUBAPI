using System.Threading.Tasks;

namespace Ai.Application.Services;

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
