using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Net.Http;
using Application.DTOs.Ai;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services;
using Application.Services.Nebim;
using Application.Services.Marketplace;
using ClosedXML.Excel;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// AI Chat servisi - minimum çalışan Nebim odaklı implementasyon.
/// </summary>
public class AiChatService : IAiChatService
{
    private const int MaxChatHistory = 20;
    private const int MaxTableRows = 100;
    private const int MaxRenderPayloadTableRows = 10;
    private const int MaxToolPreviewRowsForModel = 10;
    private const int MaxToolPreviewPropertiesForModel = 20;
    private const int MaxToolPreviewNestedArrayItemsForModel = 5;
    private const int MaxToolPreviewDepthForModel = 4;
    private const int MaxToolPreviewStringLengthForModel = 300;
    private const int MaxToolExecutionRounds = 10;
    private const string MissingToolGuidanceProp = "assistant_missing_tool_guidance";
    private const string ToolResultCompressionGuidanceProp = "assistant_tool_result_compression_guidance";
    private const string TurkishSummaryGuidanceProp = "assistant_turkish_summary_guidance";
    private const string InvoicePdfWorkflowGuidanceProp = "assistant_invoice_pdf_workflow_guidance";
    private const string InnerProcessCodeResolutionGuidanceProp = "assistant_inner_process_code_resolution_guidance";

    private static readonly string[] DynamicInstructionGuidanceProps =
    [
        MissingToolGuidanceProp,
        ToolResultCompressionGuidanceProp,
        TurkishSummaryGuidanceProp,
        InvoicePdfWorkflowGuidanceProp,
        InnerProcessCodeResolutionGuidanceProp
    ];

