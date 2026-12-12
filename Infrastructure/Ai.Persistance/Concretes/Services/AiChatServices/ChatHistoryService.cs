using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Enums;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Messages, AiMessages ve ConversationNotes'u birleştirerek
/// kronolojik sıralı chat geçmişi oluşturur.
/// </summary>
public class ChatHistoryService : IChatHistoryService
{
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
    public async Task<List<ChatHistoryItem>> GetChatHistoryAsync(Guid conversationId, int maxHistory = 20)
    {
        // 1. Messages (user/assistant mesajları)
        var messages = await _messageRepository
            .GetWhere(m => m.ConversationId == conversationId, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(maxHistory)
            .ToListAsync();

        // 2. AiMessages (function_call / function_call_output)
        var fcSource = nameof(AiMessageSource.function_call);
        var fcoSource = nameof(AiMessageSource.function_call_output);

        var aiMessages = await _aiMessageRepository
            .GetWhere(m => m.ConversationId == conversationId
                && (m.Source == fcSource || m.Source == fcoSource),
                tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(maxHistory)
            .ToListAsync();

        // 3. ConversationNotes
        var notes = await _conversationNoteRepository
            .GetWhere(n => n.ConversationId == conversationId, tracking: false)
            .OrderByDescending(n => n.CreatedDate)
            .Take(maxHistory)
            .ToListAsync();

        // 4. Birleştir ve CreatedDate'e göre sırala
        var history = messages
            .Select(m => new ChatHistoryItem(
                m.Id,
                m.CreatedDate,
                ChatHistoryItemType.Message,
                ResolveMessageSource(m),
                m.MessageContent,
                m.File,
                m.FileType,
                null,
                null,
                null))
            .Concat(aiMessages.Select(a => new ChatHistoryItem(
                a.Id,
                a.CreatedDate,
                a.Source == fcSource ? ChatHistoryItemType.FunctionCall : ChatHistoryItemType.FunctionCallOutput,
                a.Source,
                a.MessageText,
                null,
                null,
                a.Role,
                a.ToolName,
                a.ToolArgs)))
            .Concat(notes.Select(n => new ChatHistoryItem(
                n.Id,
                n.CreatedDate,
                ChatHistoryItemType.ConversationNote,
                "system",
                $"[KONUŞMA NOTU] {n.NoteText}",
                null,
                null,
                null,
                null,
                null)))
            .OrderBy(h => h.CreatedDate)
            .TakeLast(maxHistory)
            .ToList();

        return AiToolCallPairer.Pair(history);
    }

    /// <summary>
    /// AI yanıtları CreatedUserId olmadan (arka plan işleme) kaydedilebildiği için
    /// Source alanı öncelikli, CreatedUserId (insan temsilci yanıtı) ikincil ölçüttür.
    /// </summary>
    private static string ResolveMessageSource(Ai.Domain.Entities.Message message)
    {
        var isAssistant = string.Equals(message.Source, nameof(AiMessageSource.assistant), StringComparison.OrdinalIgnoreCase)
            || message.CreatedUserId.HasValue;

        return isAssistant ? nameof(AiMessageSource.assistant) : nameof(AiMessageSource.user);
    }
}
