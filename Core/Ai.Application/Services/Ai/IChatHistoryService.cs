using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// Konuşma geçmişini birleştiren servis.
/// Messages, AiMessages (function_call/function_call_output) ve ConversationNotes'u
/// CreatedDate'e göre sıralı birleşik bir liste olarak döner.
/// </summary>
public interface IChatHistoryService
{
    /// <summary>
    /// Bir konuşmaya ait birleşik chat geçmişini döner.
    /// </summary>
    /// <param name="conversationId">Konuşma ID</param>
    /// <param name="maxHistory">Maksimum geçmiş öğe sayısı</param>
    /// <returns>CreatedDate'e göre sıralı birleşik geçmiş</returns>
    Task<List<ChatHistoryItem>> GetChatHistoryAsync(Guid conversationId, int maxHistory = 20);
}

/// <summary>
/// Messages, AiMessages ve ConversationNotes'un birleşik geçmiş öğesi.
/// </summary>
public record ChatHistoryItem(
    Guid? Id,
    DateTime CreatedDate,
    ChatHistoryItemType ItemType,
    string? Source,
    string? MessageText,
    string? File,
    string? FileType,
    string? Role,
    string? ToolName,
    string? ToolArgs);

/// <summary>
/// Chat geçmişi öğe tipi.
/// </summary>
public enum ChatHistoryItemType
{
    /// <summary>
    /// Messages tablosundan gelen mesaj (user/assistant).
    /// </summary>
    Message,

    /// <summary>
    /// AiMessages tablosundan gelen function_call kaydı.
    /// </summary>
    FunctionCall,

    /// <summary>
    /// AiMessages tablosundan gelen function_call_output kaydı.
    /// </summary>
    FunctionCallOutput,

    /// <summary>
    /// ConversationNotes tablosundan gelen not.
    /// </summary>
    ConversationNote
}
