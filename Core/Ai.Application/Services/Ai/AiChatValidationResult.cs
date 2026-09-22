namespace Ai.Application.Services;

/// <summary>
/// AI Chat validasyon sonucu. Null döndüğünde validasyon başarılı demektir.
/// </summary>
/// <param name="IsBlocked">Validasyon engel oluşturdu mu?</param>
/// <param name="Status">Hangi validasyondan döndüğünü belirten kısa kod (ör. "NO_SUBSCRIPTION", "ESCALATED").</param>
/// <param name="Description">Hatanın detaylı açıklaması.</param>
/// <param name="Message">Kullanıcıya gösterilecek mesaj.</param>
/// <param name="Response">AI Chat yanıtı olarak dönecek nesne.</param>
public record AiChatValidationResult(
    bool IsBlocked,
    string Status,
    string Description,
    string Message,
    AiChatResponse? Response);
