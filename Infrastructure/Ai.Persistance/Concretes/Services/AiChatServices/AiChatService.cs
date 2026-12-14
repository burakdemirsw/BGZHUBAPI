using Application.DTOs.Billing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.AiToolGap;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.DTOs.Message;
using Extension.Application;
using Extension.Application.DTOs.Company;
using Extension.Application.DTOs.Nebim;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.Reports;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using IAiCreditService = global::Application.Services.IAiCreditService;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// AI Chat orkestratörü: extension / model çözümleme → geçmiş → LLM → tool döngüsü → kalıcılaştırma.
/// Yardımcı sınıflar (resolver/builder) saf fonksiyondur; bu sınıf yalnızca akışı ve veri erişimini yönetir.
/// Yük altında: global sohbet slotu + konuşma kilidi alınır, konfigürasyon önbellekten okunur,
/// AiMessage kayıtları tek SaveChanges ile yazılır.
/// </summary>
public class AiChatService : IAiChatService
{
    private const int MaxHistoryQuestions = 10;
    // AI özel sorgu yazarken tabloyu inceler, sorguyu kaydeder, hatayı düzeltir ve çalıştırır; bir soru birkaç araç turu sürebilir.
    private const int MaxToolExecutionRounds = 20;
    internal const string NebimExtensionCode = "nebim";
    private const string ClosedCustomQueryMessage = "Bu sorgu Özel Sorgular ekranından kapatılmış, kullanma. Soruyu " + NebimCustomQueryTools.RunOnce + " ile yeni sorgu yazarak cevapla.";

    private const string TokenLimitMessage =
        "Bu soru için araç kullanımı sınırına ulaşıldı. Yeni araç çağırma; şu ana kadarki sonuçlarla cevap ver. Sonuçlar soruyu tam cevaplamıyorsa neyin eksik kaldığını açıkça söyle.";

    private static readonly NebimToolSelectionResponse EmptyToolSelection = new([], [], [], false, false);

    private readonly IChatHistoryService _chatHistoryService;
    private readonly IMessageService _messageService;
    private readonly IAiMessageService _aiMessageService;
    private readonly IOpenAiClientService _openAiClientService;
    private readonly IConversationRepository _conversationRepository;
    private readonly IAiChatSourceService _sourceService;
    private readonly INebimToolRouter _nebimToolRouter;
    private readonly INebimCustomQueryService _nebimCustomQueryService;
    private readonly IMarketplaceToolRouter _marketplaceToolRouter;
    private readonly IMarketplaceListReader _marketplaceListReader;
    private readonly IExtensionToolPermissionService _toolPermissionService;
    private readonly IAiReportChatTool _reportChatTool;
    private readonly IAiSavedReportChatTool _savedReportChatTool;
    private readonly IAiReportMailChatTool _reportMailChatTool;
    private readonly IKnowledgeBaseChatTool _knowledgeBaseChatTool;
    private readonly INebimCustomQueryChatTool _customQueryChatTool;
    private readonly IMarketplaceChangeChatTool _marketplaceChangeChatTool;
    private readonly IAiToolGapService _aiToolGapService;
    private readonly IAiChatContextService _contextService;
    private readonly IAiAppModelService _appModelService;
    private readonly IAiCreditService _aiCreditService;
    private readonly IAiChatConcurrencyLimiter _concurrencyLimiter;
    private readonly IAiChatQueueService _queueService;
    private readonly IAiChatAnswerPushQueue _answerPushQueue;
    private readonly IExtensionRequestLogContextAccessor _extensionRequestLogContextAccessor;
    private readonly AiChatProcessingOptions _processingOptions;
    private readonly ILogger<AiChatService> _logger;

