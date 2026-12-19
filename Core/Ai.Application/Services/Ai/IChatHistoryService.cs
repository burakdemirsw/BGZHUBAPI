using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// Konuşma geçmişini birleştiren servis.
/// Messages, AiMessages (function_call/function_call_output) ve ConversationNotes'u
/// modele verilecek sırayla tek listede döner.
/// </summary>
public interface IChatHistoryService
{
    /// <summary>
    /// Konuşmanın son sorularını cevaplarıyla, cevaplanmamış mesajları ve notları döner. Araç çağrıları ve sonuçları
    /// yalnız son sorudan gelir; cevaptan önce sıralanır.
    /// </summary>
    /// <param name="conversationId">Konuşma ID</param>
    /// <param name="maxQuestions">Cevabıyla birlikte tutulacak en fazla soru sayısı</param>
    /// <returns>Notlar, ardından soru → araç çağrıları → cevap sırasıyla geçmiş</returns>
    Task<List<ChatHistoryItem>> GetChatHistoryAsync(Guid conversationId, int maxQuestions = 10);

    /// <summary>
    /// Konuşmanın son araç çağrıları (eskiden yeniye), soru sınırı olmadan; yalnız adı okunur, argümanı yalnız kaynak açan
    /// çağrıda. Son soru araç kullanmadıysa geçmişte çağrı bulunmaz, sohbetin hangi kaynakla sürdüğü buradan anlaşılır.
    /// </summary>
    Task<List<ChatHistoryItem>> GetRecentToolCallsAsync(Guid conversationId, int maxCalls);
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
    string? Role,
    string? ToolName,
    string? ToolArgs)
{
    /// <summary>Soruya eklenen dosyaların modele verilecek parçaları; yoksa null.</summary>
    public List<OpenAiContentPart>? FileParts { get; init; }
}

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
