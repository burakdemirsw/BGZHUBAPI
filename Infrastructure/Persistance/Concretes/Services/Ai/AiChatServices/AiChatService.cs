using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Ai;
using Application.DTOs.Message;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services;
using Application.Services.Marketplace;
using Application.Services.Nebim;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// AI Chat orkestratörü: extension/asistan çözümleme → geçmiş → LLM → tool döngüsü → kalıcılaştırma.
/// Yardımcı sınıflar (resolver/builder) saf fonksiyondur; bu sınıf yalnızca akışı ve veri erişimini yönetir.
/// Yük altında: global sohbet slotu + konuşma kilidi alınır, konfigürasyon önbellekten okunur,
/// AiMessage kayıtları tek SaveChanges ile yazılır.
/// </summary>
public class AiChatService : IAiChatService
{
    private const int MaxChatHistory = 20;
    private const int MaxToolExecutionRounds = 10;
    private const string NebimExtensionCode = "nebim";

    private static readonly NebimToolSelectionResponse EmptyToolSelection = new([], [], [], false, false);

    private readonly IChatHistoryService _chatHistoryService;
    private readonly IMessageService _messageService;
    private readonly IAiMessageService _aiMessageService;
    private readonly IOpenAiClientService _openAiClientService;
    private readonly IConversationRepository _conversationRepository;
    private readonly INebimToolRouter _nebimToolRouter;
    private readonly IMarketplaceToolRouter _marketplaceToolRouter;
    private readonly INebimMissingToolRequestRepository _nebimMissingToolRequestRepository;
    private readonly IAiChatContextService _contextService;
    private readonly IAiChatConcurrencyLimiter _concurrencyLimiter;
    private readonly IAiChatQueueService _queueService;
    private readonly ILogger<AiChatService> _logger;