    public AiChatService(
        IChatHistoryService chatHistoryService,
        IMessageService messageService,
        IAiMessageService aiMessageService,
        IOpenAiClientService openAiClientService,
        IConversationRepository conversationRepository,
        IAiChatSourceService sourceService,
        INebimToolRouter nebimToolRouter,
        INebimCustomQueryService nebimCustomQueryService,
        IMarketplaceToolRouter marketplaceToolRouter,
        IMarketplaceListReader marketplaceListReader,
        IExtensionToolPermissionService toolPermissionService,
        IAiReportChatTool reportChatTool,
        IAiSavedReportChatTool savedReportChatTool,
        IAiReportMailChatTool reportMailChatTool,
        IKnowledgeBaseChatTool knowledgeBaseChatTool,
        INebimCustomQueryChatTool customQueryChatTool,
        IMarketplaceChangeChatTool marketplaceChangeChatTool,
        IAiToolGapService aiToolGapService,
        IAiChatContextService contextService,
        IAiAppModelService appModelService,
        IAiCreditService aiCreditService,
        IAiChatConcurrencyLimiter concurrencyLimiter,
        IAiChatQueueService queueService,
        IAiChatAnswerPushQueue answerPushQueue,
        IExtensionRequestLogContextAccessor extensionRequestLogContextAccessor,
        IOptions<AiChatProcessingOptions> processingOptions,
        ILogger<AiChatService> logger)
    {
        _chatHistoryService = chatHistoryService;
        _messageService = messageService;
        _aiMessageService = aiMessageService;
        _openAiClientService = openAiClientService;
        _conversationRepository = conversationRepository;
        _sourceService = sourceService;
        _nebimToolRouter = nebimToolRouter;
        _nebimCustomQueryService = nebimCustomQueryService;
        _marketplaceToolRouter = marketplaceToolRouter;
        _marketplaceListReader = marketplaceListReader;
        _toolPermissionService = toolPermissionService;
        _reportChatTool = reportChatTool;
        _savedReportChatTool = savedReportChatTool;
        _reportMailChatTool = reportMailChatTool;
        _knowledgeBaseChatTool = knowledgeBaseChatTool;
        _customQueryChatTool = customQueryChatTool;
        _marketplaceChangeChatTool = marketplaceChangeChatTool;
        _aiToolGapService = aiToolGapService;
        _contextService = contextService;
        _appModelService = appModelService;
        _aiCreditService = aiCreditService;
        _concurrencyLimiter = concurrencyLimiter;
        _queueService = queueService;
        _answerPushQueue = answerPushQueue;
        _extensionRequestLogContextAccessor = extensionRequestLogContextAccessor;
        _processingOptions = processingOptions.Value;
        _logger = logger;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // PUBLIC API
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<AiChatResponse> SendMessageAsync(AiChatRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            using var chatSlot = await _concurrencyLimiter.AcquireChatSlotAsync(cancellationToken);
            using var conversationLock = await _concurrencyLimiter.AcquireConversationLockAsync(request.ConversationId, cancellationToken);

            return await ProcessTurnAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI chat failed for conversation {ConversationId}", request.ConversationId);
            return AiChatResponse.Failure(BuildInfrastructureErrorMessage(ex));
        }
    }

    /// <inheritdoc />
    public async Task<AiChatEnqueueResponse> EnqueueMessageAsync(AiChatRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Konuşma isteğin şirketine ait değilse yok sayılır: AI başka şirketin verisiyle çalışmaz, log / kota karışmaz
        var conversationExists = await _conversationRepository
            .GetWhere(c => c.Id == request.ConversationId && c.CompanyId == request.CompanyId, tracking: false)
            .AnyAsync(cancellationToken);

        if (!conversationExists)
            throw AppErrors.ConversationNotFound;

        await _aiCreditService.EnsureCreditAsync(request.CompanyId, AppCodes.AiChat, cancellationToken);

        // Extension komutu/mention'ı burada doğrulanır ki hatalı istek kuyruğa girmeden 400 alsın.
        var extensions = await _contextService.GetActiveExtensionsAsync(request.CompanyId, cancellationToken);
        var resolution = AiChatExtensionResolver.Resolve(request.Message, extensions);
        if (!resolution.IsSuccess)
            throw new InvalidOperationException(resolution.Error);

        var userMessage = await CreateUserMessageAsync(request with { Message = resolution.EffectiveMessage });

        await _queueService.EnqueueAsync(
            new AiChatJob(request.ConversationId, request.CompanyId, request.UserId, userMessage.Id, DateTime.Now),
            cancellationToken);

        return new AiChatEnqueueResponse(request.ConversationId, userMessage.Id, DateTime.Now);
    }

