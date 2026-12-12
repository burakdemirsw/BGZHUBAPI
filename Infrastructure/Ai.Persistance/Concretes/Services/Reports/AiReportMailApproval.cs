using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Repositories;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

internal enum AiReportMailApprovalState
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

/// <summary>
/// Gönderimin onayını denetler: model "onaylandı" dese de iş, aynı özet önceki bir yanıtta kullanıcıya gösterilmediyse
/// yapılmaz. Onay tek kullanımlıktır; aynı mail yeniden istenirse özet yeniden gösterilir.
/// </summary>
internal sealed class AiReportMailApproval(IAiMessageRepository aiMessageRepository)
{
    private const int ReferenceLength = 16;

    /// <summary>Yapılacak işin kısa özeti; rapor, alıcı ya da zaman değişirse değişir.</summary>
    internal static string CreateReference(params object?[] parts)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts))))[..ReferenceLength];

    internal async Task<AiReportMailApprovalState> GetStateAsync(AiReportMailChatContext context, string reference, CancellationToken cancellationToken)
    {
        // Bu turun araç kayıtları veritabanına yanıttan sonra yazılır.
        var current = context.PreviousExecutions.LastOrDefault(execution =>
            execution.ToolName == AiReportMailChatTool.ToolName && execution.ModelResultJson?.Contains(reference, StringComparison.Ordinal) == true);
        if (current is not null)
            return IsDone(current.ModelResultJson!) ? AiReportMailApprovalState.Done : AiReportMailApprovalState.WaitingUser;

        var source = nameof(AiMessageSource.function_call_output);
        var last = await aiMessageRepository
            .GetWhere(message => message.ConversationId == context.ConversationId
                && message.ToolName == AiReportMailChatTool.ToolName
                && message.Source == source
                && message.MessageText != null
                && message.MessageText.Contains(reference), tracking: false)
            .OrderByDescending(message => message.CreatedDate)
            .Select(message => message.MessageText!)
            .FirstOrDefaultAsync(cancellationToken);

        return last is null || IsDone(last) ? AiReportMailApprovalState.Missing : AiReportMailApprovalState.Given;
    }

    private static bool IsDone(string resultJson) => resultJson.Contains($"\"status\":\"{AiReportMailChatTool.DoneStatus}\"", StringComparison.Ordinal);
}