    public AiChatService(
        IChatHistoryService chatHistoryService,
        IMessageService messageService,
        IAiMessageService aiMessageService,
        IOpenAiClientService openAiClientService,
        IConversationRepository conversationRepository,
        INebimToolRouter nebimToolRouter,
        IMarketplaceToolRouter marketplaceToolRouter,
        INebimMissingToolRequestRepository nebimMissingToolRequestRepository,
        IAiChatContextService contextService,
        IAiChatConcurrencyLimiter concurrencyLimiter,
        IAiChatQueueService queueService,
        ILogger<AiChatService> logger)
    {
        _chatHistoryService = chatHistoryService;
        _messageService = messageService;
        _aiMessageService = aiMessageService;
        _openAiClientService = openAiClientService;
        _conversationRepository = conversationRepository;
        _nebimToolRouter = nebimToolRouter;
        _marketplaceToolRouter = marketplaceToolRouter;
        _nebimMissingToolRequestRepository = nebimMissingToolRequestRepository;
        _contextService = contextService;
        _concurrencyLimiter = concurrencyLimiter;
        _queueService = queueService;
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

        var conversationExists = await _conversationRepository
            .GetWhere(c => c.Id == request.ConversationId, tracking: false)
            .AnyAsync(cancellationToken);

        if (!conversationExists)
            throw AppErrors.ConversationNotFound;

        // Extension komutu/mention'ı burada doğrulanır ki hatalı istek kuyruğa girmeden 400 alsın.
        var extensions = await _contextService.GetActiveExtensionsAsync(request.CompanyId, cancellationToken);
        var resolution = AiChatExtensionResolver.Resolve(request.Message, extensions);
        if (!resolution.IsSuccess)
            throw new InvalidOperationException(resolution.Error);

        var userMessage = await CreateUserMessageAsync(request with { Message = resolution.EffectiveMessage });

        await _queueService.EnqueueAsync(
            new AiChatJob(request.ConversationId, request.CompanyId, request.UserId, request.AssistantId, userMessage.Id, DateTime.Now),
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
        var conversation = await _conversationRepository
            .GetWhere(c => c.Id == request.ConversationId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

        if (conversation is null)
            return AiChatResponse.Failure("Conversation not found.");

        // Geçmiş, bu turun kullanıcı mesajı(ları) hariç tutularak modele verilir; mesaj ayrıca eklenir.
        var history = await _chatHistoryService.GetChatHistoryAsync(request.ConversationId, MaxChatHistory);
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

        var assistant = await _contextService.GetAssistantAsync(request.CompanyId, request.AssistantId, cancellationToken)
            ?? throw new InvalidOperationException("No active AI assistant found for the company.");
        var orderedModelCodes = await _contextService.GetOrderedModelCodesAsync(assistant.AiProviderId, cancellationToken);

        var userMessageId = request.UserMessageId
            ?? (await CreateUserMessageAsync(request with { Message = effectiveMessage })).Id;

        var knowledge = await _contextService.GetKnowledgeAsync(request.CompanyId, assistant.Id, extension.ExtensionId, cancellationToken);
        var prompts = AiChatInstructionBuilder.BuildPrompts(request.CompanyId, knowledge.KnowledgeTexts);
        var (baseInstructions, input) = _openAiClientService.BuildOpenAiMessages(prompts, turn.History, effectiveMessage, turn.File, turn.FileType);

        var toolSelection = isNebim
            ? await _nebimToolRouter.SelectToolsAsync(request.CompanyId, effectiveMessage, cancellationToken)
            : EmptyToolSelection;

        var marketplaceTools = isNebim ? [] : ResolveMarketplaceTools(extension);

        if (isNebim && AiChatInstructionBuilder.ShouldSaveMissingToolRequest(effectiveMessage, toolSelection))
            await SaveMissingToolRequestAsync(request, effectiveMessage, assistant.Id, userMessageId, toolSelection);

        var instructions = AiChatInstructionBuilder.BuildInstructions(baseInstructions, toolSelection.HasToolMatch, knowledge.GuidanceMap);
        var toolDefinitions = BuildToolDefinitions(toolSelection, marketplaceTools);
        var logContext = new AiRequestLogContext(request.CompanyId, request.UserId, request.ConversationId, assistant.Id);

        var outcome = await RunToolLoopAsync(
            request, assistant.Id, extension.Code, instructions, input, toolDefinitions, logContext, orderedModelCodes, cancellationToken);

        if (outcome.Failure is not null)
        {
            // Ara adımlar (function_call kayıtları) hata durumunda da denetim izi için saklanır.
            await FlushAiMessagesAsync(outcome.PendingAiMessages);
            return outcome.Failure with { UserMessageId = userMessageId };
        }

        var render = AiChatRenderPayloadBuilder.Build(outcome.FinalResponse, outcome.ToolExecutions);

        var assistantMessage = await _messageService.CreateAsync(new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: outcome.FinalResponse,
            File: null,
            FileType: null,
            Source: nameof(AiMessageSource.assistant),
            CreatedUserId: request.UserId,
            RenderPayloadJson: render.Json));

        conversation.LastMessageId = assistantMessage.Id;
        conversation.LastMessageDate = assistantMessage.CreatedDate;
        _conversationRepository.Update(conversation);
        await _conversationRepository.SaveChangesAsync();

        outcome.PendingAiMessages.Add(BuildAiMessageRequest(
            request.ConversationId,
            assistant.Id,
            nameof(AiMessageSource.assistant),
            messageText: outcome.FinalResponse,
            messageId: assistantMessage.Id,
            responseId: outcome.ResponseId,
            usage: outcome.Usage));

        var savedAiMessages = await FlushAiMessagesAsync(outcome.PendingAiMessages);
        var aiMessageId = savedAiMessages.Count > 0 ? savedAiMessages[^1].Id : (Guid?)null;

        return new AiChatResponse(
            true,
            outcome.FinalResponse,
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
            render.ExcelUrl);
    }

    /// <summary>
    /// Model → tool → model döngüsünü çalıştırır. Tool çağrısı kalmayınca son yanıtı döner.
    /// </summary>
    private async Task<ToolLoopOutcome> RunToolLoopAsync(
        AiChatRequest request,
        Guid assistantId,
        string extensionCode,
        string instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? toolDefinitions,
        AiRequestLogContext logContext,
        IReadOnlyList<string> orderedModelCodes,
        CancellationToken cancellationToken)
    {
        var outcome = new ToolLoopOutcome();
        var currentResult = await _openAiClientService.SendChatCompletionAsync(instructions, input, toolDefinitions, logContext, orderedModelCodes, cancellationToken);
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
                return outcome.Fail("AI tool execution round limit reached.", currentResult.Model);
            }

            foreach (var toolCall in currentResult.ToolCalls)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var toolName = toolCall.Function?.Name;
                var toolArguments = toolCall.Function?.Arguments;

                outcome.PendingAiMessages.Add(BuildAiMessageRequest(
                    request.ConversationId, assistantId, nameof(AiMessageSource.function_call),
                    toolName: toolName, toolArgs: toolArguments, responseId: outcome.ResponseId));

                input.Add(new OpenAiInputItem
                {
                    Type = nameof(AiMessageSource.function_call),
                    CallId = toolCall.Id,
                    Name = toolName,
                    Arguments = toolArguments
                });

                var toolExecution = await HandleToolCallAsync(toolCall, request, outcome.ToolExecutions, extensionCode, cancellationToken);
                outcome.ToolExecutions.Add(toolExecution);
                var toolResult = AiToolResultPreviewBuilder.Build(toolExecution);

                outcome.PendingAiMessages.Add(BuildAiMessageRequest(
                    request.ConversationId, assistantId, nameof(AiMessageSource.function_call_output),
                    messageText: toolResult, toolName: toolName));

                input.Add(new OpenAiInputItem
                {
                    Type = nameof(AiMessageSource.function_call_output),
                    CallId = toolCall.Id,
                    Output = toolResult
                });
            }

