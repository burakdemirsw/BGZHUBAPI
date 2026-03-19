using System;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// AI Chat servisi - OpenAI ile sohbet işlemleri için.
    /// </summary>
    public interface IAiChatService
    {
        /// <summary>
        /// Müşteri mesajını AI'a gönderir ve yanıt alır.
        /// </summary>
        /// <param name="request">Chat isteği</param>
        /// <returns>AI yanıtı</returns>
        Task<AiChatResponse> SendMessageAsync(AiChatRequest request);
    }

    /// <summary>
    /// AI Chat isteği.
    /// </summary>
    public record AiChatRequest(
        Guid ConversationId,
        Guid CompanyId,
        string Message,
        Guid? UserId = null,
        Guid? AssistantId = null
    );

    /// <summary>
    /// AI Chat yanıtı.
    /// </summary>
    public record AiChatResponse(
        bool Success,
        string? Response,
        string? Error,
        string? Model,
        int? InputTokens,
        int? OutputTokens,
        int? TotalTokens,
        decimal? CostUsd,
        Guid? UserMessageId = null,
        Guid? AssistantMessageId = null,
        Guid? AiMessageId = null
    );
}
