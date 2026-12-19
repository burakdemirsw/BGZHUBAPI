using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Enums;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Messages, AiMessages ve ConversationNotes'u okuyup modele verilecek sohbet geçmişini oluşturur; neyin kalacağına ve
/// sıraya <see cref="ChatHistoryComposer"/> karar verir.
/// </summary>
public class ChatHistoryService : IChatHistoryService
{
    // Bir soruya birkaç mesaj yazılabilir; okunan mesaj yine de sınırlı kalır.
    private const int MaxMessagesPerQuestion = 4;
    private const int MaxToolRecords = 40;
    private const int MaxToolRecordCharacters = 60_000;

    // Önceki soruların özetlenen en çok araç kaydı (çağrı + sonuç)
    private const int MaxSummarizedToolRecords = 120;
    private const int MaxNotes = 20;

    // Yalnız internetten araştırılan cevabın kaydında bulunur
    private const string SourcesMarker = "\"Sources\":[";

    private readonly IMessageRepository _messageRepository;
    private readonly IAiMessageRepository _aiMessageRepository;
    private readonly IConversationNoteRepository _conversationNoteRepository;

    public ChatHistoryService(
        IMessageRepository messageRepository,
        IAiMessageRepository aiMessageRepository,
        IConversationNoteRepository conversationNoteRepository)
    {
        _messageRepository = messageRepository;
        _aiMessageRepository = aiMessageRepository;
        _conversationNoteRepository = conversationNoteRepository;
    }

    /// <inheritdoc />
    public async Task<List<ChatHistoryItem>> GetChatHistoryAsync(Guid conversationId, int maxQuestions = 10)
    {
        var messages = ChatHistoryComposer.KeepRecentQuestions(
            await GetMessagesAsync(conversationId, maxQuestions * MaxMessagesPerQuestion), maxQuestions);

        var toolRecordStart = ChatHistoryComposer.FindToolRecordStart(messages);
        var toolRecords = toolRecordStart is { } recordStart
            ? ChatHistoryComposer.LimitToolRecords(await GetToolRecordsAsync(conversationId, recordStart), MaxToolRecordCharacters)
            : [];

        // Önceki soruların araç kayıtları geçmişe girmez; cevaplarındaki sayıların dayanağı kısa özetle cevaba eklenir.
        if (toolRecordStart is { } summaryEnd && messages.Count > 0 && messages[0].CreatedDate < summaryEnd)
        {
            var summaries = ChatHistoryToolSummary.Summarize(await GetEarlierToolRecordsAsync(conversationId, messages[0].CreatedDate, summaryEnd));
            messages = ChatHistoryComposer.AttachToolSummaries(messages, summaries);
        }

        var notes = await GetNotesAsync(conversationId);

        return [.. notes, .. AiToolCallPairer.Pair(ChatHistoryComposer.Merge(messages, toolRecords))];
    }