    /// <inheritdoc />
    public Task<ProductSearchResult> SearchProductsAsync(ProductSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.FromResult(new ProductSearchResult(false, "Only get_nebim_order tool is enabled for now.", null));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // TURN PIPELINE
    // ══════════════════════════════════════════════════════════════════════════════

    private async Task<AiChatResponse> ProcessTurnAsync(AiChatRequest request, CancellationToken cancellationToken)
    {
        // Tur içindeki tüm extension HTTP çağrıları (marketplace, kargo, Nebim Integrator) ExtensionRequestLogs'a bu konuşmayla yazılır.
        using var extensionLogScope = _extensionRequestLogContextAccessor.BeginConversationScope(request.ConversationId);

        var conversation = await _conversationRepository
            .GetWhere(c => c.Id == request.ConversationId && c.CompanyId == request.CompanyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

        if (conversation is null)
            return AiChatResponse.Failure("Conversation not found.");

        // Müşteri kaydına bağlı sohbet (ör. Sohbetler ekranındaki panel) yalnız okur, AI Sohbet'te açılsa da: müşterinin mesajı
        // soruya aktarılabildiği için içindeki bir talimat stok, fiyat ya da siparişi değiştirememeli.
        var source = conversation is { SourceAppCode: { } sourceAppCode, SourceRecordId: { } sourceRecordId }
            ? new AiChatSourceRequest(sourceAppCode, sourceRecordId)
            : null;

        // Geçmiş, bu turun kullanıcı mesajı(ları) hariç tutularak modele verilir; mesaj ayrıca eklenir.
        var history = await _chatHistoryService.GetChatHistoryAsync(request.ConversationId, MaxHistoryQuestions);
        var turn = ResolveUserTurn(request, history);

        var extensions = await _contextService.GetActiveExtensionsAsync(request.CompanyId, cancellationToken);
        var extensionResolution = AiChatExtensionResolver.Resolve(turn.Message, extensions);
        if (!extensionResolution.IsSuccess)
            return AiChatResponse.Failure(extensionResolution.Error);

        var extension = extensionResolution.Extension!;
        var effectiveMessage = extensionResolution.EffectiveMessage;
        var isNebim = string.Equals(extension.Code, NebimExtensionCode, StringComparison.OrdinalIgnoreCase);

        if (isNebim && !await _contextService.CanAccessNebimAsync(request.CompanyId, cancellationToken))
        {
            _logger.LogWarning("Nebim extension için erişim kontrolü başarısız oldu. ConversationId={ConversationId}", request.ConversationId);
            return AiChatResponse.Failure("Nebim Integrator'a bağlanılamıyor. Lütfen Nebim entegrasyon ayarlarını kontrol edin.");
        }

        // Kuyrukta beklerken kredi bitmiş olabilir
        if (!await _aiCreditService.HasCreditAsync(request.CompanyId, AppCodes.AiChat, cancellationToken))
            return AiChatResponse.Failure(AppErrors.AiCreditExhausted.Message);

        // Model AI Sohbet'in AI Ayarları'ndan (şirketin seçimi → genel varsayılan → ilk aktif sağlayıcı); talimat ve
        // bilgiler Bilgi Bankası'ndan gelir.
        var model = await _appModelService.ResolveAsync(KnowledgeBaseApps.AiChat, request.CompanyId, cancellationToken)
            ?? throw AppErrors.AiAppModelNotFound;

        var userMessageId = request.UserMessageId
            ?? (await CreateUserMessageAsync(request with { Message = effectiveMessage })).Id;

        var knowledge = await _contextService.GetKnowledgeAsync(request.CompanyId, extension.ExtensionId, cancellationToken);

        var toolSelection = isNebim
            ? await _nebimToolRouter.SelectToolsAsync(request.CompanyId, cancellationToken)
            : EmptyToolSelection;

        // Koddaki araçlardan yalnız genel olarak açık ve şirketin izin verdiği araçlar modele sunulur (Araç İzinleri);
        // sunulmayan araç HandleToolCallAsync'te çalıştırılmaz.
        var codeTools = isNebim ? [] : ResolveMarketplaceTools(extension);
        if (source is not null)
        {
            toolSelection = AiChatReadOnlyTools.Filter(toolSelection);
            codeTools = AiChatReadOnlyTools.Filter(codeTools);
        }

        var toolAccess = isNebim || codeTools.Count == 0
            ? null
            : await _toolPermissionService.GetToolAccessAsync(request.CompanyId, extension.ExtensionId, cancellationToken);
        var marketplaceTools = FilterAllowedTools(codeTools, toolAccess);

        var gapScope = new ToolGapScope(request.CompanyId, extension.ExtensionId, request.ConversationId, userMessageId, request.UserId, effectiveMessage);
        if (AiToolGapDetector.DetectSelectionGap(effectiveMessage, isNebim, toolSelection, codeTools.Count) is { } selectionGap)
            await RecordToolGapAsync(gapScope, selectionGap.Reason, cancellationToken, contextJson: selectionGap.ContextJson);

        // Koşullu talimatlar (ör. uygun araç yoksa) araç seçimine göre eklendiği için talimat araç seçiminden sonra kurulur.
        var systemPrompt = AiChatInstructionBuilder.BuildSystemPrompt(
            knowledge,
            toolSelection.HasToolMatch,
            AiChatInstructionBuilder.BuildClosedToolsInstruction(codeTools, toolAccess),
            // Müşteri sohbetinin paneli dardır ve cevap çoğunlukla müşteriye yazılacak metindir
            source is null ? AiChatFollowUps.Instruction : null,
            AiChatChartBuilder.Instruction,
            AiChatInstructionBuilder.ExcelInstruction,
            await BuildSavedQueriesInstructionAsync(request.CompanyId, toolSelection, canSave: source is null, cancellationToken),
            source is null ? null : AiChatInstructionBuilder.BuildSourceInstruction(await _sourceService.FindCustomerAsync(request.CompanyId, source, cancellationToken)));
        var (instructions, input) = _openAiClientService.BuildOpenAiMessages(systemPrompt, turn.History, effectiveMessage, turn.File, turn.FileType);
        var toolDefinitions = BuildToolDefinitions(toolSelection, marketplaceTools);
        if (await _reportChatTool.GetToolAsync(request.CompanyId, toolDefinitions, isNebim, cancellationToken) is { } reportTool)
            toolDefinitions.Add(reportTool);
        if (await _savedReportChatTool.GetToolAsync(request.CompanyId, request.UserId, cancellationToken) is { } savedReportTool)
            toolDefinitions.Add(savedReportTool);
        // Mail gönderen, Bilgi Bankası'na yazan ve sorgu kaydeden araçlar
        if (source is null)
        {
            if (_reportMailChatTool.GetTool(request.UserId) is { } reportMailTool)
                toolDefinitions.Add(reportMailTool);
            toolDefinitions.Add(_knowledgeBaseChatTool.GetTool());
            toolDefinitions.AddRange(_customQueryChatTool.GetTools(toolSelection));
        }

        var logContext = new AiRequestLogContext(request.CompanyId, request.UserId, request.ConversationId, Source: AiRequestSources.AiChat);

        var outcome = await RunToolLoopAsync(
            request, model.AiProviderId, extension.Code, gapScope, instructions ?? string.Empty, input, toolDefinitions, logContext, model.ModelCodes, cancellationToken);

        if (outcome.Failure is not null)
        {
            // Ara adımlar (function_call kayıtları) hata durumunda da denetim izi için saklanır.
            await FlushAiMessagesAsync(outcome.PendingAiMessages);
            return outcome.Failure with { UserMessageId = userMessageId };
        }

        var answer = AiChatFollowUps.Split(outcome.FinalResponse);
        var render = AiChatRenderPayloadBuilder.Build(
            answer.Text, outcome.ToolExecutions, answer.FollowUpQuestions, AiChatChartBuilder.IsRequested(effectiveMessage));

        var assistantMessage = await _messageService.CreateAsync(new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: answer.Text,
            File: null,
            FileType: null,
            Source: nameof(AiMessageSource.assistant),
            CreatedUserId: request.UserId,
            RenderPayloadJson: render.Json));

        // Yalnız bu iki alan yazılır: kayıt sorudan önce okundu, cevap yazılırken arşivlenen sohbet arşivden çıkmamalı
        await _conversationRepository
            .GetWhere(c => c.Id == request.ConversationId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(c => c.LastMessageId, assistantMessage.Id)
                .SetProperty(c => c.LastMessageDate, assistantMessage.CreatedDate));

        if (request.UserId is { } askedByUserId)
            _answerPushQueue.Enqueue(new AiChatAnswerPush(request.CompanyId, askedByUserId, request.ConversationId, assistantMessage.Id, effectiveMessage));

        outcome.PendingAiMessages.Add(BuildAiMessageRequest(
            request.ConversationId,
            nameof(AiMessageSource.assistant),
            messageText: answer.Text,
            messageId: assistantMessage.Id,
            responseId: outcome.ResponseId,
            usage: outcome.Usage));

        var savedAiMessages = await FlushAiMessagesAsync(outcome.PendingAiMessages);
        var aiMessageId = savedAiMessages.Count > 0 ? savedAiMessages[^1].Id : (Guid?)null;

        return new AiChatResponse(
            true,
            answer.Text,
            null,
            outcome.FirstModel,
            outcome.Usage.InputTokens,
            outcome.Usage.OutputTokens,
            outcome.Usage.TotalTokens,
            outcome.Usage.CostUsd,
            userMessageId,
            assistantMessage.Id,
            aiMessageId,
            render.ResponseType,
            render.Blocks,
            render.ToolPayloads,
            render.HasImage,
            render.ImageUrl,
            render.HasExcel,
            render.ExcelUrl,
            render.Payload.FollowUpQuestions);
    }

    /// <summary>
    /// Model → tool → model döngüsünü çalıştırır. Tool çağrısı kalmayınca ya da sorunun token sınırı dolunca (tool
    /// sunulmadan istenen) son yanıtı döner.
    /// </summary>
    private async Task<ToolLoopOutcome> RunToolLoopAsync(
        AiChatRequest request,
        Guid aiProviderId,
        string extensionCode,
        ToolGapScope gapScope,
        string instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? toolDefinitions,
        AiRequestLogContext logContext,
        IReadOnlyList<string> orderedModelCodes,
        CancellationToken cancellationToken)
    {
        var outcome = new ToolLoopOutcome();
        var offeredTools = (toolDefinitions ?? [])
            .DistinctBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(tool => tool.Name, StringComparer.OrdinalIgnoreCase);
        var currentResult = await _openAiClientService.SendChatCompletionAsync(instructions, input, toolDefinitions, logContext, orderedModelCodes, aiProviderId, cancellationToken);
        outcome.FirstModel = currentResult.Model;

        if (!currentResult.Success)
            return outcome.Fail(currentResult);

        outcome.Accept(currentResult);
        var executionRound = 0;

        while (currentResult.ToolCalls is { Count: > 0 })
        {
            if (++executionRound > MaxToolExecutionRounds)
            {
                _logger.LogWarning("AI tool execution round limit reached for conversation {ConversationId}", request.ConversationId);
                await RecordToolGapAsync(gapScope, AiToolGapReasonCode.ToolRoundLimitReached, cancellationToken,
                    contextJson: AiToolGapDetector.BuildRoundLimitContext(MaxToolExecutionRounds, outcome.ToolExecutions.Select(e => e.ToolName)));
                return outcome.Fail("AI tool execution round limit reached.", currentResult.Model);
            }

            foreach (var toolCall in currentResult.ToolCalls)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var toolName = toolCall.Function?.Name;
                var toolArguments = toolCall.Function?.Arguments;

                outcome.PendingAiMessages.Add(BuildAiMessageRequest(
                    request.ConversationId, nameof(AiMessageSource.function_call),
                    toolName: toolName, toolArgs: toolArguments, responseId: outcome.ResponseId));

                // Düşünme kaydı geri verilmezse model her turda soruyu baştan çözmeye çalışır.
                if (toolCall.Reasoning is { Count: > 0 } reasoning)
                    input.AddRange(reasoning);

                input.Add(new OpenAiInputItem
                {
                    Id = toolCall.ItemId,
                    Type = nameof(AiMessageSource.function_call),
                    CallId = toolCall.Id,
                    Name = toolName,
                    Arguments = toolArguments
                });

                var toolExecution = await HandleToolCallAsync(toolCall, request, outcome.ToolExecutions, gapScope.ExtensionId, extensionCode, offeredTools, cancellationToken);
                outcome.ToolExecutions.Add(toolExecution);

                if (AiToolGapDetector.DetectExecutionGap(toolExecution) is { } executionGap)
                    await RecordToolGapAsync(gapScope, executionGap, cancellationToken, toolName, toolArguments, toolExecution.Error);
                var toolResult = AiToolResultPreviewBuilder.Build(toolExecution);

                outcome.PendingAiMessages.Add(BuildAiMessageRequest(
                    request.ConversationId, nameof(AiMessageSource.function_call_output),
                    messageText: toolResult, toolName: toolName));

                input.Add(new OpenAiInputItem
                {
                    Type = nameof(AiMessageSource.function_call_output),
                    CallId = toolCall.Id,
                    Output = toolResult
                });
            }

            var isTokenLimitReached = IsTokenLimitReached(outcome.Usage);
            if (isTokenLimitReached)
            {
                _logger.LogWarning("AI token limit per question reached. ConversationId={ConversationId}, UsedTokens={UsedTokens}, Rounds={Rounds}",
                    request.ConversationId, outcome.Usage.TotalTokens, executionRound);
                input.Add(new OpenAiInputItem { Role = "system", Content = TokenLimitMessage });
            }

            currentResult = await _openAiClientService.SendChatCompletionAsync(
                instructions, input, isTokenLimitReached ? null : toolDefinitions, logContext, orderedModelCodes, aiProviderId, cancellationToken);
            if (!currentResult.Success)
                return outcome.Fail(currentResult);

            outcome.Accept(currentResult);
            if (isTokenLimitReached)
                return outcome;
        }

        return outcome;
    }

