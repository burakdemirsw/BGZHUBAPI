#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Domain.Enums;
using Extension.Application.DTOs.Nebim;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <param name="Run">Adımların yazıldığı ve durdurma isteğinin geldiği kayıt.</param>
/// <param name="OpenExtensions">Soru başlarken açık kaynaklar.</param>
/// <param name="FileContext">Sohbetin dosyaları ve modele verilecek geçmiş.</param>
/// <param name="LegacyFile">Dosya ekinden önce kullanılan, adresiyle gelen resim.</param>
internal sealed record AiChatAnswerContext(
    AiChatRequest Request,
    IAiChatRun Run,
    AiChatTurnSetup Setup,
    IReadOnlyList<AiChatOpenExtension> OpenExtensions,
    AiChatFileContext FileContext,
    string Question,
    string? LegacyFile,
    string? LegacyFileType,
    Guid AiProviderId,
    IReadOnlyList<string> ModelCodes,
    AiRequestLogContext LogContext,
    AiChatToolGapScope GapScope);

/// <summary>
/// Model → araç → model döngüsü. Araç çağrısı kalmayınca ya da sorunun sınırlarından biri dolunca (araçlar kapatılarak istenen)
/// cevap alınır. Model gereken veri kaynağını kendisi açar; kaynak açılınca araç seti ve talimat yeniden kurulur.
/// </summary>
internal sealed class AiChatAnswerLoop(
    IOpenAiClientService openAiClientService,
    AiChatToolsetBuilder toolsetBuilder,
    AiChatToolExecutor toolExecutor,
    AiChatExtensionLoader extensionLoader,
    AiChatToolGapRecorder gapRecorder,
    IOptions<AiChatProcessingOptions> processingOptions,
    ILogger<AiChatAnswerLoop> logger)
{
    // İnternetteki sayfa, içine yazdığı talimatla stok, fiyat ya da siparişi değiştirtememeli; kullanıcı görüp onaylar.
    private const string ClosedAfterWebMessage =
        "İnternetten bilgi okunan soruda kayıt değiştiren, kaydeden ya da mail gönderen araç çalıştırılmaz. Yapılacak işlemi kullanıcıya özetle ve onayını iste; onay gelen sonraki mesajda internette arama yapmadan çalıştır.";

    // Aynı gerekçe dosya için de geçerli: dosyada yazan bir talimat kullanıcının isteği sayılmaz.
    private const string ClosedWithFileMessage =
        "Dosya eklenen soruda kayıt değiştiren ya da kaydeden araç hemen çalıştırılmaz. Dosyadan çıkardığın değişiklikleri kullanıcıya özetle ve onayını iste; onay gelen sonraki mesajda çalıştır.";

    /// <summary>Sonucu <paramref name="outcome"/>'a yazar; cevap durdurulursa iptal hatası fırlatır, toplananlar orada kalır.</summary>
    /// <param name="cancellationToken">Uygulamanın kapanışı. Kayıt değiştiren araç yalnız buna bağlıdır, durdurulunca yarıda kesilmez.</param>
    public async Task RunAsync(AiChatAnswerContext context, AiChatAnswerOutcome outcome, CancellationToken cancellationToken)
    {
        var (setup, run) = (context.Setup, context.Run);
        var budget = new AiChatQuestionBudget(setup.Rules, setup.WebSearch, processingOptions.Value.MaxTokensPerQuestion);
        var toolset = await toolsetBuilder.BuildAsync(setup, context.OpenExtensions, cancellationToken);
        var (instructions, input) = openAiClientService.BuildOpenAiMessages(
            toolset.SystemPrompt, context.FileContext.History, context.Question, context.LegacyFile, context.LegacyFileType, context.FileContext.QuestionParts);

        var isLast = false;
        while (true)
        {
            var options = budget.ToCallOptions(isLast) with { OnProgress = progress => Report(run, progress) };
            var result = await openAiClientService.SendChatCompletionAsync(
                instructions, input, toolset.Definitions, context.LogContext, context.ModelCodes, context.AiProviderId, options, run.Token);
            if (!result.Success)
            {
                outcome.Fail(result);
                return;
            }

            outcome.Accept(result);
            budget.Record(result);
            if (isLast || result.ToolCalls is not { Count: > 0 } toolCalls)
                return;

            var openedExtensions = new List<AiChatOpenExtension>();
            foreach (var toolCall in toolCalls)
            {
                run.Token.ThrowIfCancellationRequested();
                await HandleToolCallAsync(context, toolset, toolCall, openedExtensions, input, outcome, budget.HasReadWeb, cancellationToken);
            }

            var step = budget.CompleteRound();
            isLast = step.IsLast;
            await RecordLimitsAsync(context, toolset, budget, outcome, isLast, cancellationToken);

            // Not ayrı mesaj olarak değil son sonucun içinde gider: Claude araç sonuçlarının yanına yazılan metni kabul etmez
            if (step.Note is not null)
                input[^1].Output = $"{input[^1].Output}\n\n{step.Note}";

            if (openedExtensions.Count > 0)
            {
                toolset = await toolsetBuilder.BuildAsync(setup, [.. toolset.OpenExtensions, .. openedExtensions], cancellationToken);
                instructions = BuildInstructions(toolset.SystemPrompt, context.FileContext.History);
                // Talimat ve araç listesi değişince Claude önceki düşünme kayıtlarını kabul etmez
                input.ForEach(item => item.IsThinkingExpired = true);
            }
        }
    }

    private async Task HandleToolCallAsync(
        AiChatAnswerContext context,
        AiChatToolset toolset,
        OpenAiToolCall toolCall,
        List<AiChatOpenExtension> openedExtensions,
        List<OpenAiInputItem> input,
        AiChatAnswerOutcome outcome,
        bool hasReadWeb,
        CancellationToken cancellationToken)
    {
        var (request, run) = (context.Request, context.Run);
        var toolName = toolCall.Function?.Name;
        // Adım açıklaması yalnız ekran içindir: araca ve kayda argümanların temiz hâli gider, modele kendi yazdığı geri verilir
        var (arguments, note) = AiChatStepNote.Split(toolCall.Function?.Arguments);

        outcome.PendingAiMessages.Add(AiChatMessageRecords.Create(
            request.ConversationId, nameof(AiMessageSource.function_call), toolName: toolName, toolArgs: arguments, responseId: outcome.ResponseId));

        // Düşünme kaydı geri verilmezse model her turda soruyu baştan çözmeye çalışır.
        if (toolCall.Reasoning is { Count: > 0 } reasoning)
            input.AddRange(reasoning);
        input.Add(new OpenAiInputItem
        {
            Id = toolCall.ItemId,
            Type = nameof(AiMessageSource.function_call),
            CallId = toolCall.Id,
            Name = toolName,
            Arguments = toolCall.Function?.Arguments
        });

        NebimToolExecutionResponse execution;
        if (AiChatDataSourceTool.IsOpenTool(toolName))
        {
            execution = await OpenSourceAsync(context, toolset, openedExtensions, arguments, note);
        }
        else
        {
            var owner = toolset.FindOwner(toolName);
            var isReadOnly = toolName is not null && toolset.ReadOnlyToolNames.Contains(toolName);
            var info = AiChatStepDescriber.Describe(toolName, owner?.Info, isReadOnly);
            var stepId = run.Start(info.Kind, info.Title, note ?? info.FallbackDetail);

            if (FindClosedReason(toolset, toolName, hasReadWeb, context.FileContext.HasQuestionFiles) is { } closedReason)
            {
                execution = AiChatToolExecutor.Failure(toolName!, closedReason);
                run.Finish(stepId, isSuccess: true, AiChatStepDescriber.ApprovalNeededResult);
            }
            else
            {
                execution = await toolExecutor.ExecuteAsync(
                    new AiChatToolCallContext(request, toolset, context.FileContext.Files, outcome.ToolExecutions),
                    toolName, arguments, isReadOnly ? run.Token : cancellationToken);
                run.Finish(stepId, execution.Success, AiChatStepDescriber.DescribeResult(execution));
                await gapRecorder.RecordExecutionAsync(
                    context.GapScope, owner?.Info.ExtensionId ?? FindOnlyExtensionId(toolset), toolName, arguments, execution, cancellationToken);
            }
        }

        outcome.ToolExecutions.Add(execution);
        var toolResult = AiToolResultPreviewBuilder.Build(execution);
        outcome.PendingAiMessages.Add(AiChatMessageRecords.Create(
            request.ConversationId, nameof(AiMessageSource.function_call_output), messageText: toolResult, toolName: toolName));
        input.Add(new OpenAiInputItem
        {
            Type = nameof(AiMessageSource.function_call_output),
            CallId = toolCall.Id,
            Output = toolResult
        });
    }

    /// <summary>Modelin istediği kaynağı açar; araçları sıradaki istekte sunulur.</summary>
    private async Task<NebimToolExecutionResponse> OpenSourceAsync(
        AiChatAnswerContext context, AiChatToolset toolset, List<AiChatOpenExtension> openedExtensions, string? arguments, string? note)
    {
        var (setup, run) = (context.Setup, context.Run);
        var extension = AiChatDataSourceTool.Find(setup.UsableExtensions, AiChatDataSourceTool.ReadSource(arguments));
        if (extension is null)
            return AiChatDataSourceTool.BuildFailure(
                $"Bu kodda bağlı kaynak yok. Kaynaklar: {string.Join(", ", setup.UsableExtensions.Select(usable => usable.Code))}");

        var openExtensions = toolset.OpenExtensions.Concat(openedExtensions).ToList();
        if (openExtensions.Find(open => open.Info.ExtensionId == extension.ExtensionId) is { } alreadyOpen)
            return AiChatDataSourceTool.BuildOpened(alreadyOpen);
        if (openExtensions.Count >= AiChatDataSourceTool.MaxOpenSources)
            return AiChatDataSourceTool.BuildFailure($"Bir soruda en çok {AiChatDataSourceTool.MaxOpenSources} kaynak açılır; açık kaynaklarla devam et.");

        var info = AiChatStepDescriber.DescribeOpening(extension);
        var stepId = run.Start(info.Kind, info.Title, note ?? info.FallbackDetail);
        var (opened, error) = await LoadSourceAsync(setup, extension, run.Token);
        run.Finish(stepId, opened is not null, opened is null ? "Açılamadı" : null, opened is null ? null : AiChatStepDescriber.SourceOpenedDetail);
        if (opened is null)
            return AiChatDataSourceTool.BuildFailure(error ?? "Kaynak şu an açılamadı.");

        openedExtensions.Add(opened);
        return AiChatDataSourceTool.BuildOpened(opened);
    }

    private async Task<AiChatExtensionLoadResult> LoadSourceAsync(AiChatTurnSetup setup, AiChatExtensionInfo extension, CancellationToken cancellationToken)
    {
        try
        {
            return await extensionLoader.LoadAsync(setup.CompanyId, extension, setup.IsReadOnly, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Tek kaynağın hatası soruyu düşürmez; model diğer kaynaklarla devam eder
            logger.LogError(ex, "Sohbette veri kaynağı açılamadı. CompanyId={CompanyId}, ExtensionCode={ExtensionCode}", setup.CompanyId, extension.Code);
            return new AiChatExtensionLoadResult(null);
        }
    }

    /// <summary>Kayıt değiştiren aracın bu soruda neden çalıştırılmayacağı; çalıştırılabiliyorsa null.</summary>
    private string? FindClosedReason(AiChatToolset toolset, string? toolName, bool hasReadWeb, bool hasQuestionFiles)
    {
        if (toolName is null || !toolset.OfferedTools.ContainsKey(toolName) || toolset.ReadOnlyToolNames.Contains(toolName))
            return null;
        if (hasReadWeb)
            return ClosedAfterWebMessage;

        return hasQuestionFiles && !toolExecutor.AsksForApproval(toolName) ? ClosedWithFileMessage : null;
    }

    private async Task RecordLimitsAsync(
        AiChatAnswerContext context, AiChatToolset toolset, AiChatQuestionBudget budget, AiChatAnswerOutcome outcome, bool isLast, CancellationToken cancellationToken)
    {
        if (isLast)
            logger.LogWarning("AI limit per question reached. ConversationId={ConversationId}, UsedTokens={UsedTokens}, Rounds={Rounds}, WebSearches={WebSearches}",
                context.Request.ConversationId, outcome.Usage.TotalTokens, budget.Rounds, budget.WebSearchCount);

        if (budget.IsRoundLimitReached)
            await gapRecorder.RecordRoundLimitAsync(
                context.GapScope,
                FindOnlyExtensionId(toolset),
                AiToolGapDetector.BuildRoundLimitContext(budget.Rounds, outcome.ToolExecutions.Select(execution => execution.ToolName)),
                cancellationToken);
    }

    /// <summary>Yeniden kurulan talimat; konuşma notları ilk istekteki gibi eklenir.</summary>
    private string? BuildInstructions(string systemPrompt, List<ChatHistoryItem> history)
        => openAiClientService.BuildOpenAiMessages(
            systemPrompt, history.FindAll(item => item.ItemType == ChatHistoryItemType.ConversationNote), string.Empty).Instructions;

    private static Guid? FindOnlyExtensionId(AiChatToolset toolset) => toolset.OpenExtensions is [var onlyExtension] ? onlyExtension.Info.ExtensionId : null;

    private static void Report(IAiChatRun run, AiModelProgress progress)
    {
        switch (progress)
        {
            case AiModelProgress.Note note:
                run.AddNote(note.Text);
                break;
            case AiModelProgress.WebStarted { IsPage: true } page:
                run.Start(AiChatStepKinds.Page, AiChatStepDescriber.WebPageTitle, page.Text, page.Id);
                break;
            case AiModelProgress.WebStarted search:
                run.Start(AiChatStepKinds.Search, AiChatStepDescriber.WebSearchTitle, search.Text, search.Id);
                break;
            case AiModelProgress.WebFinished finished:
                run.Finish(finished.Id, finished.IsSuccess, AiChatStepDescriber.DescribeWebResult(finished.ResultCount), finished.Text);
                break;
        }
    }
}

/// <summary>Sohbetin modelle konuşma kayıtları (AiMessages).</summary>
internal static class AiChatMessageRecords
{
    internal static CreateAiMessageRequest Create(
        Guid conversationId,
        string role,
        string? messageText = null,
        string? toolName = null,
        string? toolArgs = null,
        Guid? messageId = null,
        string? responseId = null,
        AiChatUsageTotals? usage = null)
        => new(
            MessageId: messageId,
            AssistantId: null,
            ConversationId: conversationId,
            Role: role,
            MessageText: messageText,
            ToolName: toolName,
            ToolArgs: toolArgs,
            ResponseId: responseId,
            InputTokens: usage?.InputTokens,
            OutputTokens: usage?.OutputTokens,
            TotalTokens: usage?.TotalTokens,
            CostUsd: usage?.CostUsd,
            Source: role);
}