    private static readonly Regex MentionRegex = new(@"@[a-zA-Z0-9_]+", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly IChatHistoryService _chatHistoryService;
    private readonly IMessageService _messageService;
    private readonly IAiMessageService _aiMessageService;
    private readonly IOpenAiClientService _openAiClientService;
    private readonly IConversationRepository _conversationRepository;
    private readonly IAiKnowledgeRepository _aiKnowledgeRepository;
    private readonly IAiAssistantRepository _aiAssistantRepository;
    private readonly IAiModelRepository _aiModelRepository;
    private readonly ICompanyExtensionRepository _companyExtensionRepository;
    private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
    private readonly INebimQueryService _nebimQueryService;
    private readonly INebimToolRouter _nebimToolRouter;
    private readonly IMarketplaceToolRouter _marketplaceToolRouter;
    private readonly INebimMissingToolRequestRepository _nebimMissingToolRequestRepository;
    private readonly IAiChatValidationService _aiChatValidationService;
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AiChatService> _logger;

    public AiChatService(
        IChatHistoryService chatHistoryService,
        IMessageService messageService,
        IAiMessageService aiMessageService,
        IOpenAiClientService openAiClientService,
        IConversationRepository conversationRepository,
        IAiKnowledgeRepository aiKnowledgeRepository,
        IAiAssistantRepository aiAssistantRepository,
        IAiModelRepository aiModelRepository,
        ICompanyExtensionRepository companyExtensionRepository,
        IExtensionDefinitionRepository extensionDefinitionRepository,
        INebimQueryService nebimQueryService,
        INebimToolRouter nebimToolRouter,
        IMarketplaceToolRouter marketplaceToolRouter,
        INebimMissingToolRequestRepository nebimMissingToolRequestRepository,
        IAiChatValidationService aiChatValidationService,
        IWebHostEnvironment webHostEnvironment,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AiChatService> logger)
    {
        _chatHistoryService = chatHistoryService;
        _messageService = messageService;
        _aiMessageService = aiMessageService;
        _openAiClientService = openAiClientService;
        _conversationRepository = conversationRepository;
        _aiKnowledgeRepository = aiKnowledgeRepository;
        _aiAssistantRepository = aiAssistantRepository;
        _aiModelRepository = aiModelRepository;
        _companyExtensionRepository = companyExtensionRepository;
        _extensionDefinitionRepository = extensionDefinitionRepository;
        _nebimQueryService = nebimQueryService;
        _nebimToolRouter = nebimToolRouter;
        _marketplaceToolRouter = marketplaceToolRouter;
        _nebimMissingToolRequestRepository = nebimMissingToolRequestRepository;
        _aiChatValidationService = aiChatValidationService;
        _webHostEnvironment = webHostEnvironment;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<AiChatResponse> SendMessageAsync(AiChatRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            // Geçici olarak devre dışı bırakıldı: mevcut validation katmanı eski AI akışına göre yazıldığı için
            // yeni sade Nebim odaklı reply akışını gereksiz yere engelleyebiliyor. Validation kuralları
            // yeni akışa göre yeniden düzenlendikten sonra tekrar aktif edilmelidir.
            // var validationResult = await _aiChatValidationService.ValidateAsync(request);
            // if (validationResult?.Response is not null)
            //     return validationResult.Response;

            var conversation = await _conversationRepository
                .GetWhere(c => c.Id == request.ConversationId, tracking: false)
                .FirstOrDefaultAsync();

            if (conversation is null)
            {
                return new AiChatResponse(false, null, "Conversation not found.", null, null, null, null, null);
            }

            var hasExplicitExtensionSelection = false;

            if (TryParseReplyExtensionCommand(request.Message, out var extensionCodeFromReply, out var effectiveMessage, out var replyValidationError))
            {
                if (!string.IsNullOrWhiteSpace(replyValidationError))
                    return new AiChatResponse(false, null, replyValidationError, null, null, null, null, null);

                hasExplicitExtensionSelection = !string.IsNullOrWhiteSpace(extensionCodeFromReply);
                request = request with { Message = effectiveMessage };
            }

            if (!hasExplicitExtensionSelection)
            {
                var mentionResolution = await ResolveExtensionCodeFromMentionAsync(request.CompanyId, request.Message);
                if (!mentionResolution.IsSuccess)
                    return new AiChatResponse(false, null, mentionResolution.ErrorMessage, null, null, null, null, null);

                if (mentionResolution.HasMention)
                {
                    hasExplicitExtensionSelection = true;
                    extensionCodeFromReply = mentionResolution.ExtensionCode;
                }
            }

            var activeCompanyExtension = await ResolveCompanyExtensionAsync(request.CompanyId, extensionCodeFromReply, hasExplicitExtensionSelection);
            if (activeCompanyExtension is null)
            {
                var extensionError = string.IsNullOrWhiteSpace(extensionCodeFromReply)
                    ? "Şirket için aktif bir extension bulunamadı."
                    : $"'{extensionCodeFromReply}' extension'ı şirket için aktif değil veya tanımlı değil.";
                return new AiChatResponse(false, null, extensionError, null, null, null, null, null);
            }

            if (string.Equals(activeCompanyExtension.Extension.Code, "nebim", StringComparison.OrdinalIgnoreCase))
            {
                var canAccessNebimDb = await _nebimQueryService.CanAccessAsync();
                if (!canAccessNebimDb)
                {
                    _logger.LogWarning("Nebim extension için erişim kontrolü başarısız oldu. ConversationId={ConversationId}", request.ConversationId);
                    return new AiChatResponse(false, null, "Nebim veritabanına erişilemiyor. Lütfen bağlantı ayarlarını kontrol edin.", null, null, null, null, null);
                }
            }

            var assistant = await ResolveAssistantAsync(request);
            var orderedModelCodes = await GetOrderedModelCodesAsync(assistant.AiProviderId);

            var userMessage = await _messageService.CreateAsync(new Application.DTOs.Message.CreateMessageRequest(
                ConversationId: request.ConversationId,
                MessageContent: request.Message,
                File: request.File,
                FileType: request.FileType,
                Source: nameof(AiMessageSource.user),
                CreatedUserId: null));

            var chatHistory = await _chatHistoryService.GetChatHistoryAsync(request.ConversationId, MaxChatHistory);
            var prompts = await BuildPromptsAsync(request.CompanyId, assistant.Id, activeCompanyExtension.ExtensionId);
            var (baseInstructions, input) = _openAiClientService.BuildOpenAiMessages(prompts, chatHistory, request.Message, request.File, request.FileType);
            var toolSelection = string.Equals(activeCompanyExtension.Extension.Code, "nebim", StringComparison.OrdinalIgnoreCase)
                ? await _nebimToolRouter.SelectToolsAsync(request.CompanyId, request.Message)
                : new NebimToolSelectionResponse([], [], [], false, false);

            var marketplaceTools = string.Equals(activeCompanyExtension.Extension.Code, "nebim", StringComparison.OrdinalIgnoreCase)
                ? []
                : ResolveMarketplaceTools(activeCompanyExtension.Extension);

            if (string.Equals(activeCompanyExtension.Extension.Code, "nebim", StringComparison.OrdinalIgnoreCase) &&
                ShouldSaveMissingToolRequest(request.Message, toolSelection))
                await SaveMissingToolRequestAsync(request, assistant.Id, userMessage.Id, toolSelection);

            var instructionGuidanceMap = await GetInstructionGuidanceMapAsync(request.CompanyId, assistant.Id, activeCompanyExtension.ExtensionId);
            var instructions = AppendToolResultCompressionGuidance(
                AppendInnerProcessCodeResolutionGuidance(
                    AppendMissingToolGuidance(baseInstructions, toolSelection, instructionGuidanceMap),
                    instructionGuidanceMap),
                instructionGuidanceMap);
            instructions = AppendInvoicePdfWorkflowGuidance(instructions, instructionGuidanceMap);
            instructions = AppendTurkishSummaryGuidance(instructions, instructionGuidanceMap);
            var toolDefinitions = BuildToolDefinitions(toolSelection, marketplaceTools);
            var logContext = new AiRequestLogContext(request.CompanyId, request.UserId, request.ConversationId, assistant.Id);
            var openAiResult = await _openAiClientService.SendChatCompletionAsync(instructions, input, toolDefinitions, logContext, orderedModelCodes);

            if (!openAiResult.Success)
            {
                return new AiChatResponse(
                    false,
                    null,
                    openAiResult.Error,
                    openAiResult.Model,
                    openAiResult.InputTokens,
                    openAiResult.OutputTokens,
                    openAiResult.TotalTokens,
                    openAiResult.CostUsd,
                    userMessage.Id,
                    null,
                    null);
            }

            var totalInputTokens = openAiResult.InputTokens ?? 0;
            var totalOutputTokens = openAiResult.OutputTokens ?? 0;
            var totalTokens = openAiResult.TotalTokens ?? (totalInputTokens + totalOutputTokens);
            var totalCost = openAiResult.CostUsd;
            var finalResponse = openAiResult.Response;
            var responseId = openAiResult.ResponseId;
            var toolExecutions = new List<NebimToolExecutionResponse>();
            var currentResult = openAiResult;
            var executionRound = 0;

            while (currentResult.ToolCalls is { Count: > 0 })
            {
                executionRound++;
                if (executionRound > MaxToolExecutionRounds)
                {
                    _logger.LogWarning("AI tool execution round limit reached for conversation {ConversationId}", request.ConversationId);
                    return new AiChatResponse(false, null, "AI tool execution round limit reached.", currentResult.Model, totalInputTokens, totalOutputTokens, totalTokens, totalCost, userMessage.Id, null, null);
                }

                foreach (var toolCall in currentResult.ToolCalls)
                {
                    await _aiMessageService.CreateAsync(new CreateAiMessageRequest(
                        MessageId: null,
                        AssistantId: assistant.Id,
                        ConversationId: request.ConversationId,
                        Role: nameof(AiMessageSource.function_call),
                        MessageText: null,
                        ToolName: toolCall.Function?.Name,
                        ToolArgs: toolCall.Function?.Arguments,
                        ResponseId: responseId,
                        InputTokens: null,
                        OutputTokens: null,
                        TotalTokens: null,
                        CostUsd: null,
                        Source: nameof(AiMessageSource.function_call)));

                    input.Add(new OpenAiInputItem
                    {
                        Type = nameof(AiMessageSource.function_call),
                        CallId = toolCall.Id,
                        Name = toolCall.Function?.Name,
                        Arguments = toolCall.Function?.Arguments
                    });

                    var toolExecution = await HandleToolCallAsync(toolCall, request, logContext, toolExecutions, activeCompanyExtension.Extension.Code);
                    toolExecutions.Add(toolExecution);
                    var toolResult = BuildToolResultForModel(toolExecution);

                    await _aiMessageService.CreateAsync(new CreateAiMessageRequest(
                        MessageId: null,
                        AssistantId: assistant.Id,
                        ConversationId: request.ConversationId,
                        Role: nameof(AiMessageSource.function_call_output),
                        MessageText: toolResult,
                        ToolName: toolCall.Function?.Name,
                        ToolArgs: null,
                        ResponseId: null,
                        InputTokens: null,
                        OutputTokens: null,
                        TotalTokens: null,
                        CostUsd: null,
                        Source: nameof(AiMessageSource.function_call_output)));

                    input.Add(new OpenAiInputItem
                    {
                        Type = nameof(AiMessageSource.function_call_output),
                        CallId = toolCall.Id,
                        Output = toolResult
                    });
                }

                var followUpResult = await _openAiClientService.SendChatCompletionAsync(instructions, input, toolDefinitions, logContext, orderedModelCodes);
                if (!followUpResult.Success)
                {
                    return new AiChatResponse(
                        false,
                        null,
                        followUpResult.Error,
                        followUpResult.Model,
                        followUpResult.InputTokens,
                        followUpResult.OutputTokens,
                        followUpResult.TotalTokens,
                        followUpResult.CostUsd,
                        userMessage.Id,
                        null,
                        null);
                }

                finalResponse = followUpResult.Response;
                responseId = followUpResult.ResponseId ?? responseId;
                totalInputTokens += followUpResult.InputTokens ?? 0;
                totalOutputTokens += followUpResult.OutputTokens ?? 0;
                totalTokens += followUpResult.TotalTokens ?? ((followUpResult.InputTokens ?? 0) + (followUpResult.OutputTokens ?? 0));
                totalCost = (totalCost ?? 0m) + (followUpResult.CostUsd ?? 0m);
                currentResult = followUpResult;
            }

            var renderToolExecutions = SelectRenderToolExecutions(toolExecutions);
            var blocks = BuildResponseBlocks(finalResponse, renderToolExecutions, includeStructuredBlocks: renderToolExecutions.Count > 0);
            var primaryImage = FindPrimaryImage(blocks);
            string? excelUrl = null;
            var hasImage = primaryImage is not null;
            var hasExcel = !string.IsNullOrWhiteSpace(excelUrl);
            var responseType = ResolveResponseType(blocks, hasExcel);
            var renderToolPayloads = BuildToolPayloads(renderToolExecutions);
            var renderPayload = SerializeRenderPayload(new AiChatRenderPayload(responseType, blocks, renderToolPayloads, hasImage, primaryImage?.Url, hasExcel, excelUrl));

            var assistantMessage = await _messageService.CreateAsync(new Application.DTOs.Message.CreateMessageRequest(
                ConversationId: request.ConversationId,
                MessageContent: finalResponse,
                File: null,
                FileType: null,
                Source: nameof(AiMessageSource.assistant),
                CreatedUserId: request.UserId,
                RenderPayloadJson: renderPayload));

            conversation.LastMessageId = assistantMessage.Id;
            conversation.LastMessageDate = assistantMessage.CreatedDate;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();

            var aiMessage = await _aiMessageService.CreateAsync(new CreateAiMessageRequest(
                MessageId: assistantMessage.Id,
                AssistantId: assistant.Id,
                ConversationId: request.ConversationId,
                Role: nameof(AiMessageSource.assistant),
                MessageText: finalResponse,
                ToolName: null,
                ToolArgs: null,
                ResponseId: responseId,
                InputTokens: totalInputTokens,
                OutputTokens: totalOutputTokens,
                TotalTokens: totalTokens,
                CostUsd: totalCost,
                Source: nameof(AiMessageSource.assistant)));

            return new AiChatResponse(
                true,
                finalResponse,
                null,
                openAiResult.Model,
                totalInputTokens,
                totalOutputTokens,
                totalTokens,
                totalCost,
                userMessage.Id,
                assistantMessage.Id,
                aiMessage.Id,
                responseType,
                blocks,
                renderToolPayloads,
                hasImage,
                primaryImage?.Url,
                hasExcel,
                excelUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI chat failed for conversation {ConversationId}", request.ConversationId);
            return new AiChatResponse(false, null, BuildInfrastructureErrorMessage(ex), null, null, null, null, null);
        }
    }

    private static string BuildInfrastructureErrorMessage(Exception ex)
    {
        if (ex is HttpRequestException)
            return "AI servisine bağlanılamadı (Ollama/API). Lütfen servis çalıştığını ve endpoint ayarlarını kontrol edin.";

        if (ex is SqlException || ex is DbUpdateException)
            return "Nebim veritabanına erişilemiyor. Lütfen veritabanı bağlantı ayarlarını kontrol edin.";

        return ex.Message;
    }

    private async Task<CompanyExtension?> ResolveCompanyExtensionAsync(Guid companyId, string? extensionCode, bool hasExplicitExtensionSelection)
    {
        if (!string.IsNullOrWhiteSpace(extensionCode))
        {
            var extension = await _extensionDefinitionRepository
                .GetWhere(x => x.IsActive && x.Code == extensionCode, tracking: false)
                .FirstOrDefaultAsync();

            if (extension is null)
                return null;

            return await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extension.Id && x.IsEnabled, tracking: false)
                .Include(x => x.Extension)
                .FirstOrDefaultAsync();
        }

        if (hasExplicitExtensionSelection)
            return null;

        return await _companyExtensionRepository
            .GetWhere(x => x.CompanyId == companyId && x.IsEnabled, tracking: false)
            .Include(x => x.Extension)
            .Where(x => x.Extension.IsActive)
            .OrderByDescending(x => x.Priority)
            .ThenByDescending(x => x.UpdatedDate)
            .FirstOrDefaultAsync();
    }

    private static bool TryParseReplyExtensionCommand(string message, out string? extensionCode, out string effectiveMessage, out string? validationError)
    {
        extensionCode = null;
        effectiveMessage = message;
        validationError = null;

        if (string.IsNullOrWhiteSpace(message))
            return false;

        var trimmed = message.Trim();
        if (!trimmed.StartsWith("/reply", StringComparison.OrdinalIgnoreCase))
            return false;

        var parts = trimmed.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            validationError = "'/reply' komutunda extension zorunludur. Örnek: /reply trendyol Siparişimi kontrol et";
            return true;
        }

        if (parts.Length < 3 || string.IsNullOrWhiteSpace(parts[2]))
        {
            validationError = "'/reply' komutunda mesaj zorunludur. Örnek: /reply trendyol Siparişimi kontrol et";
            return true;
        }

        extensionCode = parts[1].Trim().TrimStart('/').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(extensionCode))
        {
            validationError = "'/reply' komutunda geçerli bir extension değeri gönderilmelidir.";
            return true;
        }