    private bool IsTokenLimitReached(UsageTotals usage)
        => _processingOptions.MaxTokensPerQuestion > 0 && usage.TotalTokens >= _processingOptions.MaxTokensPerQuestion;

    private async Task<NebimToolExecutionResponse> HandleToolCallAsync(
        OpenAiToolCall toolCall,
        AiChatRequest request,
        IReadOnlyList<NebimToolExecutionResponse> previousExecutions,
        Guid activeExtensionId,
        string activeExtensionCode,
        IReadOnlyDictionary<string, OpenAiTool> offeredTools,
        CancellationToken cancellationToken)
    {
        var functionName = toolCall.Function?.Name;
        if (string.IsNullOrWhiteSpace(functionName))
            return new NebimToolExecutionResponse(false, string.Empty, string.Empty, string.Empty, "{}", null, null, "Tool name is required.");

        // Yalnızca bu turda modele sunulan tool'lar çalıştırılır. Eski prompt'lardan kalma ya da uydurulmuş bir ad
        // turu düşürmez; modele hata olarak döner, model kullanıcıya düzgün yanıt verir ve durum AiToolGaps'e kaydedilir.
        if (!offeredTools.TryGetValue(functionName, out var offeredTool))
        {
            _logger.LogWarning("Model bu turda sunulmayan bir tool çağırdı. Tool={ToolName}, ConversationId={ConversationId}", functionName, request.ConversationId);
            return new NebimToolExecutionResponse(false, functionName, functionName, string.Empty, "{}", null, null,
                $"Tool '{functionName}' is not available. Use only the provided tools; if none fits, tell the user this request is not supported yet.");
        }

        var resolvedArguments = AiToolArgumentResolver.Resolve(toolCall.Function!.Arguments, previousExecutions, _logger);

        if (_reportChatTool.IsReportTool(functionName))
            return await _reportChatTool.ExecuteAsync(request.CompanyId, resolvedArguments, cancellationToken);

        if (_savedReportChatTool.IsSavedReportTool(functionName))
            return await _savedReportChatTool.ExecuteAsync(request.CompanyId, request.UserId, resolvedArguments, cancellationToken);

        if (_reportMailChatTool.IsReportMailTool(functionName))
            return await _reportMailChatTool.ExecuteAsync(
                new AiReportMailChatContext(request.CompanyId, request.UserId, request.ConversationId, previousExecutions), resolvedArguments, cancellationToken);

        if (_knowledgeBaseChatTool.IsRememberTool(functionName))
            return await _knowledgeBaseChatTool.ExecuteAsync(request.UserId, activeExtensionId, resolvedArguments, cancellationToken);

        if (_customQueryChatTool.IsCustomQueryChatTool(functionName))
            return await _customQueryChatTool.ExecuteAsync(
                new NebimCustomQueryChatContext(request.CompanyId, request.UserId, request.ConversationId, previousExecutions), functionName, resolvedArguments, cancellationToken);

        var isNebim = string.Equals(activeExtensionCode, NebimExtensionCode, StringComparison.OrdinalIgnoreCase);
        if (!isNebim && _marketplaceChangeChatTool.RequiresApproval(functionName))
            return await _marketplaceChangeChatTool.ExecuteAsync(
                new MarketplaceChangeChatContext(request.CompanyId, request.ConversationId, previousExecutions), functionName, resolvedArguments, cancellationToken);

        if (!isNebim && _marketplaceToolRouter.CanHandle(functionName))
        {
            var marketplaceResult = await _marketplaceToolRouter.ExecuteToolAsync(request.CompanyId, functionName, resolvedArguments, cancellationToken);

            return new NebimToolExecutionResponse(
                marketplaceResult.Success,
                marketplaceResult.ToolName,
                marketplaceResult.ToolName,
                AiChatRenderPayloadBuilder.MarketplaceSelectRouteType,
                marketplaceResult.DataJson ?? "{}",
                marketplaceResult.RowCount,
                null,
                marketplaceResult.ErrorMessage)
            {
                TotalCount = marketplaceResult.TotalCount,
                IsShownOnScreen = marketplaceResult.IsShownOnScreen,
                ModelResultJson = marketplaceResult.ModelResultJson,
                ArgumentsJson = resolvedArguments,
                IsExportable = _marketplaceListReader.CanRead(functionName)
            };
        }

        // Kapatılan sorgunun kaydı durur; modelin onu eski bir sohbetten hatırlayıp çalıştırması burada engellenir.
        if (NebimCustomQueryTools.IsRun(functionName)
            && await _nebimCustomQueryService.IsClosedAsync(request.CompanyId, resolvedArguments, cancellationToken))
            return new NebimToolExecutionResponse(false, functionName, functionName, string.Empty, "{}", null, null, ClosedCustomQueryMessage);

        var erpResult = await _nebimToolRouter.ExecuteToolAsync(request.CompanyId, functionName, resolvedArguments, cancellationToken);
        var isPreparation = NebimCustomQueryTools.IsPreparation(functionName);
        var execution = erpResult with
        {
            ArgumentsJson = resolvedArguments,
            IsShownOnScreen = !isPreparation,
            IsExportable = !isPreparation && ExtensionToolTypes.FromDescription(offeredTool.Description) == ExtensionToolTypes.Read
        };

        await _nebimCustomQueryService.RecordRunAsync(request.CompanyId, execution, cancellationToken);
        return execution with { DisplayName = await _nebimCustomQueryService.GetDisplayNameAsync(request.CompanyId, execution, cancellationToken) };
    }

