#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Ai.Persistance.Concretes.Services.AiChatServices.Mail;
using Ai.Persistance.Concretes.Services.Reports;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <param name="Toolset">Bu istekte modele sunulan araçlar; sunulmayan araç çalıştırılmaz.</param>
/// <param name="Question">Kullanıcının bu sorudaki mesajı.</param>
/// <param name="Files">Sohbetin dosyaları; bu soruda hazırlananlar dahil.</param>
/// <param name="Outcome">Sorunun o ana kadar biriken durumu.</param>
/// <param name="OnNote">Uzun süren aracın ara cümleleri ekrana yazılır.</param>
internal sealed record AiChatToolCallContext(
    AiChatRequest Request,
    AiChatToolset Toolset,
    string Question,
    IReadOnlyList<AiChatConversationFile> Files,
    AiChatAnswerOutcome Outcome,
    Action<string> OnNote)
{
    /// <summary>Bu soruda daha önce çalışan araçlar.</summary>
    public IReadOnlyList<NebimToolExecutionResponse> PreviousExecutions => Outcome.ToolExecutions;
}

/// <summary>Modelin çağırdığı aracı çalıştırır; yapılamayan iş modele başarısız sonuç olarak döner.</summary>
internal sealed class AiChatToolExecutor(
    IAiReportChatTool reportChatTool,
    IAiSavedReportChatTool savedReportChatTool,
    IAiReportMailChatTool reportMailChatTool,
    IAiChatMailChatTool chatMailTool,
    IAiMemoryChatTool memoryChatTool,
    INebimCustomQueryChatTool customQueryChatTool,
    INebimCustomQueryService customQueryService,
    INebimToolRouter nebimToolRouter,
    IMarketplaceChangeChatTool marketplaceChangeChatTool,
    IMarketplaceToolRouter marketplaceToolRouter,
    IMarketplaceListReader marketplaceListReader,
    IAppActionChatTool appActionChatTool,
    AiChatFileTool fileTool,
    AiChatFileEditTool fileEditTool,
    ILogger<AiChatToolExecutor> logger)
{
    private const string ClosedCustomQueryMessage = "Bu sorgu Özel Sorgular ekranından kapatılmış, kullanma. Soruyu " + NebimCustomQueryTools.RunOnce + " ile yeni sorgu yazarak cevapla.";

    /// <summary>Kayıt değiştirmeden önce kendisi özet gösterip kullanıcının sonraki mesajdaki onayını arayan araç.</summary>
    public bool AsksForApproval(string toolName)
        => marketplaceChangeChatTool.RequiresApproval(toolName)
            || reportMailChatTool.IsReportMailTool(toolName)
            || chatMailTool.IsMailTool(toolName)
            || appActionChatTool.RequiresApproval(toolName);

    /// <param name="argumentsJson">Aracın argümanları, adım açıklaması çıkarılmış.</param>
    public async Task<NebimToolExecutionResponse> ExecuteAsync(
        AiChatToolCallContext context, string? toolName, string? argumentsJson, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(toolName))
            return Failure(string.Empty, "Tool name is required.");

        // Yalnızca bu turda modele sunulan tool'lar çalıştırılır. Eski prompt'lardan kalma ya da uydurulmuş bir ad
        // turu düşürmez; modele hata olarak döner, model kullanıcıya düzgün yanıt verir ve durum AiToolGaps'e kaydedilir.
        if (!context.Toolset.OfferedTools.TryGetValue(toolName, out var offeredTool))
        {
            logger.LogWarning("Model bu turda sunulmayan bir tool çağırdı. Tool={ToolName}, ConversationId={ConversationId}", toolName, context.Request.ConversationId);
            return Failure(toolName, $"Tool '{toolName}' is not available. Use only the provided tools; if none fits, tell the user this request is not supported yet.");
        }

        var arguments = AiToolArgumentResolver.Resolve(argumentsJson, context.PreviousExecutions, logger);
        if (await TryExecuteChatToolAsync(context, toolName, arguments, cancellationToken) is { } execution)
            return execution;

        return context.Toolset.FindOwner(toolName) is { IsErp: false }
            ? await ExecuteMarketplaceToolAsync(context, toolName, arguments, cancellationToken)
            : await ExecuteErpToolAsync(context.Request.CompanyId, offeredTool, arguments, cancellationToken);
    }

    /// <summary>Eklentinin değil sohbetin araçları; araç bunlardan biri değilse null.</summary>
    private async Task<NebimToolExecutionResponse?> TryExecuteChatToolAsync(
        AiChatToolCallContext context, string toolName, string arguments, CancellationToken cancellationToken)
    {
        var request = context.Request;
        if (AiChatFileTool.IsFileTool(toolName))
            return await fileTool.ExecuteAsync(context.Files, arguments, cancellationToken);

        if (AiChatFileEditTool.IsEditTool(toolName) && request.UserId is { } userId)
            return await fileEditTool.ExecuteAsync(
                new AiChatFileEditContext(
                    request.CompanyId, userId, request.ConversationId, context.Question, context.Files, context.Outcome, context.OnNote),
                arguments, cancellationToken);

        if (reportChatTool.IsReportTool(toolName))
            return await reportChatTool.ExecuteAsync(new AiReportChatContext(request.CompanyId, request.UserId, request.ConversationId), arguments, cancellationToken);

        if (savedReportChatTool.IsSavedReportTool(toolName))
            return await savedReportChatTool.ExecuteAsync(request.CompanyId, request.UserId, arguments, cancellationToken);

        if (reportMailChatTool.IsReportMailTool(toolName))
            return await reportMailChatTool.ExecuteAsync(
                new AiReportMailChatContext(request.CompanyId, request.UserId, request.ConversationId, context.PreviousExecutions), arguments, cancellationToken);

        if (chatMailTool.IsMailTool(toolName))
            return await chatMailTool.ExecuteAsync(
                new AiReportMailChatContext(request.CompanyId, request.UserId, request.ConversationId, context.PreviousExecutions), arguments, cancellationToken);

        if (memoryChatTool.IsMemoryTool(toolName))
            return await memoryChatTool.ExecuteAsync(new AiMemoryChatContext(request.UserId, request.ConversationId), toolName, arguments, cancellationToken);

        if (customQueryChatTool.IsCustomQueryChatTool(toolName))
            return await customQueryChatTool.ExecuteAsync(
                new NebimCustomQueryChatContext(request.CompanyId, request.UserId, request.ConversationId, context.PreviousExecutions), toolName, arguments, cancellationToken);

        if (appActionChatTool.IsAppActionTool(toolName))
            return await appActionChatTool.ExecuteAsync(
                new AppActionChatContext(request.CompanyId, request.UserId, request.ConversationId, context.PreviousExecutions), toolName, arguments, cancellationToken);

        return null;
    }

    private async Task<NebimToolExecutionResponse> ExecuteMarketplaceToolAsync(
        AiChatToolCallContext context, string toolName, string arguments, CancellationToken cancellationToken)
    {
        var request = context.Request;
        if (marketplaceChangeChatTool.RequiresApproval(toolName))
            return await marketplaceChangeChatTool.ExecuteAsync(
                new MarketplaceChangeChatContext(request.CompanyId, request.ConversationId, context.PreviousExecutions), toolName, arguments, cancellationToken);

        var result = await marketplaceToolRouter.ExecuteToolAsync(request.CompanyId, toolName, arguments, cancellationToken);
        return new NebimToolExecutionResponse(
            result.Success,
            result.ToolName,
            result.ToolName,
            AiChatRenderPayloadBuilder.MarketplaceSelectRouteType,
            result.DataJson ?? "{}",
            result.RowCount,
            null,
            result.ErrorMessage)
        {
            TotalCount = result.TotalCount,
            IsShownOnScreen = result.IsShownOnScreen,
            ModelResultJson = result.ModelResultJson,
            ModelDataJson = result.ModelDataJson,
            ArgumentsJson = arguments,
            IsExportable = marketplaceListReader.CanRead(toolName)
        };
    }

    private async Task<NebimToolExecutionResponse> ExecuteErpToolAsync(Guid companyId, OpenAiTool tool, string arguments, CancellationToken cancellationToken)
    {
        // Kapatılan sorgunun kaydı durur; modelin onu eski bir sohbetten hatırlayıp çalıştırması burada engellenir.
        if (NebimCustomQueryTools.IsRun(tool.Name) && await customQueryService.IsClosedAsync(companyId, arguments, cancellationToken))
            return Failure(tool.Name, ClosedCustomQueryMessage);

        var result = await nebimToolRouter.ExecuteToolAsync(companyId, tool.Name, arguments, cancellationToken);
        var isPreparation = NebimCustomQueryTools.IsPreparation(tool.Name);
        var execution = result with
        {
            ArgumentsJson = arguments,
            IsShownOnScreen = !isPreparation,
            IsExportable = !isPreparation && ExtensionToolTypes.FromDescription(tool.Description) == ExtensionToolTypes.Read
        };

        await customQueryService.RecordRunAsync(companyId, execution, cancellationToken);
        return execution with { DisplayName = await customQueryService.GetDisplayNameAsync(companyId, execution, cancellationToken) };
    }

    internal static NebimToolExecutionResponse Failure(string toolName, string message)
        => new(false, toolName, toolName, string.Empty, "{}", null, null, message);
}
