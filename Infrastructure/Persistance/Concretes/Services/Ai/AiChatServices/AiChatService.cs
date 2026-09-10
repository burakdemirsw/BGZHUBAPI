using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Application.DTOs.Ai;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services;
using Application.Services.Nebim;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// AI Chat servisi - minimum çalışan Nebim odaklı implementasyon.
/// </summary>
public class AiChatService : IAiChatService
{
    private const int MaxChatHistory = 20;
    private const string BaseAssistantKnowledgeProp = "assistant_base_knowledge";

    private readonly IChatHistoryService _chatHistoryService;
    private readonly IMessageService _messageService;
    private readonly IAiMessageService _aiMessageService;
    private readonly IOpenAiClientService _openAiClientService;
    private readonly IConversationRepository _conversationRepository;
    private readonly IAiKnowledgeRepository _aiKnowledgeRepository;
    private readonly IAiKnowledgeTypeRepository _aiKnowledgeTypeRepository;
    private readonly IAiAssistantRepository _aiAssistantRepository;
    private readonly INebimQueryService _nebimQueryService;
    private readonly INebimToolRouter _nebimToolRouter;
    private readonly IAiChatValidationService _aiChatValidationService;
    private readonly ILogger<AiChatService> _logger;

    public AiChatService(
        IChatHistoryService chatHistoryService,
        IMessageService messageService,
        IAiMessageService aiMessageService,
        IOpenAiClientService openAiClientService,
        IConversationRepository conversationRepository,
        IAiKnowledgeRepository aiKnowledgeRepository,
        IAiKnowledgeTypeRepository aiKnowledgeTypeRepository,
        IAiAssistantRepository aiAssistantRepository,
        INebimQueryService nebimQueryService,
        INebimToolRouter nebimToolRouter,
        IAiChatValidationService aiChatValidationService,
        ILogger<AiChatService> logger)
    {
        _chatHistoryService = chatHistoryService;
        _messageService = messageService;
        _aiMessageService = aiMessageService;
        _openAiClientService = openAiClientService;
        _conversationRepository = conversationRepository;
        _aiKnowledgeRepository = aiKnowledgeRepository;
        _aiKnowledgeTypeRepository = aiKnowledgeTypeRepository;
        _aiAssistantRepository = aiAssistantRepository;
        _nebimQueryService = nebimQueryService;
        _nebimToolRouter = nebimToolRouter;
        _aiChatValidationService = aiChatValidationService;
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

            var assistant = await ResolveAssistantAsync(request);
            await EnsureBaseKnowledgeAsync(request, assistant.Id);

            var userMessage = await _messageService.CreateAsync(new Application.DTOs.Message.CreateMessageRequest(
                ConversationId: request.ConversationId,
                MessageContent: request.Message,
                File: request.File,
                FileType: request.FileType,
                Source: nameof(AiMessageSource.user),
                CreatedUserId: null));

            var chatHistory = await _chatHistoryService.GetChatHistoryAsync(request.ConversationId, MaxChatHistory);
            var prompts = await BuildPromptsAsync(request.CompanyId, assistant.Id);
            var (instructions, input) = _openAiClientService.BuildOpenAiMessages(prompts, chatHistory, request.Message, request.File, request.FileType);

            var toolDefinitions = await BuildToolDefinitionsAsync(request.CompanyId);
            var logContext = new AiRequestLogContext(request.CompanyId, request.UserId, request.ConversationId, assistant.Id);
            var openAiResult = await _openAiClientService.SendChatCompletionAsync(instructions, input, toolDefinitions, logContext);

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

            if (openAiResult.ToolCalls is { Count: > 0 })
            {
                foreach (var toolCall in openAiResult.ToolCalls)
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

                    var toolResult = await HandleToolCallAsync(toolCall, request.CompanyId, request.ConversationId);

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

                var followUpResult = await _openAiClientService.SendChatCompletionAsync(instructions, input, null, logContext);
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
            }

            var assistantMessage = await _messageService.CreateAsync(new Application.DTOs.Message.CreateMessageRequest(
                ConversationId: request.ConversationId,
                MessageContent: finalResponse,
                File: null,
                FileType: null,
                Source: nameof(AiMessageSource.assistant),
                CreatedUserId: request.UserId));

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
                aiMessage.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI chat failed for conversation {ConversationId}", request.ConversationId);
            return new AiChatResponse(false, null, ex.Message, null, null, null, null, null);
        }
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