    /// <summary>
    /// Kullanıcıların kaydettirdiği özel sorgular: model aynı tür soruda tablo inceleyip sorguyu baştan yazmasın.
    /// Özel sorgu çalıştırılamıyorsa (Nebim değil, araç kapalı) <c>null</c>.
    /// </summary>
    /// <param name="canSave">Bu sohbette sorgu kaydedilebilir mi; edilemiyorsa kayıtlı sorgunun güncellenmesi de önerilmez.</param>
    private async Task<string?> BuildSavedQueriesInstructionAsync(
        Guid companyId, NebimToolSelectionResponse toolSelection, bool canSave, CancellationToken cancellationToken)
    {
        if (!toolSelection.CandidateToolNames.Exists(NebimCustomQueryTools.IsRun))
            return null;

        return AiChatInstructionBuilder.BuildSavedQueriesInstruction(
            await _nebimCustomQueryService.GetCatalogAsync(companyId, cancellationToken),
            canSave && toolSelection.CandidateToolNames.Exists(NebimCustomQueryTools.IsRunOnce));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // HELPERS
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Bu turda modele verilecek kullanıcı mesajını ve geçmişi belirler.
    /// Kuyruk akışında (mesaj zaten kayıtlı) son asistan yanıtından sonraki tüm kullanıcı
    /// mesajları tek tura birleştirilir; böylece debounce ile toplanan mesajlar bir kez yanıtlanır.
    /// </summary>
    private static UserTurn ResolveUserTurn(AiChatRequest request, List<ChatHistoryItem> history)
    {
        if (!request.IsMessagePersisted)
            return new UserTurn(request.Message, request.File, request.FileType, history);

        var lastAssistantIndex = history.FindLastIndex(item => item.ItemType == ChatHistoryItemType.Message && IsAssistantSource(item.Source));
        var pendingUserMessages = history
            .Skip(lastAssistantIndex + 1)
            .Where(item => item.ItemType == ChatHistoryItemType.Message && !IsAssistantSource(item.Source))
            .ToList();

        if (pendingUserMessages.Count == 0)
        {
            var persisted = history.FirstOrDefault(item => item.Id == request.UserMessageId);
            pendingUserMessages = persisted is null ? [] : [persisted];
        }

        if (pendingUserMessages.Count == 0)
            return new UserTurn(request.Message, request.File, request.FileType, history);

        var mergedText = string.Join("\n", pendingUserMessages
            .Select(item => item.MessageText)
            .Where(text => !string.IsNullOrWhiteSpace(text)));

        var lastWithFile = pendingUserMessages.LastOrDefault(item => !string.IsNullOrEmpty(item.File));
        var pendingSet = new HashSet<ChatHistoryItem>(pendingUserMessages);
        var historyForModel = history.Where(item => !pendingSet.Contains(item)).ToList();

        return new UserTurn(mergedText, lastWithFile?.File, lastWithFile?.FileType, historyForModel);
    }

    private static bool IsAssistantSource(string? source)
        => string.Equals(source, nameof(AiMessageSource.assistant), StringComparison.OrdinalIgnoreCase);

    /// <summary>Soruyu kaydeder; sohbet arşivdeyse listeye döner.</summary>
    private async Task<Ai.Application.DTOs.Message.MessageResponse> CreateUserMessageAsync(AiChatRequest request)
    {
        var message = await _messageService.CreateAsync(new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: request.Message,
            File: request.File,
            FileType: request.FileType,
            Source: nameof(AiMessageSource.user),
            CreatedUserId: request.UserId));

        await _conversationRepository
            .GetWhere(c => c.Id == request.ConversationId && c.IsArchived)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.IsArchived, false));

        return message;
    }

    private async Task<List<AiMessageResponse>> FlushAiMessagesAsync(List<CreateAiMessageRequest> pending)
    {
        if (pending.Count == 0)
            return [];

        var saved = await _aiMessageService.CreateRangeAsync(pending);
        pending.Clear();
        return saved;
    }

    private static CreateAiMessageRequest BuildAiMessageRequest(
        Guid conversationId,
        string role,
        string? messageText = null,
        string? toolName = null,
        string? toolArgs = null,
        Guid? messageId = null,
        string? responseId = null,
        UsageTotals? usage = null)
    {
        return new CreateAiMessageRequest(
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

    /// <summary>
    /// Router'ın seçtiği Nebim tool'larını ve pazaryeri tool'larını tek listede modele sunar.
    /// </summary>
    private static List<OpenAiTool> BuildToolDefinitions(NebimToolSelectionResponse toolSelection, IReadOnlyList<OpenAiTool> marketplaceTools)
    {
        var tools = new List<OpenAiTool>();

        if (toolSelection.HasToolMatch && toolSelection.Tools is { Count: > 0 })
            tools.AddRange(toolSelection.Tools);

        tools.AddRange(marketplaceTools);
        return tools;
    }

    /// <summary>
    /// Koddaki araçlardan şirketin kullanabildiklerini bırakır. İzin bilgisi yoksa (Nebim, aracı olmayan eklenti) liste aynen döner.
    /// </summary>
    private static IReadOnlyList<OpenAiTool> FilterAllowedTools(IReadOnlyList<OpenAiTool> codeTools, ExtensionToolAccess? toolAccess)
    {
        return toolAccess is null
            ? codeTools
            : codeTools.Where(tool => toolAccess.AllowedToolNames.Contains(tool.Name)).ToList();
    }

    /// <summary>
    /// Extension kodu üzerinden tool bulunamazsa mention takma adlarıyla tekrar dener.
    /// </summary>
    private IReadOnlyList<OpenAiTool> ResolveMarketplaceTools(AiChatExtensionInfo extension)
    {
        var tools = MarketplaceExtensionTools.Resolve(_marketplaceToolRouter, extension);
        if (tools.Count == 0)
            _logger.LogWarning("Extension için marketplace tool bulunamadı. ExtensionCode={ExtensionCode}", extension.Code);

        return tools;
    }

    /// <summary>
    /// Tool yetersizlik kaydı açar; kayıt servisi hata fırlatmaz, sohbet akışı etkilenmez.
    /// </summary>
    private Task RecordToolGapAsync(
        ToolGapScope scope,
        AiToolGapReasonCode reason,
        CancellationToken cancellationToken,
        string? toolName = null,
        string? toolArgumentsJson = null,
        string? errorMessage = null,
        string? contextJson = null)
    {
        return _aiToolGapService.RecordAsync(new RecordAiToolGapRequest(
            reason,
            scope.CompanyId,
            scope.ExtensionId,
            scope.ConversationId,
            scope.UserMessageId,
            scope.UserId,
            null,
            scope.RequestText,
            toolName,
            toolArgumentsJson,
            errorMessage,
            contextJson), cancellationToken);
    }

    private static string BuildInfrastructureErrorMessage(Exception ex)
    {
        return ex switch
        {
            HttpRequestException => "AI servisine bağlanılamadı (Ollama/API). Lütfen servis çalıştığını ve endpoint ayarlarını kontrol edin.",
            SqlException or DbUpdateException => "Uygulama veritabanına erişilemiyor. Lütfen veritabanı bağlantı ayarlarını kontrol edin.",
            _ => ex.Message
        };
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // INTERNAL STATE MODELS
    // ══════════════════════════════════════════════════════════════════════════════

    private sealed record UserTurn(string Message, string? File, string? FileType, List<ChatHistoryItem> History);

    /// <summary>
    /// Bu turda açılacak tool yetersizlik kayıtlarının ortak alanları.
    /// </summary>
    private sealed record ToolGapScope(
        Guid CompanyId,
        Guid ExtensionId,
        Guid ConversationId,
        Guid UserMessageId,
        Guid? UserId,
        string RequestText);

    /// <summary>
    /// Birden fazla LLM çağrısının token/maliyet toplamı.
    /// </summary>
    private sealed class UsageTotals
    {
        public int InputTokens { get; private set; }
        public int OutputTokens { get; private set; }
        public int TotalTokens { get; private set; }
        public decimal? CostUsd { get; private set; }

        public void Add(OpenAiCallResult result)
        {
            var input = result.InputTokens ?? 0;
            var output = result.OutputTokens ?? 0;

            InputTokens += input;
            OutputTokens += output;
            TotalTokens += result.TotalTokens ?? (input + output);

            if (result.CostUsd.HasValue || CostUsd.HasValue)
                CostUsd = (CostUsd ?? 0m) + (result.CostUsd ?? 0m);
        }
    }

    /// <summary>
    /// Tool döngüsünün biriken durumu: yanıt, kullanım, tool çıktıları ve henüz yazılmamış AiMessage kayıtları.
    /// </summary>
    private sealed class ToolLoopOutcome
    {
        public string? FinalResponse { get; private set; }
        public string? ResponseId { get; private set; }
        public string? FirstModel { get; set; }
        public UsageTotals Usage { get; } = new();
        public List<NebimToolExecutionResponse> ToolExecutions { get; } = [];
        public List<CreateAiMessageRequest> PendingAiMessages { get; } = [];
        public AiChatResponse? Failure { get; private set; }

        public void Accept(OpenAiCallResult result)
        {
            FinalResponse = result.Response;
            ResponseId = result.ResponseId ?? ResponseId;
            Usage.Add(result);
        }

        public ToolLoopOutcome Fail(OpenAiCallResult result)
        {
            Failure = AiChatResponse.Failure(result.Error, result.Model, result.InputTokens, result.OutputTokens, result.TotalTokens, result.CostUsd);
            return this;
        }

        public ToolLoopOutcome Fail(string error, string? model)
        {
            Failure = AiChatResponse.Failure(error, model, Usage.InputTokens, Usage.OutputTokens, Usage.TotalTokens, Usage.CostUsd);
            return this;
        }
    }
}