        effectiveMessage = parts[2].Trim();
        return true;
    }

    private async Task<MentionResolution> ResolveExtensionCodeFromMentionAsync(Guid companyId, string message)
    {
        var mentions = ExtractMentions(message);
        if (mentions.Count == 0)
            return MentionResolution.NoMention;

        var activeCompanyExtensions = await _companyExtensionRepository
            .GetWhere(x => x.CompanyId == companyId && x.IsEnabled, tracking: false)
            .Include(x => x.Extension)
            .Where(x => x.Extension.IsActive)
            .OrderByDescending(x => x.Priority)
            .ThenByDescending(x => x.UpdatedDate)
            .ToListAsync();

        if (activeCompanyExtensions.Count == 0)
            return MentionResolution.Fail("Şirket için aktif bir extension bulunamadı.");

        foreach (var mention in mentions)
        {
            var matchedExtension = activeCompanyExtensions
                .FirstOrDefault(companyExtension => IsMentionMatch(companyExtension.Extension, mention));

            if (matchedExtension is not null)
                return MentionResolution.Success(matchedExtension.Extension.Code);
        }

        return MentionResolution.Fail($"Mesajdaki mention için aktif extension bulunamadı: {string.Join(", ", mentions)}");
    }

    private static List<string> ExtractMentions(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return [];

        return MentionRegex.Matches(message)
            .Select(x => NormalizeMentionToken(x.Value))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsMentionMatch(ExtensionDefinition extension, string mention)
    {
        if (extension is null)
            return false;

        var normalizedMention = NormalizeMentionToken(mention);
        if (string.IsNullOrWhiteSpace(normalizedMention))
            return false;

        var extensionCodeMention = NormalizeMentionToken($"@{extension.Code}");
        if (string.Equals(normalizedMention, extensionCodeMention, StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var alias in ParseMentionAliases(extension.Mention))
        {
            if (string.Equals(normalizedMention, alias, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Extension kodu üzerinden tool bulunamazsa mention takma adlarıyla tekrar dener.
    /// </summary>
    private IReadOnlyList<OpenAiTool> ResolveMarketplaceTools(ExtensionDefinition extension)
    {
        var tools = _marketplaceToolRouter.GetTools(extension.Code);
        if (tools.Count > 0)
            return tools;

        foreach (var alias in ParseMentionAliases(extension.Mention))
        {
            tools = _marketplaceToolRouter.GetTools(alias);
            if (tools.Count > 0)
                return tools;
        }

        _logger.LogWarning("Extension için marketplace tool bulunamadı. ExtensionCode={ExtensionCode}", extension.Code);
        return [];
    }

    private static IEnumerable<string> ParseMentionAliases(string? mention)
    {
        if (string.IsNullOrWhiteSpace(mention))
            yield break;

        var tokens = mention.Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var token in tokens)
        {
            var normalizedToken = NormalizeMentionToken(token);
            if (!string.IsNullOrWhiteSpace(normalizedToken))
                yield return normalizedToken;
        }
    }

    private static string NormalizeMentionToken(string token)
    {
        var trimmed = token?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            return string.Empty;

        return trimmed.StartsWith('@')
            ? trimmed.ToLowerInvariant()
            : $"@{trimmed.ToLowerInvariant()}";
    }

    private readonly record struct MentionResolution(bool HasMention, bool IsSuccess, string? ExtensionCode, string? ErrorMessage)
    {
        public static MentionResolution NoMention => new(false, true, null, null);
        public static MentionResolution Success(string extensionCode) => new(true, true, extensionCode, null);
        public static MentionResolution Fail(string message) => new(true, false, null, message);
    }

    public Task<ProductSearchResult> SearchProductsAsync(ProductSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.FromResult(new ProductSearchResult(false, "Only get_nebim_order tool is enabled for now.", null));
    }

    private async Task<AiAssistant> ResolveAssistantAsync(AiChatRequest request)
    {
        if (request.AssistantId.HasValue)
        {
            var existingAssistant = await _aiAssistantRepository.GetByIdAsync(request.AssistantId.Value);
            if (existingAssistant is not null)
                return existingAssistant;
        }

        var assistant = await _aiAssistantRepository
            .GetWhere(a => a.CompanyId == request.CompanyId && !a.IsBlocked, tracking: false)
            .OrderBy(a => a.CreatedDate)
            .FirstOrDefaultAsync();

        if (assistant is not null)
            return assistant;

        throw new InvalidOperationException("No active AI assistant found for the company.");
    }

    private async Task<List<string>> GetOrderedModelCodesAsync(Guid aiProviderId)
    {
        return await _aiModelRepository
            .GetWhere(m => m.AiProviderId == aiProviderId && !m.IsBlocked, tracking: false)
            .OrderBy(m => m.PriorityOrder)
            .ThenBy(m => m.Name)
            .Select(m => m.ModelCode)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToListAsync();
    }

    private async Task<List<Prompt>> BuildPromptsAsync(Guid companyId, Guid assistantId, Guid extensionId)
    {
        var knowledgeItems = await _aiKnowledgeRepository
            .GetWhere(k => k.CompanyId == companyId && k.AiAssistantId == assistantId && k.ExtensionId == extensionId, tracking: false)
            .OrderBy(k => k.CreatedDate)
            .ToListAsync();

        var promptKnowledgeItems = knowledgeItems
            .Where(k => !DynamicInstructionGuidanceProps.Contains(k.Prop, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var promptText = AiAssistantBaseKnowledgeBuilder.BuildPromptText(promptKnowledgeItems.Select(k => k.Value));

        return
        [
            new Prompt
            {
                Id = Guid.Empty,
                CompanyId = companyId,
                UserId = null,
                PromptText = promptText,
                ShortDescription = "Runtime assistant instructions",
                Order = 1,
                IsFirst = true
            }
        ];
    }

    private async Task<Dictionary<string, string>> GetInstructionGuidanceMapAsync(Guid companyId, Guid assistantId, Guid extensionId)
    {
        var guidanceItems = await _aiKnowledgeRepository
            .GetWhere(
                k => k.CompanyId == companyId &&
                     k.AiAssistantId == assistantId &&
                     k.ExtensionId == extensionId &&
                     DynamicInstructionGuidanceProps.Contains(k.Prop),
                tracking: false)
            .OrderByDescending(k => k.UpdatedDate)
            .ToListAsync();

        var guidanceMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in guidanceItems)
        {
            if (string.IsNullOrWhiteSpace(item.Prop) || string.IsNullOrWhiteSpace(item.Value))
                continue;

            if (!guidanceMap.ContainsKey(item.Prop))
                guidanceMap[item.Prop] = item.Value.Trim();
        }

        return guidanceMap;
    }

    /// <summary>
    /// Router'ın seçtiği hazır tool'ları modele sunar.
    /// </summary>
    private static List<OpenAiTool>? BuildToolDefinitions(NebimToolSelectionResponse toolSelection, IReadOnlyList<OpenAiTool>? marketplaceTools)
    {
        var tools = new List<OpenAiTool>();

        if (toolSelection.HasToolMatch && toolSelection.Tools is { Count: > 0 })
            tools.AddRange(toolSelection.Tools);

        if (marketplaceTools is { Count: > 0 })
            tools.AddRange(marketplaceTools);

        return tools;
    }

    private async Task<NebimToolExecutionResponse> HandleToolCallAsync(
        OpenAiToolCall toolCall,
        AiChatRequest request,
        AiRequestLogContext logContext,
        IReadOnlyList<NebimToolExecutionResponse> previousExecutions,
        string activeExtensionCode)
    {
        var functionName = toolCall.Function?.Name;
        if (string.IsNullOrWhiteSpace(functionName))
        {
            return new NebimToolExecutionResponse(false, string.Empty, string.Empty, string.Empty, "{}", null, null, "Tool name is required.");
        }

        var resolvedArguments = ResolveToolArguments(toolCall.Function.Arguments, previousExecutions);

        if (!string.Equals(activeExtensionCode, "nebim", StringComparison.OrdinalIgnoreCase) &&
            _marketplaceToolRouter.CanHandle(functionName))
        {
            var marketplaceResult = await _marketplaceToolRouter.ExecuteToolAsync(
                request.CompanyId,
                functionName,
                resolvedArguments,
                default);

            return new NebimToolExecutionResponse(
                marketplaceResult.Success,
                marketplaceResult.ToolName,
                marketplaceResult.ToolName,
                "marketplace_select",
                marketplaceResult.DataJson ?? "{}",
                marketplaceResult.RowCount,
                null,
                marketplaceResult.ErrorMessage);
        }

        return await _nebimToolRouter.ExecuteToolAsync(
            request.CompanyId,
            functionName,
            resolvedArguments,
            request.ConversationId);
    }

    private string ResolveToolArguments(string? argumentsJson, IReadOnlyList<NebimToolExecutionResponse> previousExecutions)
    {
        var payload = string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson;

        JsonNode? rootNode;
        try
        {
            rootNode = JsonNode.Parse(payload);
        }
        catch (JsonException)
        {
            return payload;
        }

        if (rootNode is null)
            return payload;

        var isChanged = ResolveCallbackValuesRecursive(rootNode, previousExecutions);
        return isChanged ? rootNode.ToJsonString() : payload;
    }

    private bool ResolveCallbackValuesRecursive(JsonNode node, IReadOnlyList<NebimToolExecutionResponse> previousExecutions)
    {
        var changed = false;

        if (node is JsonObject jsonObject)
        {
            foreach (var property in jsonObject.ToList())
            {
                if (property.Value is null)
                    continue;

                if (property.Value is JsonValue valueNode &&
                    valueNode.TryGetValue<string>(out var placeholder) &&
                    TryResolveCallbackPlaceholder(placeholder, previousExecutions, out var resolvedValue))
                {
                    jsonObject[property.Key] = resolvedValue;
                    changed = true;
                    continue;
                }

                changed |= ResolveCallbackValuesRecursive(property.Value, previousExecutions);
            }
        }
        else if (node is JsonArray jsonArray)
        {
            for (var i = 0; i < jsonArray.Count; i++)
            {
                var item = jsonArray[i];
                if (item is null)
                    continue;

                if (item is JsonValue valueNode &&
                    valueNode.TryGetValue<string>(out var placeholder) &&
                    TryResolveCallbackPlaceholder(placeholder, previousExecutions, out var resolvedValue))
                {
                    jsonArray[i] = resolvedValue;
                    changed = true;
                    continue;
                }

                changed |= ResolveCallbackValuesRecursive(item, previousExecutions);
            }
        }

        return changed;
    }

    private bool TryResolveCallbackPlaceholder(string? placeholder, IReadOnlyList<NebimToolExecutionResponse> previousExecutions, out string resolvedValue)
    {
        resolvedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(placeholder) || !placeholder.StartsWith("CALLBACK_PARAM_", StringComparison.Ordinal))
            return false;

        var parameterName = placeholder["CALLBACK_PARAM_".Length..];
        if (string.IsNullOrWhiteSpace(parameterName))
            return false;

        for (var index = previousExecutions.Count - 1; index >= 0; index--)
        {
            var execution = previousExecutions[index];
            if (!execution.Success || string.IsNullOrWhiteSpace(execution.ResponseJson))
                continue;

            if (TryResolveValueFromJson(execution.ResponseJson, parameterName, out resolvedValue))
                return true;
        }

        _logger.LogWarning("Callback param resolve edilemedi. Placeholder={Placeholder}", placeholder);
        return false;
    }

    private static bool TryResolveValueFromJson(string responseJson, string parameterName, out string value)
    {
        value = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(responseJson);
            return TryResolveValueFromElement(document.RootElement, parameterName, out value);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryResolveValueFromElement(JsonElement element, string parameterName, out string value)
    {
        value = string.Empty;

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, parameterName, StringComparison.OrdinalIgnoreCase) &&
                    TryReadScalarAsString(property.Value, out value))
                {
                    return true;
                }

                if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array &&
                    TryResolveValueFromElement(property.Value, parameterName, out value))
                {
                    return true;
                }
            }

            return false;
        }

        if (element.ValueKind != JsonValueKind.Array)
            return false;

        foreach (var item in element.EnumerateArray())
        {
            if (TryResolveValueFromElement(item, parameterName, out value))
                return true;
        }

        return false;
    }

    private static bool TryReadScalarAsString(JsonElement element, out string value)
    {
        value = string.Empty;
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                value = element.GetString() ?? string.Empty;
                return !string.IsNullOrWhiteSpace(value);
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                value = element.ToString();
                return !string.IsNullOrWhiteSpace(value);
            default:
                return false;
        }
    }

    private static string BuildToolResultForModel(NebimToolExecutionResponse execution)
    {
        if (execution.Success)
        {
            if (string.IsNullOrWhiteSpace(execution.ResponseJson))
            {
                return JsonSerializer.Serialize(new
                {
                    success = true,
                    toolName = execution.ToolName,
                    rowCount = execution.RowCount,
                    previewType = "none",
                    previewRowCount = (int?)null,
                    omittedRowCount = (int?)null,
                    isPreviewTruncated = false,
                    preview = (object?)null
                });
            }

            try
            {
                using var document = JsonDocument.Parse(execution.ResponseJson);
                var preview = BuildToolPreview(document.RootElement);
                var previewItemCount = TryResolvePreviewItemCount(preview.Value);
                int? omittedRowCount = execution.RowCount.HasValue && previewItemCount.HasValue
                    ? Math.Max(execution.RowCount.Value - previewItemCount.Value, 0)
                    : null;
                var previewType = ResolvePreviewType(document.RootElement.ValueKind);

                return JsonSerializer.Serialize(new
                {
                    success = true,
                    toolName = execution.ToolName,
                    rowCount = execution.RowCount,
                    previewType,
                    previewRowCount = previewItemCount,
                    omittedRowCount,
                    isPreviewTruncated = preview.IsTruncated,
                    preview = preview.Value
                });
            }
            catch (JsonException)
            {
                var isPreviewTruncated = execution.ResponseJson.Length > MaxToolPreviewStringLengthForModel;
                var fallbackText = isPreviewTruncated
                    ? execution.ResponseJson[..MaxToolPreviewStringLengthForModel] + "..."
                    : execution.ResponseJson;

                return JsonSerializer.Serialize(new
                {
                    success = true,
                    toolName = execution.ToolName,
                    rowCount = execution.RowCount,
                    previewType = "text",
                    previewRowCount = (int?)null,
                    omittedRowCount = (int?)null,
                    isPreviewTruncated,
                    previewText = fallbackText
                });
            }
        }

        return JsonSerializer.Serialize(new
        {
            success = false,
            toolName = execution.ToolName,
            error = execution.Error ?? "Tool execution failed."
        });
    }

    private static int? TryResolvePreviewItemCount(object? previewValue)
        => previewValue is List<object?> list ? list.Count : null;

    private static string ResolvePreviewType(JsonValueKind valueKind)
    {
        return valueKind switch
        {
            JsonValueKind.Array => "array",
            JsonValueKind.Object => "object",
            JsonValueKind.String => "string",
            JsonValueKind.Number => "number",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            JsonValueKind.Null => "null",
            _ => "unknown"
        };
    }

    private static (object? Value, bool IsTruncated) BuildToolPreview(JsonElement element)
    {
        var isTruncated = false;
        var value = BuildToolPreviewValue(element, depth: 0, ref isTruncated);
        return (value, isTruncated);
    }

    private static object? BuildToolPreviewValue(JsonElement element, int depth, ref bool isTruncated)
    {
        if (depth >= MaxToolPreviewDepthForModel)
        {
            isTruncated = true;
            return element.ValueKind switch
            {
                JsonValueKind.Array => $"Array({element.GetArrayLength()} items)",
                JsonValueKind.Object => "Object(truncated)",
                _ => ReadScalarPreview(element, ref isTruncated)
            };
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var dictionary = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                var propertyCount = 0;

                foreach (var property in element.EnumerateObject())
                {
                    if (propertyCount >= MaxToolPreviewPropertiesForModel)
                    {
                        isTruncated = true;
                        break;
                    }

                    dictionary[property.Name] = BuildToolPreviewValue(property.Value, depth + 1, ref isTruncated);
                    propertyCount++;
                }

                return dictionary;
            }

            case JsonValueKind.Array:
            {
                var list = new List<object?>();
                var itemLimit = depth == 0 ? MaxToolPreviewRowsForModel : MaxToolPreviewNestedArrayItemsForModel;
                var index = 0;

                foreach (var item in element.EnumerateArray())
                {
                    if (index >= itemLimit)
                    {
                        isTruncated = true;
                        break;
                    }

                    list.Add(BuildToolPreviewValue(item, depth + 1, ref isTruncated));
                    index++;
                }

                return list;
            }

            default:
                return ReadScalarPreview(element, ref isTruncated);
        }
    }

    private static object? ReadScalarPreview(JsonElement element, ref bool isTruncated)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => TruncateToolPreviewString(element.GetString(), ref isTruncated),
            JsonValueKind.Number when element.TryGetInt64(out var intValue) => intValue,
            JsonValueKind.Number when element.TryGetDecimal(out var decimalValue) => decimalValue,
            JsonValueKind.Number when element.TryGetDouble(out var doubleValue) => doubleValue,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };
    }

    private static string? TruncateToolPreviewString(string? value, ref bool isTruncated)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= MaxToolPreviewStringLengthForModel)
            return value;

        isTruncated = true;
        return value[..MaxToolPreviewStringLengthForModel] + "...";
    }

    private static List<AiChatContentBlock> BuildResponseBlocks(string? finalResponse, List<NebimToolExecutionResponse> toolExecutions, bool includeStructuredBlocks)
    {
        var blocks = new List<AiChatContentBlock>();
        var order = 1;

        if (!string.IsNullOrWhiteSpace(finalResponse))
        {
            blocks.Add(new AiChatContentBlock(
                Type: "text",
                Title: "Özet",
                Order: order++,
                Text: finalResponse));
        }

        if (includeStructuredBlocks)
        {
            foreach (var execution in toolExecutions)
                AppendStructuredBlocks(blocks, execution, ref order);
        }

        return blocks;
    }

    private static bool ShouldIncludeStructuredBlocks(string? userMessage)
    {
        if (string.IsNullOrWhiteSpace(userMessage))
            return false;

        var normalized = userMessage.ToLowerInvariant();

        return normalized.Contains("tablo", StringComparison.Ordinal)
            || normalized.Contains("excel", StringComparison.Ordinal)
            || normalized.Contains("xlsx", StringComparison.Ordinal)
            || normalized.Contains("csv", StringComparison.Ordinal)
            || normalized.Contains("json", StringComparison.Ordinal)
            || normalized.Contains("ham veri", StringComparison.Ordinal)
            || normalized.Contains("detay tablo", StringComparison.Ordinal);
    }

    private static List<NebimToolExecutionResponse> SelectRenderToolExecutions(List<NebimToolExecutionResponse> toolExecutions)
    {
        var lastSuccessfulExecution = toolExecutions
            .LastOrDefault(execution => execution.Success && !string.IsNullOrWhiteSpace(execution.ResponseJson));

        return lastSuccessfulExecution is null ? [] : [lastSuccessfulExecution];
    }

    private static void AppendStructuredBlocks(List<AiChatContentBlock> blocks, NebimToolExecutionResponse execution, ref int order)
    {
        if (!execution.Success || string.IsNullOrWhiteSpace(execution.ResponseJson))
            return;

        try
        {
            using var document = JsonDocument.Parse(execution.ResponseJson);

            var table = TryBuildTableData(document.RootElement, execution.RowCount, MaxRenderPayloadTableRows);
            if (table is not null)
            {
                blocks.Add(new AiChatContentBlock(
                    Type: "table",
                    Title: execution.ToolName,
                    Order: order++,
                    Table: table));
            }

            var images = ExtractImages(document.RootElement);
            if (images.Count > 0)
            {
                blocks.Add(new AiChatContentBlock(
                    Type: images.Count == 1 ? "image" : "imageGallery",
                    Title: execution.ToolName,
                    Order: order++,
                    Images: images));
            }
        }
        catch (JsonException)
        {
        }
    }

    private static AiChatTableData? TryBuildTableData(JsonElement rootElement, int? rowCount, int maxRows)
    {
        if (TryResolveTableSource(rootElement, out var arrayElement))
            return BuildTableFromArray(arrayElement, rowCount, maxRows);

        return null;
    }

    private static bool TryResolveTableSource(JsonElement rootElement, out JsonElement arrayElement)
    {
        if (rootElement.ValueKind == JsonValueKind.Array)
        {
            arrayElement = rootElement;
            return true;
        }

        if (rootElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var propertyName in PreferredCollectionPropertyNames)
            {
                if (TryGetPropertyIgnoreCase(rootElement, propertyName, out var matchingProperty) && matchingProperty.ValueKind == JsonValueKind.Array)
                {
                    arrayElement = matchingProperty;
                    return true;
                }
            }

            var arrayProperties = rootElement
                .EnumerateObject()
                .Where(property => property.Value.ValueKind == JsonValueKind.Array)
                .ToList();

            if (arrayProperties.Count == 1)
            {
                arrayElement = arrayProperties[0].Value;
                return true;
            }
        }

        arrayElement = default;
        return false;
    }

    private static AiChatTableData? BuildTableFromArray(JsonElement arrayElement, int? rowCount, int maxRows)
    {
        var items = arrayElement.EnumerateArray().Take(maxRows).ToList();
        if (items.Count == 0)
            return null;

        var totalRowCount = rowCount ?? arrayElement.GetArrayLength();
        var isTruncated = totalRowCount > items.Count;

        if (items.All(item => item.ValueKind == JsonValueKind.Object))
        {
            var columns = new List<string>();
            var knownColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                foreach (var property in item.EnumerateObject())
                {
                    if (knownColumns.Add(property.Name))
                        columns.Add(property.Name);
                }
            }

            var rows = items
                .Select(item => columns.ToDictionary(
                    column => column,
                    column => TryGetPropertyIgnoreCase(item, column, out var value) ? FormatCellValue(value) : null,
                    StringComparer.OrdinalIgnoreCase))
                .ToList();

            return new AiChatTableData(columns, rows, totalRowCount, isTruncated);
        }

        var scalarRows = items
            .Select(item => new Dictionary<string, string?>
            {
                ["Value"] = FormatCellValue(item)
            })
            .ToList();

        return new AiChatTableData(["Value"], scalarRows, totalRowCount, isTruncated);
    }

    private static string? FormatCellValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.False => bool.FalseString,
            JsonValueKind.True => bool.TrueString,
            JsonValueKind.Number => value.GetRawText(),
            _ => value.GetRawText()
        };
    }

    private static List<AiChatImageData> ExtractImages(JsonElement rootElement)
    {
        var images = new List<AiChatImageData>();
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectImages(rootElement, images, seenUrls, null);
        return images;
    }

    private static void CollectImages(JsonElement element, List<AiChatImageData> images, HashSet<string> seenUrls, string? inheritedCaption)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var caption = TryResolveCaption(element) ?? inheritedCaption;

                foreach (var property in element.EnumerateObject())
                {
                    if (IsImageProperty(property.Name))
                    {
                        AddImagesFromValue(property.Value, caption, images, seenUrls);
                        continue;
                    }

                    if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                        CollectImages(property.Value, images, seenUrls, caption);
                }

                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectImages(item, images, seenUrls, inheritedCaption);

                break;
        }
    }

    private static void AddImagesFromValue(JsonElement value, string? caption, List<AiChatImageData> images, HashSet<string> seenUrls)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            var url = value.GetString();
            if (IsAbsoluteUrl(url) && seenUrls.Add(url!))
                images.Add(new AiChatImageData(url!, caption, caption));

            return;
        }

        if (value.ValueKind != JsonValueKind.Array)
            return;

        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
                continue;

            var url = item.GetString();
            if (IsAbsoluteUrl(url) && seenUrls.Add(url!))
                images.Add(new AiChatImageData(url!, caption, caption));
        }
    }

    private static string? TryResolveCaption(JsonElement element)
    {
        foreach (var propertyName in CaptionPropertyNames)
        {
            if (TryGetPropertyIgnoreCase(element, propertyName, out var propertyValue) && propertyValue.ValueKind == JsonValueKind.String)
                return propertyValue.GetString();
        }

        return null;
    }

    private static bool IsImageProperty(string propertyName)
    {
        return ImagePropertyNames.Contains(propertyName);
    }

    private static bool IsAbsoluteUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement propertyValue)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
            {
                propertyValue = property.Value;
                return true;
            }
        }

        propertyValue = default;
        return false;
    }

    private static string ResolveResponseType(List<AiChatContentBlock> blocks, bool hasExcel)
    {
        if (hasExcel)
            return blocks.Any(block => block.Type.Equals("image", StringComparison.OrdinalIgnoreCase) || block.Type.Equals("imageGallery", StringComparison.OrdinalIgnoreCase))
                ? "mixed"
                : "excel";

        var structuredTypes = blocks
            .Where(block => !block.Type.Equals("text", StringComparison.OrdinalIgnoreCase))
            .Select(block => block.Type)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return structuredTypes.Count switch
        {
            0 => "text",
            1 => structuredTypes[0],
            _ => "mixed"
        };
    }

    private static AiChatImageData? FindPrimaryImage(List<AiChatContentBlock> blocks)
    {
        return blocks
            .Where(block => block.Images is { Count: > 0 })
            .SelectMany(block => block.Images!)
            .FirstOrDefault();
    }

    private static List<AiChatToolPayload> BuildToolPayloads(List<NebimToolExecutionResponse> toolExecutions)
    {
        return toolExecutions
            .Select(execution => new AiChatToolPayload(
                execution.Success,
                execution.ToolName,
                execution.QueryKey,
                execution.RouteType,
                execution.ResponseJson,
                execution.RowCount,
                execution.DurationMs,
                execution.Error))
            .ToList();
    }

    private static string SerializeRenderPayload(AiChatRenderPayload payload)
    {
        return JsonSerializer.Serialize(payload);
    }

    private async Task<string?> TryCreateExcelExportAsync(List<NebimToolExecutionResponse> toolExecutions, Guid companyId, Guid conversationId)
    {
        var excelSheets = BuildExcelSheets(toolExecutions);
        if (excelSheets.Count == 0)
            return null;

        var webRootPath = _webHostEnvironment.WebRootPath ?? Path.Combine(_webHostEnvironment.ContentRootPath, "wwwroot");
        var exportDirectory = Path.Combine(webRootPath, "public", "exports", companyId.ToString("N"), conversationId.ToString("N"));
        Directory.CreateDirectory(exportDirectory);

        var fileName = $"nebim-export-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}.xlsx";
        var filePath = Path.Combine(exportDirectory, fileName);

        using var workbook = new XLWorkbook();

        foreach (var sheet in excelSheets)
        {
            var worksheet = workbook.Worksheets.Add(sheet.Name);

            for (var columnIndex = 0; columnIndex < sheet.Columns.Count; columnIndex++)
            {
                var cell = worksheet.Cell(1, columnIndex + 1);
                cell.Value = sheet.Columns[columnIndex];
                cell.Style.Font.Bold = true;
            }

            for (var rowIndex = 0; rowIndex < sheet.Rows.Count; rowIndex++)
            {
                var row = sheet.Rows[rowIndex];

                for (var columnIndex = 0; columnIndex < sheet.Columns.Count; columnIndex++)
                {
                    var columnName = sheet.Columns[columnIndex];
                    row.TryGetValue(columnName, out var cellValue);
                    worksheet.Cell(rowIndex + 2, columnIndex + 1).Value = cellValue ?? string.Empty;
                }
            }

            worksheet.Columns().AdjustToContents();
        }

        await Task.Run(() => workbook.SaveAs(filePath));

        return BuildExcelDownloadUrl(companyId, conversationId, fileName);
    }

    private string BuildExcelDownloadUrl(Guid companyId, Guid conversationId, string fileName)
    {
        var relativeUrl = $"/public/exports/{companyId:N}/{conversationId:N}/{Uri.EscapeDataString(fileName)}";
        var request = _httpContextAccessor.HttpContext?.Request;

        if (request is null || !request.Host.HasValue)
            return relativeUrl;

        return $"{request.Scheme}://{request.Host}{relativeUrl}";
    }

    private static List<ExcelSheetData> BuildExcelSheets(List<NebimToolExecutionResponse> toolExecutions)
    {
        var sheets = new List<ExcelSheetData>();
        var usedSheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var execution in toolExecutions.Where(execution => execution.Success && !string.IsNullOrWhiteSpace(execution.ResponseJson)))
        {
            try
            {
                using var document = JsonDocument.Parse(execution.ResponseJson);
                var table = TryBuildTableData(document.RootElement, execution.RowCount, MaxTableRows);
                if (table is null || table.Columns.Count == 0 || table.Rows.Count == 0)
                    continue;

                sheets.Add(new ExcelSheetData(
                    BuildUniqueWorksheetName(execution.ToolName, usedSheetNames),
                    table.Columns,
                    table.Rows));
            }
            catch (JsonException)
            {
            }
        }

        return sheets;
    }

    /// <summary>
    /// Ayn\u0131 tool birden fazla kez \u00e7al\u0131\u015ft\u0131\u011f\u0131nda Excel sayfa adlar\u0131n\u0131n \u00e7ak\u0131\u015fmas\u0131n\u0131 engeller.
    /// </summary>
    private static string BuildUniqueWorksheetName(string? toolName, HashSet<string> usedSheetNames)
    {
        const int maxSheetNameLength = 31;
        var baseName = SanitizeWorksheetName(toolName);

        if (usedSheetNames.Add(baseName))
            return baseName;

        for (var suffix = 2; ; suffix++)
        {
            var suffixText = $"_{suffix}";
            var trimmedBase = baseName.Length + suffixText.Length <= maxSheetNameLength
                ? baseName
                : baseName[..(maxSheetNameLength - suffixText.Length)];

            var candidate = trimmedBase + suffixText;
            if (usedSheetNames.Add(candidate))
                return candidate;
        }
    }

    private static string SanitizeWorksheetName(string? value)
    {
        var raw = string.IsNullOrWhiteSpace(value) ? "Sheet1" : value.Trim();
        var invalidChars = Path.GetInvalidFileNameChars().Concat(['[', ']', '*', '?', '/', '\\']).ToHashSet();
        var cleanedChars = raw.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray();
        var cleaned = new string(cleanedChars);
        return cleaned.Length <= 31 ? cleaned : cleaned[..31];
    }

    private static string? AppendMissingToolGuidance(string? instructions, NebimToolSelectionResponse toolSelection, IReadOnlyDictionary<string, string>? instructionGuidanceMap = null)
    {
        if (toolSelection.HasToolMatch)
            return instructions;

        const string defaultMissingToolGuidance = "If the user requests Nebim data but no suitable Nebim tool exists, clearly explain that this query is not yet defined in the system. Do not invent data or tool results.";
        var missingToolGuidance = TryResolveInstructionGuidance(instructionGuidanceMap, MissingToolGuidanceProp) ?? defaultMissingToolGuidance;

        return string.IsNullOrWhiteSpace(instructions)
            ? missingToolGuidance
            : $"{instructions}\n\n{missingToolGuidance}";
    }

    private static string AppendToolResultCompressionGuidance(string? instructions, IReadOnlyDictionary<string, string>? instructionGuidanceMap = null)
    {
        const string defaultCompressionGuidance = "Tool outputs can be truncated for model input safety. When a tool response contains rowCount, previewRowCount or omittedRowCount metadata, clearly state that only a preview is shown. If previewType is array, rely on structured table or Excel export for the full dataset; if previewType is object/scalar/text, summarize the single payload directly instead of forcing list/table wording.";
        var compressionGuidance = TryResolveInstructionGuidance(instructionGuidanceMap, ToolResultCompressionGuidanceProp) ?? defaultCompressionGuidance;

        return string.IsNullOrWhiteSpace(instructions)
            ? compressionGuidance
            : $"{instructions}\n\n{compressionGuidance}";
    }

    private static string AppendTurkishSummaryGuidance(string? instructions, IReadOnlyDictionary<string, string>? instructionGuidanceMap = null)
    {
        const string defaultTurkishSummaryGuidance = "Respond in English (en-US). The top summary text must always be English. Keep tool names/keys unchanged, and keep all explanatory narrative in English.";
        var turkishSummaryGuidance = TryResolveInstructionGuidance(instructionGuidanceMap, TurkishSummaryGuidanceProp) ?? defaultTurkishSummaryGuidance;

        return string.IsNullOrWhiteSpace(instructions)
            ? turkishSummaryGuidance
            : $"{instructions}\n\n{turkishSummaryGuidance}";
    }

    private static string AppendInvoicePdfWorkflowGuidance(string? instructions, IReadOnlyDictionary<string, string>? instructionGuidanceMap = null)
    {
        const string defaultInvoicePdfWorkflowGuidance = "If the user asks for an invoice PDF/e-document, continue calling relevant tools until the request is fully resolved. If an intermediate tool returns invoice numbers, do not stop at listing invoices; call the invoice-detail tool with that invoice number to retrieve PDF/e-document fields when available.";
        var invoicePdfWorkflowGuidance = TryResolveInstructionGuidance(instructionGuidanceMap, InvoicePdfWorkflowGuidanceProp) ?? defaultInvoicePdfWorkflowGuidance;

        return string.IsNullOrWhiteSpace(instructions)
            ? invoicePdfWorkflowGuidance
            : $"{instructions}\n\n{invoicePdfWorkflowGuidance}";
    }

    private static bool ShouldSaveMissingToolRequest(string message, NebimToolSelectionResponse toolSelection)
    {
        if (toolSelection.HasToolMatch)
            return false;

        return IsPotentialNebimDataRequest(message);
    }

    private async Task SaveMissingToolRequestAsync(AiChatRequest request, Guid assistantId, Guid userMessageId, NebimToolSelectionResponse toolSelection)
    {
        var now = DateTime.Now;
        var entity = new NebimMissingToolRequest
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            ConversationId = request.ConversationId,
            UserMessageId = userMessageId,
            UserId = request.UserId,
            AssistantId = assistantId,
            RequestText = request.Message.Trim(),
            MatchedCategoryNamesJson = SerializeList(toolSelection.MatchedCategoryNames),
            CandidateToolNamesJson = SerializeList(toolSelection.CandidateToolNames),
            ReasonCode = toolSelection.HasCategoryMatch ? "NoMatchingToolInMatchedCategories" : "NoMatchingCategory",
            IsResolved = false,
            CreatedDate = now,
            UpdatedDate = now
        };

        await _nebimMissingToolRequestRepository.AddAsync(entity);
        await _nebimMissingToolRequestRepository.SaveChangesAsync();
    }

    private static string? AppendInnerProcessCodeResolutionGuidance(string? instructions, IReadOnlyDictionary<string, string>? instructionGuidanceMap = null)
    {
        const string defaultInnerProcessCodeResolutionGuidance = "For queries that require InnerProcessCode (such as warehouse transfer scenarios), validate the code before calling get_inner_list_by_innerprocesscode_startdate_enddate. First inspect related transaction lines with get_inner_process_lines for the relevant period; if needed, verify code-description mapping with list_all_inner_process_description. Continue only with a verified InnerProcessCode. If it cannot be verified, do not invent data and ask the user for the exact code.";
        var innerProcessCodeResolutionGuidance = TryResolveInstructionGuidance(instructionGuidanceMap, InnerProcessCodeResolutionGuidanceProp) ?? defaultInnerProcessCodeResolutionGuidance;

        return string.IsNullOrWhiteSpace(instructions)
            ? innerProcessCodeResolutionGuidance
            : $"{instructions}\n\n{innerProcessCodeResolutionGuidance}";
    }

    private static string? TryResolveInstructionGuidance(IReadOnlyDictionary<string, string>? instructionGuidanceMap, string prop)
    {
        if (instructionGuidanceMap is null)
            return null;

        return instructionGuidanceMap.TryGetValue(prop, out var value)
            ? value
            : null;
    }

    private static bool IsPotentialNebimDataRequest(string message)
    {
        var normalizedMessage = NormalizeText(message);
        if (string.IsNullOrWhiteSpace(normalizedMessage))
            return false;

        var tokens = normalizedMessage
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        if (tokens.Count == 0)
            return false;

        if (tokens.Count <= 3 && tokens.All(GreetingTokens.Contains))
            return false;

        if (message.Contains('?') && tokens.Count >= 3)
            return true;

        if (tokens.Any(token => token.Any(char.IsDigit)))
            return true;

        return tokens.Any(DataRequestKeywords.Contains);
    }

    private static string? SerializeList(List<string> values)
    {
        return values.Count == 0 ? null : JsonSerializer.Serialize(values);
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var chars = value
            .Trim()
            .ToLowerInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ')
            .ToArray();

        return new string(chars);
    }

    private sealed record ExcelSheetData(
        string Name,
        List<string> Columns,
        List<Dictionary<string, string?>> Rows);

    private static readonly HashSet<string> GreetingTokens =
    [
        "merhaba",
        "selam",
        "günaydın",
        "gunaydin",
        "iyi",
        "aksamlar",
        "teşekkürler",
        "tesekkurler",
        "tamam"
    ];

    private static readonly HashSet<string> DataRequestKeywords =
    [
        "ara",
        "bak",
        "bakiye",
        "belge",
        "bul",
        "cari",
        "durum",
        "fatura",
        "getir",
        "göster",
        "goster",
        "hareket",
        "hesap",
        "irsaliye",
        "kaç",
        "kac",
        "liste",
        "listele",
        "müşteri",
        "musteri",
        "ödeme",
        "odeme",
        "rapor",
        "satış",
        "satis",
        "sevkiyat",
        "sipariş",
        "siparis",
        "sorgu",
        "stok",
        "tahsilat",
        "ürün",
        "urun"
    ];

    private static readonly HashSet<string> PreferredCollectionPropertyNames =
    [
        "items",
        "data",
        "rows",
        "results",
        "products",
        "records",
        "list"
    ];

    private static readonly HashSet<string> ImagePropertyNames =
    [
        "image",
        "images",
        "imageurl",
        "image_url",
        "additionalimages",
        "thumbnail",
        "thumbnailurl",
        "thumbnail_url",
        "photo",
        "photourl",
        "picture",
        "pictureurl"
    ];

    private static readonly HashSet<string> CaptionPropertyNames =
    [
        "name",
        "title",
        "productname",
        "product_name",
        "description",
        "itemcode",
        "productcode"
    ];
}
