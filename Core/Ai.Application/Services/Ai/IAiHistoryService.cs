using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI konuşma geçmişi servisi - mesaj geçmişini yönetir ve OpenAI formatında hazırlar.
    /// </summary>
    public interface IAiHistoryService
    {
        /// <summary>
        /// Konuşma geçmişini OpenAI formatında hazırlar.
        /// function_call ve function_call_output çiftlerini doğrular.
        /// </summary>
        /// <param name="request">Geçmiş oluşturma isteği</param>
        /// <returns>OpenAI formatında mesaj listesi</returns>
        Task<AiHistoryResult> BuildHistoryMessagesAsync(AiHistoryRequest request);

        /// <summary>
        /// Mesajı veritabanına ve cache'e kaydeder.
        /// </summary>
        /// <param name="request">Kaydetme isteği</param>
        /// <returns>Kaydedilen mesajın ID'si</returns>
        Task<AiSaveMessageResult> SaveMessageAsync(AiSaveMessageRequest request);

        /// <summary>
        /// Cache'i temizler (opsiyonel, belirli konuşma için).
        /// </summary>
        /// <param name="conversationId">Konuşma ID (null ise tüm cache temizlenir)</param>
        void ClearCache(Guid? conversationId = null);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // AI HISTORY RECORDS
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Geçmiş oluşturma isteği.
    /// </summary>
    public record AiHistoryRequest(
        Guid UserId,
        Guid ConversationId,
        Guid? AssistantId = null,
        int Limit = 30,
        bool ForceRefresh = false
    );

    /// <summary>
    /// Geçmiş oluşturma sonucu.
    /// </summary>
    public record AiHistoryResult(
        bool Success,
        string? Error,
        List<AiHistoryMessage>? Messages
    );

    /// <summary>
    /// OpenAI formatında geçmiş mesajı.
    /// </summary>
    public record AiHistoryMessage
    {
        /// <summary>
        /// Mesaj tipi: user, assistant, function_call, function_call_output
        /// </summary>
        public string Role { get; init; } = "";

        /// <summary>
        /// Mesaj içeriği (user/assistant için).
        /// </summary>
        public string? Content { get; init; }

        /// <summary>
        /// Mesaj tipi (function_call/function_call_output için): "function_call" veya "function_call_output"
        /// </summary>
        public string? Type { get; init; }

        /// <summary>
        /// Tool call ID (function_call/function_call_output için).
        /// </summary>
        public string? CallId { get; init; }

        /// <summary>
        /// Tool adı (function_call için).
        /// </summary>
        public string? Name { get; init; }

        /// <summary>
        /// Tool argümanları JSON (function_call için).
        /// </summary>
        public string? Arguments { get; init; }

        /// <summary>
        /// Tool çıktısı (function_call_output için).
        /// </summary>
        public string? Output { get; init; }
    }

    /// <summary>
    /// Mesaj kaydetme isteği.
    /// </summary>
    public record AiSaveMessageRequest(
        Guid UserId,
        Guid ConversationId,
        string Role,
        string Message,
        string? Model = null,
        string? Source = null,
        Guid? AssistantId = null,
        string? ResponseId = null,
        string? ToolCallId = null,
        string? ToolName = null,
        string? ToolArgs = null,
        int? InputTokens = null,
        int? OutputTokens = null,
        int? TotalTokens = null,
        decimal? CostUsd = null,
        string? File = null,
        string? FileType = null,
        bool OnlyAiMessage = false
    );

    /// <summary>
    /// Mesaj kaydetme sonucu.
    /// </summary>
    public record AiSaveMessageResult(
        bool Success,
        string? Error,
        Guid? MessageId,
        Guid? AiMessageId
    );
}
