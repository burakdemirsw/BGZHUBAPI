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
using IAiCreditService = global::Application.Services.IAiCreditService;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <param name="Run">Adımların yazıldığı ve durdurma isteğinin geldiği kayıt.</param>
/// <param name="OpenExtensions">Soru başlarken açık kaynaklar.</param>
/// <param name="FileContext">Sohbetin dosyaları ve modele verilecek geçmiş.</param>
internal sealed record AiChatAnswerContext(
    AiChatRequest Request,
    IAiChatRun Run,
    AiChatTurnSetup Setup,
    IReadOnlyList<AiChatOpenExtension> OpenExtensions,
    AiChatFileContext FileContext,
    string Question,
    Guid AiProviderId,
    IReadOnlyList<string> ModelCodes,
    AiRequestLogContext LogContext,
    AiChatToolGapScope GapScope);

/// <summary>
/// Model → araç → model döngüsü. Araç çağrısı kalmayınca ya da sorunun sınırlarından biri dolunca (araçlar kapatılarak istenen)
/// cevap alınır. Model gereken veri kaynağını açar, katalogdaki aracı yükler. Talimat ve ilk araç listesi soru boyunca aynı
/// kalır (istemin önbelleği her istekte okunur); açılan kaynak ve yüklenen araç konuşmaya sistem mesajıyla eklenir.
/// </summary>
internal sealed class AiChatAnswerLoop(
    IOpenAiClientService openAiClientService,
    AiChatToolsetBuilder toolsetBuilder,
    AiChatToolExecutor toolExecutor,
    AiChatExtensionLoader extensionLoader,
    AiChatToolGapRecorder gapRecorder,
    IAiCreditService aiCreditService,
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
        var budget = new AiChatQuestionBudget(
            setup.Rules, setup.WebSearch, processingOptions.Value.MaxTokensPerQuestion,
            await aiCreditService.GetSpendableUsdAsync(context.Request.CompanyId, cancellationToken));
        // Önceki soruda kullanılan rapor ve mail araçları devam sorusunda baştan yüklenir
        var loadedSharedTools = AiChatExtensionLoader.GetCalledToolNames(context.FileContext.History)
            .Where(AiChatToolCatalog.DeferredSharedToolNames.Contains)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var toolset = await toolsetBuilder.BuildAsync(setup, context.OpenExtensions, loadedSharedTools, cancellationToken);
        var (instructions, input) = openAiClientService.BuildOpenAiMessages(
            await toolsetBuilder.BuildSystemPromptAsync(setup, toolset, cancellationToken),
            context.FileContext.History, context.Question, context.FileContext.QuestionParts);
        var initialTools = toolset.Definitions;

        var isLast = false;
        while (true)
        {
            var options = budget.ToCallOptions(isLast) with { OnProgress = progress => Report(run, progress), InitialTools = initialTools };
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

            var changes = new AiChatToolsetChanges();
            var isToolLoadingOnly = toolCalls.All(toolCall => AiChatToolCatalog.IsLoadTool(toolCall.Function?.Name)
                || toolset.FindInCatalog(toolCall.Function?.Name) is not null);
            foreach (var toolCall in toolCalls)
            {
                run.Token.ThrowIfCancellationRequested();
                await HandleToolCallAsync(context, toolset, toolCall, changes, input, outcome, budget.HasReadWeb, cancellationToken);
            }

            var step = budget.CompleteRound(outcome.Usage.CostUsd ?? 0, isToolLoadingOnly);
            isLast = step.IsLast;
            await RecordLimitsAsync(context, toolset, budget, outcome, isLast, cancellationToken);

            // Not ayrı mesaj olarak değil son sonucun içinde gider: araç sonuçlarının arasına metin yazılamaz
            if (step.Note is not null)
                input[^1].Output = $"{input[^1].Output}\n\n{step.Note}";

            if (changes.HasAny)
            {
                var next = await toolsetBuilder.BuildAsync(
                    setup, changes.Apply(toolset.OpenExtensions), changes.ApplyShared(toolset.LoadedSharedTools), cancellationToken);
                if (await toolsetBuilder.BuildChangeAsync(setup, toolset, next, changes.Opened, cancellationToken) is { } changeItem)
                    input.Add(changeItem);
                toolset = next;
            }
        }
    }

    private async Task HandleToolCallAsync(
        AiChatAnswerContext context,
        AiChatToolset toolset,
        OpenAiToolCall toolCall,
        AiChatToolsetChanges changes,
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
            execution = await OpenSourceAsync(context, toolset, changes, arguments, note);
        }
        else if (AiChatToolCatalog.IsLoadTool(toolName))
        {
            // Yükleme kullanıcıya adım olarak gösterilmez: yalnız modelin hazırlığıdır
            execution = LoadTools(context.Setup, toolset, changes, arguments);
        }
        else if (toolset.FindInCatalog(toolName) is { } unloaded)
        {
            // Model tanımını görmediği aracı adından çağırdı: argümanlar tahmin olabilir, araç yüklenir ve yeniden çağrılır
            changes.Load(unloaded);
            execution = AiChatToolCatalog.BuildCalledBeforeLoad(unloaded.Name);
        }
        else if (toolName is not null
            && !toolset.OfferedTools.ContainsKey(toolName)
            && await extensionLoader.FindClosedOwnerAsync(
                context.Setup.CompanyId, context.Setup.UsableExtensions, changes.Apply(toolset.OpenExtensions), toolName, run.Token) is { } closedOwner)
        {
            // Önceki sorulardan bildiği aracı kaynağı açmadan çağırdı: "araç yok" demesin, kaynak açılır ve araç yeniden çağrılır.
            // Adımın notu araç içindir, açılış adımına yazılmaz.
            var opened = await OpenExtensionAsync(context, toolset, changes, closedOwner, note: null, [toolName]);
            execution = opened.Success ? AiChatDataSourceTool.BuildOpenedForTool(toolName, closedOwner) : opened;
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
                    new AiChatToolCallContext(
                        request, toolset, context.Question, [.. context.FileContext.Files, .. outcome.PreparedFiles], outcome, run.AddNote),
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

    /// <summary>Modelin istediği kaynağı açar; araçları sıradaki istekte sunulur. Açık kaynak için yüklenmemiş araçlarını listeler.</summary>
    private async Task<NebimToolExecutionResponse> OpenSourceAsync(
        AiChatAnswerContext context, AiChatToolset toolset, AiChatToolsetChanges changes, string? arguments, string? note)
    {
        var setup = context.Setup;
        var extension = AiChatDataSourceTool.Find(setup.UsableExtensions, AiChatDataSourceTool.ReadSource(arguments));
        if (extension is null)
            return AiChatDataSourceTool.BuildFailure(
                $"Bu kodda bağlı kaynak yok. Kaynaklar: {string.Join(", ", setup.UsableExtensions.Select(usable => usable.Code))}");

        return await OpenExtensionAsync(context, toolset, changes, extension, note, []);
    }

    /// <param name="toolNamesToLoad">Çok araçlı kaynakta önceki sorunun araçlarına ek olarak yüklenecekler.</param>
    private async Task<NebimToolExecutionResponse> OpenExtensionAsync(
        AiChatAnswerContext context,
        AiChatToolset toolset,
        AiChatToolsetChanges changes,
        AiChatExtensionInfo extension,
        string? note,
        IReadOnlyList<string> toolNamesToLoad)
    {
        var (setup, run) = (context.Setup, context.Run);
        var openExtensions = changes.Apply(toolset.OpenExtensions);
        if (openExtensions.Find(open => open.Info.ExtensionId == extension.ExtensionId) is { } alreadyOpen)
            return AiChatDataSourceTool.BuildOpened(alreadyOpen, toolsetBuilder.GetCatalog(setup, alreadyOpen));
        if (openExtensions.Count >= AiChatDataSourceTool.MaxOpenSources)
            return AiChatDataSourceTool.BuildFailure($"Bir soruda en çok {AiChatDataSourceTool.MaxOpenSources} kaynak açılır; açık kaynaklarla devam et.");

        var info = AiChatStepDescriber.DescribeOpening(extension);
        var stepId = run.Start(info.Kind, info.Title, note ?? info.FallbackDetail);
        var (opened, error) = await LoadSourceAsync(
            setup, extension, [.. AiChatExtensionLoader.GetCalledToolNames(context.FileContext.History), .. toolNamesToLoad], run.Token);
        run.Finish(stepId, opened is not null, opened is null ? "Açılamadı" : null, opened is null ? null : AiChatStepDescriber.SourceOpenedDetail);
        if (opened is null)
            return AiChatDataSourceTool.BuildFailure(error ?? "Kaynak şu an açılamadı.");

        changes.Opened.Add(opened);
        return AiChatDataSourceTool.BuildOpened(opened, toolsetBuilder.GetCatalog(setup, opened));
    }

    /// <summary>Katalogdaki araçları yükler: açık kaynakların ve sohbetin (rapor, mail) tanımı verilmemiş araçları.</summary>
    private NebimToolExecutionResponse LoadTools(AiChatTurnSetup setup, AiChatToolset toolset, AiChatToolsetChanges changes, string? arguments)
    {
        // Bu turda açılan kaynağın araçları henüz katalogda değildir
        var catalog = toolset.Catalog.Concat(changes.Opened.SelectMany(opened => toolsetBuilder.GetCatalog(setup, opened))).ToList();
        var (loaded, alreadyLoaded, unknown) = (new List<string>(), new List<string>(), new List<string>());
        foreach (var name in AiChatToolCatalog.ReadToolNames(arguments))
        {
            if (toolset.OfferedTools.ContainsKey(name))
            {
                alreadyLoaded.Add(name);
            }
            else if (catalog.Find(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } entry)
            {
                changes.Load(entry);
                loaded.Add(entry.Name);
            }
            else
            {
                unknown.Add(name);
            }
        }
        return AiChatToolCatalog.BuildLoaded(loaded, alreadyLoaded, unknown);
    }

    private async Task<AiChatExtensionLoadResult> LoadSourceAsync(
        AiChatTurnSetup setup, AiChatExtensionInfo extension, IReadOnlyList<string> toolNamesToLoad, CancellationToken cancellationToken)
    {
        try
        {
            return await extensionLoader.LoadAsync(setup.CompanyId, extension, setup.IsReadOnly, toolNamesToLoad, cancellationToken);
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

/// <summary>Bir araç turunda açılan kaynaklar ve yüklenmesi istenen araçlar; tur bitince araç seti bunlarla yeniden kurulur.</summary>
internal sealed class AiChatToolsetChanges
{
    private readonly Dictionary<Guid, HashSet<string>> _sourceTools = [];
    private readonly HashSet<string> _sharedTools = new(StringComparer.OrdinalIgnoreCase);

    public List<AiChatOpenExtension> Opened { get; } = [];

    public bool HasAny => Opened.Count > 0 || _sourceTools.Count > 0 || _sharedTools.Count > 0;

    public void Load(AiChatCatalogEntry entry)
    {
        if (entry.ExtensionId is not { } extensionId)
        {
            _sharedTools.Add(entry.Name);
            return;
        }

        if (!_sourceTools.TryGetValue(extensionId, out var names))
            _sourceTools[extensionId] = names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        names.Add(entry.Name);
    }

    /// <summary>Açık kaynaklar, bu turda açılanlar sona eklenmiş ve istenen araçları yüklenmiş hâlde.</summary>
    public List<AiChatOpenExtension> Apply(IReadOnlyList<AiChatOpenExtension> openExtensions)
        => openExtensions
            .Concat(Opened)
            .Select(extension => _sourceTools.TryGetValue(extension.Info.ExtensionId, out var names) ? extension.WithLoaded(names) : extension)
            .ToList();

    public IReadOnlySet<string> ApplyShared(IReadOnlySet<string> loadedSharedTools)
        => _sharedTools.Count == 0 ? loadedSharedTools : new HashSet<string>(loadedSharedTools.Concat(_sharedTools), StringComparer.OrdinalIgnoreCase);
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