            currentResult = await _openAiClientService.SendChatCompletionAsync(instructions, input, toolDefinitions, logContext, orderedModelCodes, cancellationToken);
            if (!currentResult.Success)
                return outcome.Fail(currentResult);

            outcome.Accept(currentResult);
        }

        return outcome;
    }

    private async Task<NebimToolExecutionResponse> HandleToolCallAsync(
        OpenAiToolCall toolCall,
        AiChatRequest request,
        IReadOnlyList<NebimToolExecutionResponse> previousExecutions,
        string activeExtensionCode,
        CancellationToken cancellationToken)
    {
        var functionName = toolCall.Function?.Name;
        if (string.IsNullOrWhiteSpace(functionName))
            return new NebimToolExecutionResponse(false, string.Empty, string.Empty, string.Empty, "{}", null, null, "Tool name is required.");

        var resolvedArguments = AiToolArgumentResolver.Resolve(toolCall.Function!.Arguments, previousExecutions, _logger);

        var isNebim = string.Equals(activeExtensionCode, NebimExtensionCode, StringComparison.OrdinalIgnoreCase);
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
                marketplaceResult.ErrorMessage);
        }

        return await _nebimToolRouter.ExecuteToolAsync(request.CompanyId, functionName, resolvedArguments, request.ConversationId, cancellationToken);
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

    private Task<Application.DTOs.Message.MessageResponse> CreateUserMessageAsync(AiChatRequest request)
    {
        return _messageService.CreateAsync(new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: request.Message,
            File: request.File,
            FileType: request.FileType,
            Source: nameof(AiMessageSource.user),
            CreatedUserId: null));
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
        Guid assistantId,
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
            AssistantId: assistantId,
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
    /// Extension kodu üzerinden tool bulunamazsa mention takma adlarıyla tekrar dener.
    /// </summary>
    private IReadOnlyList<OpenAiTool> ResolveMarketplaceTools(AiChatExtensionInfo extension)
    {
        var candidates = new[] { extension.Code }.Concat(AiChatExtensionResolver.ParseMentionAliases(extension.Mention));

        foreach (var candidate in candidates)
        {
            var tools = _marketplaceToolRouter.GetTools(candidate);
            if (tools.Count > 0)
                return tools;
        }

        _logger.LogWarning("Extension için marketplace tool bulunamadı. ExtensionCode={ExtensionCode}", extension.Code);
        return [];
    }

    private async Task SaveMissingToolRequestAsync(AiChatRequest request, string message, Guid assistantId, Guid userMessageId, NebimToolSelectionResponse toolSelection)
    {
        var now = DateTime.Now;
        await _nebimMissingToolRequestRepository.AddAsync(new NebimMissingToolRequest
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            ConversationId = request.ConversationId,
            UserMessageId = userMessageId,
            UserId = request.UserId,
            AssistantId = assistantId,
            RequestText = message.Trim(),
            MatchedCategoryNamesJson = AiChatInstructionBuilder.SerializeList(toolSelection.MatchedCategoryNames),
            CandidateToolNamesJson = AiChatInstructionBuilder.SerializeList(toolSelection.CandidateToolNames),
            ReasonCode = toolSelection.HasCategoryMatch ? "NoMatchingToolInMatchedCategories" : "NoMatchingCategory",
            IsResolved = false,
            CreatedDate = now,
            UpdatedDate = now
        });

        await _nebimMissingToolRequestRepository.SaveChangesAsync();
    }

    private static string BuildInfrastructureErrorMessage(Exception ex)
    {
        return ex switch
        {
            HttpRequestException => "AI servisine bağlanılamadı (Ollama/API). Lütfen servis çalıştığını ve endpoint ayarlarını kontrol edin.",
            SqlException or DbUpdateException => "Nebim veritabanına erişilemiyor. Lütfen veritabanı bağlantı ayarlarını kontrol edin.",
            _ => ex.Message
        };
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // INTERNAL STATE MODELS
    // ══════════════════════════════════════════════════════════════════════════════

    private sealed record UserTurn(string Message, string? File, string? FileType, List<ChatHistoryItem> History);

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
