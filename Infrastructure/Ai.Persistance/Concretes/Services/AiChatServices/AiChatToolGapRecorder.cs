#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiToolGap;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Domain.Enums;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Bir sorunun araç yetersizliği kayıtlarının ortak alanları.</summary>
internal sealed record AiChatToolGapScope(Guid CompanyId, Guid ConversationId, Guid UserMessageId, Guid? UserId, string RequestText);

/// <summary>Araçların soruyu karşılayamadığı durumları kaydeder; kayıt servisi hata fırlatmaz, sohbet etkilenmez.</summary>
internal sealed class AiChatToolGapRecorder(IAiToolGapService gapService)
{
    /// <summary>Kullanıcının seçtiği kaynakta soruya uygun araç yoksa kaydeder.</summary>
    public async Task RecordSelectionAsync(AiChatToolGapScope scope, AiChatOpenExtension extension, CancellationToken cancellationToken)
    {
        if (AiToolGapDetector.DetectSelectionGap(scope.RequestText, extension.IsErp, extension.ToolSelection, extension.CodeTools.Count) is { } gap)
            await RecordAsync(scope, extension.Info.ExtensionId, gap.Reason, cancellationToken, contextJson: gap.ContextJson);
    }

    /// <summary>Araç hata verdiyse ya da sonuç dönmediyse kaydeder.</summary>
    /// <param name="extensionId">Aracın kaynağı; bilinmiyorsa null.</param>
    public async Task RecordExecutionAsync(
        AiChatToolGapScope scope, Guid? extensionId, string? toolName, string? argumentsJson, NebimToolExecutionResponse execution, CancellationToken cancellationToken)
    {
        // Kaynak açma, dosya okuma ve düzenleme firmanın verisiyle ilgili bir eksik göstermez
        if (AiChatDataSourceTool.IsOpenTool(toolName) || AiChatFileTool.IsFileTool(toolName ?? string.Empty) || AiChatFileEditTool.IsEditTool(toolName))
            return;

        if (AiToolGapDetector.DetectExecutionGap(execution) is { } reason)
            await RecordAsync(scope, extensionId, reason, cancellationToken, toolName, argumentsJson, execution.Error);
    }

    public Task RecordRoundLimitAsync(AiChatToolGapScope scope, Guid? extensionId, string contextJson, CancellationToken cancellationToken)
        => RecordAsync(scope, extensionId, AiToolGapReasonCode.ToolRoundLimitReached, cancellationToken, contextJson: contextJson);

    private Task RecordAsync(
        AiChatToolGapScope scope,
        Guid? extensionId,
        AiToolGapReasonCode reason,
        CancellationToken cancellationToken,
        string? toolName = null,
        string? toolArgumentsJson = null,
        string? errorMessage = null,
        string? contextJson = null)
        => gapService.RecordAsync(new RecordAiToolGapRequest(
            reason,
            scope.CompanyId,
            extensionId,
            scope.ConversationId,
            scope.UserMessageId,
            scope.UserId,
            AssistantId: null,
            scope.RequestText,
            toolName,
            toolArgumentsJson,
            errorMessage,
            contextJson), cancellationToken);
}