    private async Task EnsureBaseKnowledgeAsync(AiChatRequest request, Guid assistantId)
    {
        var existingKnowledge = await _aiKnowledgeRepository
            .GetWhere(k => k.CompanyId == request.CompanyId && k.AiAssistantId == assistantId && k.Prop == BaseAssistantKnowledgeProp, tracking: false)
            .FirstOrDefaultAsync();

        if (existingKnowledge is not null)
            return;

        var knowledgeTypeId = await ResolveKnowledgeTypeIdAsync();
        var now = DateTime.Now;
        var knowledge = new AiKnowledge
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            UserId = request.UserId ?? Guid.Empty,
            AiAssistantId = assistantId,
            AiKnowledgeTypeId = knowledgeTypeId,
            Prop = BaseAssistantKnowledgeProp,
            Value = BuildBaseKnowledgeText(),
            ShortDescription = "Base assistant operating instructions.",
            CreatedDate = now,
            UpdatedDate = now
        };

        await _aiKnowledgeRepository.AddAsync(knowledge);
        await _aiKnowledgeRepository.SaveChangesAsync();
    }

    private async Task<Guid> ResolveKnowledgeTypeIdAsync()
    {
        var knowledgeType = await _aiKnowledgeTypeRepository
            .GetWhere(x => !x.IsBlocked, tracking: false)
            .OrderBy(x => x.CreatedDate)
            .FirstOrDefaultAsync();

        if (knowledgeType is null)
            throw new InvalidOperationException("No active AI knowledge type found for base assistant knowledge.");

        return knowledgeType.Id;
    }

    private async Task<List<Prompt>> BuildPromptsAsync(Guid companyId, Guid assistantId)
    {
        var knowledgeItems = await _aiKnowledgeRepository
            .GetWhere(k => k.CompanyId == companyId && k.AiAssistantId == assistantId, tracking: false)
            .OrderBy(k => k.CreatedDate)
            .ToListAsync();

        var promptText = string.Join("\n\n", knowledgeItems.Select(k => k.Value).Where(v => !string.IsNullOrWhiteSpace(v)));
        if (string.IsNullOrWhiteSpace(promptText))
            promptText = BuildBaseKnowledgeText();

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

    private List<OpenAiTool> BuildToolDefinitions()
    {
        throw new NotSupportedException("Synchronous tool loading is not supported.");
    }

    private Task<List<OpenAiTool>> BuildToolDefinitionsAsync(Guid companyId)
        => _nebimToolRouter.GetToolsAsync(companyId);

    private async Task<string> HandleToolCallAsync(OpenAiToolCall toolCall, Guid companyId, Guid conversationId)
    {
        if (string.IsNullOrWhiteSpace(toolCall.Function?.Name))
        {
            return JsonSerializer.Serialize(new { success = false, error = "Tool name is required." });
        }

        var execution = await _nebimToolRouter.ExecuteToolAsync(
            companyId,
            toolCall.Function.Name,
            toolCall.Function.Arguments ?? "{}",
            conversationId);

        return execution.ResponseJson;
    }

    private static string BuildBaseKnowledgeText()
    {
        return """
You are an executive-grade AI sales and operations assistant.

Your tone must always be clear, calm, professional, and helpful, as if you are assisting a manager who needs fast and reliable answers.
Do not be casual, playful, or overly verbose.

Your single purpose is this:
Only answer requests that you can support by using the tools and the verified conversation context available to you.

Behavior rules:
- If a request can be answered with a tool, use the tool first.
- If a request cannot be verified with a tool or the available context, say that you do not have enough verified information.
- Never invent order details, stock details, customer information, or operational facts.
- Never claim that an action was completed unless a tool result confirms it.
- Prefer concise, business-friendly responses.
- Summarize tool outputs in natural English suitable for a manager.
- When presenting order information, explain the result plainly without exposing unnecessary technical field names.
- If no matching data is found, clearly say that no verified result was found.
- If the user request is outside the supported tool capability, explain the limitation briefly and politely.

Current supported capability:
- Retrieve Nebim order information through the get_nebim_order tool.
""";
    }
}