    /// <inheritdoc />
    public async Task<List<ChatHistoryItem>> GetRecentToolCallsAsync(Guid conversationId, int maxCalls)
    {
        var fcSource = nameof(AiMessageSource.function_call);
        var openToolName = AiChatDataSourceTool.ToolName;

        // Sorgu metni gibi büyük argümanlar okunmaz: kaynağı yalnız açma çağrısının argümanı söyler
        var calls = await _aiMessageRepository
            .GetWhere(m => m.ConversationId == conversationId && m.Source == fcSource && m.ToolName != null, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(maxCalls)
            .Select(m => new { m.Id, m.CreatedDate, m.ToolName, ToolArgs = m.ToolName == openToolName ? m.ToolArgs : null })
            .ToListAsync();

        return calls
            .OrderBy(c => c.CreatedDate)
            .Select(c => new ChatHistoryItem(c.Id, c.CreatedDate, ChatHistoryItemType.FunctionCall, fcSource, null, null, c.ToolName, c.ToolArgs))
            .ToList();
    }

    /// <summary>
    /// Son mesajlar (eskiden yeniye). Kart içeriği (RenderPayloadJson) modele gitmediği için okunmaz; internetten araştırılan
    /// cevabın kaynakları eklenir, yoksa model önceki cevabındaki [1] işaretinin hangi sayfa olduğunu bilmez.
    /// </summary>
    private async Task<List<ChatHistoryItem>> GetMessagesAsync(Guid conversationId, int maxMessages)
    {
        var messages = await _messageRepository
            .GetWhere(m => m.ConversationId == conversationId, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(maxMessages)
            .Select(m => new
            {
                m.Id,
                m.CreatedDate,
                m.MessageContent,
                m.Source,
                m.CreatedUserId,
                SourcesJson = m.RenderPayloadJson != null && m.RenderPayloadJson.Contains(SourcesMarker) ? m.RenderPayloadJson : null
            })
            .ToListAsync();

        return messages
            .OrderBy(m => m.CreatedDate)
            .Select(m => new ChatHistoryItem(
                m.Id,
                m.CreatedDate,
                ChatHistoryItemType.Message,
                ResolveMessageSource(m.Source, m.CreatedUserId),
                AppendSources(m.MessageContent, m.SourcesJson),
                null,
                null,
                null))
            .ToList();
    }

    private static string? AppendSources(string? answer, string? renderPayloadJson)
    {
        if (string.IsNullOrEmpty(answer) || renderPayloadJson is null)
            return answer;

        try
        {
            var sources = JsonSerializer.Deserialize<AiChatRenderPayload>(renderPayloadJson)?.Sources;
            return sources is { Count: > 0 }
                ? $"{answer}\n\n(Ekranda listelenen internet kaynakları: {string.Join("; ", sources.Select(source => $"[{source.Number}] {source.Title} - {source.Url}"))})"
                : answer;
        }
        catch (JsonException)
        {
            // Kayıt okunamazsa cevap kaynaksız verilir
            return answer;
        }
    }

    /// <summary>Verilen andan sonra yazılan araç çağrıları ve sonuçları (eskiden yeniye).</summary>
    private async Task<List<ChatHistoryItem>> GetToolRecordsAsync(Guid conversationId, DateTime startDate)
    {
        var fcSource = nameof(AiMessageSource.function_call);
        var fcoSource = nameof(AiMessageSource.function_call_output);

        var toolRecords = await _aiMessageRepository
            .GetWhere(m => m.ConversationId == conversationId
                && m.CreatedDate >= startDate
                && (m.Source == fcSource || m.Source == fcoSource),
                tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(MaxToolRecords)
            .ToListAsync();

        return toolRecords
            .OrderBy(a => a.CreatedDate)
            .Select(a => new ChatHistoryItem(
                a.Id,
                a.CreatedDate,
                a.Source == fcSource ? ChatHistoryItemType.FunctionCall : ChatHistoryItemType.FunctionCallOutput,
                a.Source,
                a.MessageText,
                a.Role,
                a.ToolName,
                a.ToolArgs))
            .ToList();
    }

    /// <summary>
    /// İki an arasındaki araç çağrıları ve sonuçları (eskiden yeniye), yalnız özet için: metinlerin yalnız başı okunur.
    /// </summary>
    private async Task<List<ChatHistoryItem>> GetEarlierToolRecordsAsync(Guid conversationId, DateTime startDate, DateTime endDate)
    {
        var fcSource = nameof(AiMessageSource.function_call);
        var fcoSource = nameof(AiMessageSource.function_call_output);

        var toolRecords = await _aiMessageRepository
            .GetWhere(m => m.ConversationId == conversationId
                && m.CreatedDate >= startDate
                && m.CreatedDate < endDate
                && (m.Source == fcSource || m.Source == fcoSource),
                tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(MaxSummarizedToolRecords)
            .Select(m => new
            {
                m.Id,
                m.CreatedDate,
                m.Source,
                m.ToolName,
                ToolArgs = m.ToolArgs!.Substring(0, ChatHistoryToolSummary.ArgsHeadLength),
                MessageText = m.MessageText!.Substring(0, ChatHistoryToolSummary.OutputHeadLength)
            })
            .ToListAsync();

        return toolRecords
            .OrderBy(a => a.CreatedDate)
            .Select(a => new ChatHistoryItem(
                a.Id,
                a.CreatedDate,
                a.Source == fcSource ? ChatHistoryItemType.FunctionCall : ChatHistoryItemType.FunctionCallOutput,
                a.Source,
                a.MessageText,
                null,
                a.ToolName,
                a.ToolArgs))
            .ToList();
    }

    private async Task<List<ChatHistoryItem>> GetNotesAsync(Guid conversationId)
    {
        var notes = await _conversationNoteRepository
            .GetWhere(n => n.ConversationId == conversationId, tracking: false)
            .OrderByDescending(n => n.CreatedDate)
            .Take(MaxNotes)
            .ToListAsync();

        return notes
            .OrderBy(n => n.CreatedDate)
            .Select(n => new ChatHistoryItem(
                n.Id,
                n.CreatedDate,
                ChatHistoryItemType.ConversationNote,
                "system",
                $"[KONUŞMA NOTU] {n.NoteText}",
                null,
                null,
                null))
            .ToList();
    }

    /// <summary>
    /// Source alanı belirleyicidir: soru da cevap da soran kullanıcının kimliğiyle (CreatedUserId) kaydedilir.
    /// Kaynağı "user" olmayan kayıtta kullanıcı kimliği varsa insan temsilci yanıtıdır.
    /// </summary>
    private static string ResolveMessageSource(string? source, Guid? createdUserId)
    {
        if (string.Equals(source, nameof(AiMessageSource.user), StringComparison.OrdinalIgnoreCase))
            return nameof(AiMessageSource.user);

        var isAssistant = string.Equals(source, nameof(AiMessageSource.assistant), StringComparison.OrdinalIgnoreCase)
            || createdUserId.HasValue;

        return isAssistant ? nameof(AiMessageSource.assistant) : nameof(AiMessageSource.user);
    }
}
