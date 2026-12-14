using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Repositories;
using Domain.Enums;
using Extension.Application.DTOs.Nebim;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

internal enum AiChatApprovalState
{
    /// <summary>Özet henüz gösterilmedi ya da onaylanan iş zaten yapıldı.</summary>
    Missing,

    /// <summary>Özet bu turda hazırlandı; kullanıcı daha görmedi.</summary>
    WaitingUser,

    /// <summary>Kullanıcı özeti gördükten sonra yeniden yazdı.</summary>
    Given,

    /// <summary>İş bu turda yapıldı.</summary>
    Done
}

/// <param name="PreviewJson">Kullanıcıya gösterilen özetin araç sonucu; yalnız <see cref="AiChatApprovalState.Given"/> durumunda dolu.</param>
internal sealed record AiChatApproval(AiChatApprovalState State, string? PreviewJson = null);

/// <summary>
/// Sohbetten yapılan, onay isteyen işin onayını denetler: model "onaylandı" dese de iş, aynı özet önceki bir yanıtta
/// kullanıcıya gösterilmediyse yapılmaz. Onay tek kullanımlıktır; aynı iş yeniden istenirse özet yeniden gösterilir.
/// Aracın sonucunda <c>reference</c> ve <c>status</c> alanları bulunur.
/// </summary>
internal sealed class AiChatActionApproval(IAiMessageRepository aiMessageRepository)
{
    /// <summary>Özet gösterilecek, iş yapılmadı.</summary>
    internal const string WaitingStatus = "needs_confirmation";

    /// <summary>Onay kullanıldı.</summary>
    internal const string DoneStatus = "done";

    private const int ReferenceLength = 16;

    /// <summary>Yapılacak işin kısa özeti; işin herhangi bir ayrıntısı değişirse değişir.</summary>
    internal static string CreateReference(params object?[] parts)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts))))[..ReferenceLength];

    /// <summary>Modelin verdiği metin bir özetin kimliği olabilir mi; kısa metin başka bir özetle eşleşmesin.</summary>
    internal static bool IsReference(string text)
        => text.Length == ReferenceLength && text.All(char.IsAsciiHexDigitLower);

    /// <param name="previousExecutions">Bu turda daha önce çalışan araçlar.</param>
    internal async Task<AiChatApproval> FindAsync(
        Guid conversationId,
        IReadOnlyList<NebimToolExecutionResponse> previousExecutions,
        string toolName,
        string reference,
        CancellationToken cancellationToken)
    {
        // Bu turun araç kayıtları veritabanına yanıttan sonra yazılır.
        var current = previousExecutions.LastOrDefault(execution =>
            execution.ToolName == toolName && execution.ModelResultJson?.Contains(reference, StringComparison.Ordinal) == true);
        if (current is not null)
            return new AiChatApproval(IsDone(current.ModelResultJson!) ? AiChatApprovalState.Done : AiChatApprovalState.WaitingUser);

        var source = nameof(AiMessageSource.function_call_output);
        var last = await aiMessageRepository
            .GetWhere(message => message.ConversationId == conversationId
                && message.ToolName == toolName
                && message.Source == source
                && message.MessageText != null
                && message.MessageText.Contains(reference), tracking: false)
            .OrderByDescending(message => message.CreatedDate)
            .Select(message => message.MessageText!)
            .FirstOrDefaultAsync(cancellationToken);

        return last is null || IsDone(last)
            ? new AiChatApproval(AiChatApprovalState.Missing)
            : new AiChatApproval(AiChatApprovalState.Given, last);
    }

    private static bool IsDone(string resultJson) => resultJson.Contains($"\"status\":\"{DoneStatus}\"", StringComparison.Ordinal);
}
