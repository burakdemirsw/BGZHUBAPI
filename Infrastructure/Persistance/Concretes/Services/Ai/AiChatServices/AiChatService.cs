using Application.DTOs.Ai;
using Application.DTOs.Nebim;
using Application.Services.Nebim;
using Application.DTOs.ConversationNote;
using Application.DTOs.CustomerAddress;
using Application.DTOs.CustomerContact;
using Application.DTOs.CustomerDescription;
using Application.DTOs.IntegrationCustomer;
using Application.DTOs.Message;
using Application.DTOs.Trendyol;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using ExternalServices.Ticimax.Customer;
using ExternalServices.Ticimax.Order;
using ExternalServices.Ticimax.Product;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Persistance.Concretes.Services.Ai.AiChatServices
{
    /// <summary>
    /// AI Chat servisi - OpenAI entegrasyonu ile müşteri mesajlarına yanıt üretir.
    /// </summary>
    public class AiChatService : IAiChatService
    {
        private readonly IPromptRepository _promptRepository;
        private readonly IChatHistoryService _chatHistoryService;
        private readonly IMessageService _messageService;
        private readonly IMessageRepository _messageRepository;
        private readonly IAiMessageService _aiMessageService;
        private readonly IProductRepository _productRepository;
        private readonly IEmbeddingService _embeddingService;
        private readonly IVectorSearchService _vectorSearchService;
        private readonly IOpenAiClientService _openAiClientService;
        private readonly ILogger<AiChatService> _logger;
        private readonly ICustomerAddressService _customerAddressService;
        private readonly IOrderService _orderService;
        private readonly IOrderItemService _orderItemService;
        private readonly ITicimaxCustomerService _ticimaxCustomerService;
        private readonly ITicimaxOrderService _ticimaxOrderService;
        private readonly IIntegrationUserRepository _integrationUserRepository;
        private readonly IIntegrationCustomerService _integrationCustomerService;
        private readonly ICustomerAddressRepository _customerAddressRepository;
        private readonly ICustomerRepository _customerRepository;
        private readonly ICustomerContactRepository _customerContactRepository;
        private readonly IConversationNoteService _conversationNoteService;
        private readonly ICustomerDescriptionService _customerDescriptionService;
        private readonly ICityRepository _cityRepository;
        private readonly IDistrictRepository _districtRepository;
        private readonly ICustomerContactService _customerContactService;
        private readonly IConversationRepository _conversationRepository;
        private readonly IAiChatValidationService _aiChatValidationService;
        private readonly ILocationCacheService _locationCacheService;
        private readonly ITicimaxProductService _ticimaxProductService;
        private readonly IPromptAiAssistantRepository _promptAiAssistantRepository;
        private readonly IAiKnowledgeRepository _aiKnowledgeRepository;
        private readonly ISubscriptionRepository _subscriptionRepository;
        private readonly ITrendyolService _trendyolService;
        private readonly INebimQueryService _nebimQueryService;

        private const int MaxChatHistory = 100000;
        private const int MaxToolCalls = 5;

        // Fixed GUIDs
        private static readonly Guid PaymentTypeHavaleEft = Guid.Parse("03FDFE28-5335-4EE1-98B8-58BC2F7A5A63");
        private static readonly Guid PaymentTypeKapidaOdeme = Guid.Parse("6FB83FF4-C942-4A6F-8F8A-E64BD504C0DC");
        private static readonly Guid OrderStatusSiparisAlindi = Guid.Parse("239633B5-2C8D-438F-8D33-25FEB4968B50");
        private static readonly Guid AddressTypeTeslimat = Guid.Parse("1E825A65-67FA-4AED-9474-F8333E250850");
        private static readonly Guid CountryTurkiye = Guid.Parse("D7703954-E0CC-43DF-8C1F-6C22278F6708");
        private static readonly Guid ContactTypeTelefon = Guid.Parse("127E2013-772B-4D94-AB26-337E3B263B48");
        private static readonly Guid ContactTypeEposta = Guid.Parse("C2DCA9A4-F60D-4BE5-89C5-6DEBF4202389");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public AiChatService(
            IPromptRepository promptRepository,
            IChatHistoryService chatHistoryService,
            IMessageService messageService,
            IMessageRepository messageRepository,
            IAiMessageService aiMessageService,
            IProductRepository productRepository,
            IEmbeddingService embeddingService,
            IVectorSearchService vectorSearchService,
            IOpenAiClientService openAiClientService,
            ILogger<AiChatService> logger,
            ICustomerAddressService customerAddressService,
            IOrderService orderService,
            IOrderItemService orderItemService,
            ITicimaxCustomerService ticimaxCustomerService,
            ITicimaxOrderService ticimaxOrderService,
            IIntegrationUserRepository integrationUserRepository,
            IIntegrationCustomerService integrationCustomerService,
            ICustomerAddressRepository customerAddressRepository,
            ICustomerRepository customerRepository,
            ICustomerContactRepository customerContactRepository,
            IConversationNoteService conversationNoteService,
            ICustomerDescriptionService customerDescriptionService,
            ICityRepository cityRepository,
            IDistrictRepository districtRepository,
            ICustomerContactService customerContactService,
            IConversationRepository conversationRepository,
            IAiChatValidationService aiChatValidationService,
            ILocationCacheService locationCacheService,
            ITicimaxProductService ticimaxProductService,
            IPromptAiAssistantRepository promptAiAssistantRepository,
            IAiKnowledgeRepository aiKnowledgeRepository,
            ISubscriptionRepository subscriptionRepository,
            ITrendyolService trendyolService,
            INebimQueryService nebimQueryService
            )
        {
            _promptRepository = promptRepository;
            _chatHistoryService = chatHistoryService;
            _messageService = messageService;
            _messageRepository = messageRepository;
            _aiMessageService = aiMessageService;
            _productRepository = productRepository;
            _embeddingService = embeddingService;
            _vectorSearchService = vectorSearchService;
            _openAiClientService = openAiClientService;
            _logger = logger;
            _customerAddressService = customerAddressService;
            _orderService = orderService;
            _orderItemService = orderItemService;
            _ticimaxCustomerService = ticimaxCustomerService;
            _ticimaxOrderService = ticimaxOrderService;
            _integrationUserRepository = integrationUserRepository;
            _integrationCustomerService = integrationCustomerService;
            _customerAddressRepository = customerAddressRepository;
            _customerRepository = customerRepository;
            _customerContactRepository = customerContactRepository;
            _conversationNoteService = conversationNoteService;
            _customerDescriptionService = customerDescriptionService;
            _cityRepository = cityRepository;
            _districtRepository = districtRepository;
            _customerContactService = customerContactService;
            _conversationRepository = conversationRepository;
            _aiChatValidationService = aiChatValidationService;
            _locationCacheService = locationCacheService;
            _ticimaxProductService = ticimaxProductService;
            _promptAiAssistantRepository = promptAiAssistantRepository;
            _aiKnowledgeRepository = aiKnowledgeRepository;
            _subscriptionRepository = subscriptionRepository;
            _trendyolService = trendyolService;
            _nebimQueryService = nebimQueryService;
        }

        /// <summary>
        /// Promptları IntegrationId bazında getirir ve Order'a göre sıralar.
        /// IntegrationId varsa ilgili entegrasyonun promptları, yoksa companyId'ye ait tüm promptlar döner.
        /// Ayrıca companyId bazında AiKnowledge verilerini alıp instructions'a ekler.
        /// </summary>
        private async Task<List<Prompt>> GetPromptsForIntegrationAsync(Guid companyId, Guid? integrationId, Guid? integrationUserId)
        {
            var query = _promptRepository
                .GetWhere(p => p.CompanyId == companyId, tracking: false);

            if (integrationId.HasValue)
                query = query.Where(p => p.IntegrationId == integrationId.Value);

            var prompts = await query
                .OrderBy(p => p.Order)
                .ToListAsync();

            // AiKnowledge verilerini companyId ve integrationUserId bazında al
            var knowledgeQuery = _aiKnowledgeRepository
                .GetWhere(k => k.CompanyId == companyId && k.IntegrationUserId == integrationUserId, tracking: false);

            var knowledgeItems = await knowledgeQuery.ToListAsync();

            if (knowledgeItems.Count > 0)
            {
                var knowledgeText = string.Join("\n", knowledgeItems.Select(k => $"{k.Prop}: {k.Value}"));
                prompts.Add(new Prompt
                {
                    Id = Guid.Empty,
                    PromptText = $"BİLGİ DEPOSU:\n{knowledgeText}",
                    Order = int.MaxValue
                });
            }

            return prompts;
        }

        public async Task<AiChatResponse> SendMessageAsync(AiChatRequest request)
        {
            try
            {
                // 1. Validasyonları çalıştır
                var validationResult = await _aiChatValidationService.ValidateAsync(request);
                if (validationResult is not null)
                {
                    _logger.LogInformation("AI Chat validasyon engeli: ConversationId={ConversationId}, Status={Status}, Description={Description}",
                        request.ConversationId, validationResult.Status, validationResult.Description);
                    return validationResult.Response!;
                }

                // 2. Conversation üzerinden IntegrationId ve IntegrationDescription'ı çöz
                var conversation = await _conversationRepository
                    .GetWhere(c => c.Id == request.ConversationId, tracking: false)
                    .Include(c => c.UserIntegrationUserSocialMediaAccount)
                        .ThenInclude(u => u!.IntegrationUser)
                            .ThenInclude(iu => iu!.Integration)
                    .FirstOrDefaultAsync();

                var integrationUser = conversation?.UserIntegrationUserSocialMediaAccount?.IntegrationUser;
                Guid? integrationId = integrationUser?.IntegrationId;
                Guid? integrationUserId = integrationUser?.Id;
                string? integrationDescription = integrationUser?.Integration?.IntegrationDescription;

                // 3. Promptları al (IntegrationId varsa filtrele, yoksa companyId'ye göre tümünü getir)
                var prompts = await GetPromptsForIntegrationAsync(request.CompanyId, integrationId, integrationUserId);

                // 4. Chat geçmişini al (Messages + AiMessages + ConversationNotes birleşik)
                var chatHistory = await _chatHistoryService.GetChatHistoryAsync(request.ConversationId, MaxChatHistory);
                 // 5. Son kullanıcı mesajının ID'sini al
                var userMessageId = chatHistory
                    .LastOrDefault(h => h.ItemType == ChatHistoryItemType.Message && h.Source?.ToLowerInvariant() == nameof(AiMessageSource.user))
                    ?.Id;

                // 6. OpenAI input'unu hazırla (instructions ayrı, input listesi)
                var (instructions, openAiInput) = _openAiClientService.BuildOpenAiMessages(prompts, chatHistory, request.Message, request.File, request.FileType);

                // 7. OpenAI'a gönder (integration tipine göre uygun toollar ile)
                var toolDefinitions = AiToolDefinitions.GetByIntegration(integrationDescription);
                var logContext = new AiRequestLogContext(request.CompanyId, request.UserId, request.ConversationId, request.AssistantId);
                var openAiResult = await _openAiClientService.SendChatCompletionAsync(instructions, openAiInput, toolDefinitions, logContext);

                if (!openAiResult.Success)
                {
                    return new AiChatResponse(false, null, openAiResult.Error, null, null, null, null, null, userMessageId);
                }

                // 8. Tool call varsa işle
                int totalInputTokens = openAiResult.InputTokens ?? 0;
                int totalOutputTokens = openAiResult.OutputTokens ?? 0;
                decimal totalCost = openAiResult.CostUsd ?? 0;
                string? finalResponse = openAiResult.Response;
                var toolProductImages = new List<(string Name, string ImageUrl)>();

                if (openAiResult.ToolCalls is { Count: > 0 })
                {
                    var toolCalls = openAiResult.ToolCalls.Count > MaxToolCalls
                        ? openAiResult.ToolCalls.Take(MaxToolCalls).ToList()
                        : openAiResult.ToolCalls;

                    //_logger.LogInformation("Tool call tespit edildi: {Count} adet (limit: {Max})", openAiResult.ToolCalls.Count, MaxToolCalls);

                    // Her tool call için function_call + function_call_output input'a eklenir

                    foreach (var toolCall in toolCalls)
                    {
                        // function_call kaydı
                        await _aiMessageService.CreateAsync(new CreateAiMessageRequest(
                            MessageId: null,
                            AssistantId: request.AssistantId,
                            ConversationId: request.ConversationId,
                            Role: nameof(AiMessageSource.function_call),
                            MessageText: null,
                            ToolName: toolCall.Function?.Name,
                            ToolArgs: toolCall.Function?.Arguments,
                            ResponseId: openAiResult.ResponseId,
                            InputTokens: null,
                            OutputTokens: null,
                            TotalTokens: null,
                            CostUsd: null,
                            Source: nameof(AiMessageSource.function_call)));

                        // function_call item'ı input'a ekle (Responses API formatı)
                        openAiInput.Add(new OpenAiInputItem
                        {
                            Type = nameof(AiMessageSource.function_call),
                            CallId = toolCall.Id,
                            Name = toolCall.Function?.Name,
                            Arguments = toolCall.Function?.Arguments
                        });

                        var toolResult = await HandleToolCallAsync(toolCall, request.CompanyId, request.ConversationId, request.UserId ?? Guid.Empty);

                        // Ürün araması tool'larından görsel URL'lerini topla
                        if (toolCall.Function?.Name is AiToolDefinitions.ProductSearch
                            or AiToolDefinitions.RecommendSimilarProducts
                            or AiToolDefinitions.ImageSearch)
                        {
                            ExtractProductImagesFromJson(toolResult, toolProductImages);
                        }

                        // function_call_output kaydı
                        await _aiMessageService.CreateAsync(new CreateAiMessageRequest(
                            MessageId: null,
                            AssistantId: request.AssistantId,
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

                        // function_call_output item'ı input'a ekle (Responses API formatı)
                        openAiInput.Add(new OpenAiInputItem
                        {
                            Type = "function_call_output",
                            CallId = toolCall.Id,
                            Output = toolResult
                        });

                        //_logger.LogInformation("Tool call işlendi ve kaydedildi: {ToolName}, CallId={CallId}",
                        //    toolCall.Function?.Name, toolCall.Id);
                    }

                    // OpenAI'a tekrar gönder (tool sonuçları ile)
                    var followUpResult = await _openAiClientService.SendChatCompletionAsync(instructions, openAiInput, tools: null, logContext);

                    if (!followUpResult.Success)
                    {
                        return new AiChatResponse(false, null, followUpResult.Error, null, null, null, null, null, userMessageId);
                    }

                    finalResponse = followUpResult.Response;
                    totalInputTokens += followUpResult.InputTokens ?? 0;
                    totalOutputTokens += followUpResult.OutputTokens ?? 0;
                    totalCost += followUpResult.CostUsd ?? 0;
                }

                // 9. finalResponse içindeki resim URL'lerini çıkar ve metinden kaldır
                var imageUrlsInResponse = new List<string>();
                if (!string.IsNullOrWhiteSpace(finalResponse))
                {
                    var matches = Regex.Matches(finalResponse, @"https?://[^\s""'<>)\]]+\.(?:jpg|jpeg|png|gif|webp|bmp|svg|avif)(?:\?[^\s""'<>)\]]*)?", RegexOptions.IgnoreCase);
                    foreach (Match match in matches)
                    {
                        if (!imageUrlsInResponse.Contains(match.Value, StringComparer.OrdinalIgnoreCase))
                            imageUrlsInResponse.Add(match.Value);
                    }

                    // Resim URL'lerini ve markdown image/link syntax'ını mesaj metninden kaldır
                    if (imageUrlsInResponse.Count > 0)
                    {
                        foreach (var imgUrl in imageUrlsInResponse)
                        {
                            var escapedUrl = Regex.Escape(imgUrl);
                            // ![...](url) markdown image formatını kaldır
                            finalResponse = Regex.Replace(finalResponse, @"!\[[^\]]*\]\(" + escapedUrl + @"\)", "", RegexOptions.IgnoreCase);
                            // [text](url) markdown link formatını kaldır
                            finalResponse = Regex.Replace(finalResponse, @"\[[^\]]*\]\(" + escapedUrl + @"\)", "", RegexOptions.IgnoreCase);
                            // Kalan düz URL'leri kaldır
                            finalResponse = Regex.Replace(finalResponse, escapedUrl, "", RegexOptions.IgnoreCase);
                        }
                        // Ardışık boş satırları temizle
                        finalResponse = Regex.Replace(finalResponse, @"(\r?\n\s*){3,}", "\n\n").Trim();
                    }
                }

                // 9.1 Tool sonuçlarındaki ürün görsellerini AI yanıtındaki ürün adlarıyla eşleştir
                if (toolProductImages.Count > 0 && !string.IsNullOrWhiteSpace(finalResponse))
                {
                    foreach (var (name, imageUrl) in toolProductImages)
                    {
                        if (finalResponse.Contains(name, StringComparison.OrdinalIgnoreCase)
                            && !imageUrlsInResponse.Contains(imageUrl, StringComparer.OrdinalIgnoreCase))
                        {
                            imageUrlsInResponse.Add(imageUrl);
                        }
                    }
                }

                // 10. AI yanıtını Messages tablosuna kaydet (resim URL'leri temizlenmiş metin)
                var assistantMessage = await _messageService.CreateAsync(new CreateMessageRequest(
                    ConversationId: request.ConversationId,
                    PlatformMessageId: null,
                    MessageContent: finalResponse,
                    File: null,
                    FileType: null,
                    StoryUrl: null,
                    Source: nameof(AiMessageSource.assistant),
                    CreatedUserId: request.UserId));

                // 10.1 Her resim URL'i için ayrı mesaj oluştur
                foreach (var imageUrl in imageUrlsInResponse)
                {
                    await _messageService.CreateAsync(new CreateMessageRequest(
                        ConversationId: request.ConversationId,
                        PlatformMessageId: null,
                        MessageContent: null,
                        File: imageUrl,
                        FileType: "image",
                        StoryUrl: null,
                        Source: nameof(AiMessageSource.assistant),
                        CreatedUserId: request.UserId));
                }

                // 11. AiMessages tablosuna kaydet (toplam token bilgileri ile)
                var aiMessage = await _aiMessageService.CreateAsync(new CreateAiMessageRequest(
                    MessageId: assistantMessage.Id,
                    AssistantId: request.AssistantId,
                    ConversationId: request.ConversationId,
                    Role: nameof(AiMessageSource.assistant),
                    MessageText: finalResponse,
                    ToolName: null,
                    ToolArgs: null,
                    ResponseId: openAiResult.ResponseId,
                    InputTokens: totalInputTokens,
                    OutputTokens: totalOutputTokens,
                    TotalTokens: totalInputTokens + totalOutputTokens,
                    CostUsd: totalCost,
                    Source: nameof(AiMessageSource.assistant)));

                _logger.LogInformation("AI Chat tamamlandı: ConversationId={ConversationId}, InputTokens={InputTokens}, OutputTokens={OutputTokens}",
                    request.ConversationId, totalInputTokens, totalOutputTokens);
                // 12. Aktif aboneliğin mesaj sayaçlarını güncelle
                await IncrementSubscriptionUsageAsync(request.CompanyId);
                return new AiChatResponse(
                    true,
                    finalResponse,
                    null,
                    openAiResult.Model,
                    totalInputTokens,
                    totalOutputTokens,
                    totalInputTokens + totalOutputTokens,
                    totalCost,
                    userMessageId,
                    assistantMessage.Id,
                    aiMessage.Id
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AI Chat hatası: {Message}", ex.Message);
                return new AiChatResponse(false, null, $"Hata: {ex.Message}", null, null, null, null, null);
            }
        }

        /// <inheritdoc />
        public async Task<ProductSearchResult> SearchProductsAsync(ProductSearchRequest request)
        {
            // Validation: En az bir kriter gerekli
            if (string.IsNullOrWhiteSpace(request.ItemCode) &&
                string.IsNullOrWhiteSpace(request.Barcode) &&
                string.IsNullOrWhiteSpace(request.Name) &&
                string.IsNullOrWhiteSpace(request.Color) &&
                string.IsNullOrWhiteSpace(request.Size) &&
                string.IsNullOrWhiteSpace(request.Category) &&
                string.IsNullOrWhiteSpace(request.ProductUrl))
            {
                throw AppErrors.ProductSearchCriteriaRequired;
            }

            try
            {
                var query = _productRepository
                    .GetWhere(p => p.CompanyId == request.CompanyId && p.IsActive, tracking: false);

                // ItemCode ile exact match
                if (!string.IsNullOrWhiteSpace(request.ItemCode))
                {
                    query = query.Where(p => p.ItemCode == request.ItemCode);
                }

                // Barcode ile exact match
                if (!string.IsNullOrWhiteSpace(request.Barcode))
                {
                    query = query.Where(p => p.Barcode == request.Barcode);
                }

                // Name ile LIKE (contains)
                if (!string.IsNullOrWhiteSpace(request.Name))
                {
                    var searchTerm = request.Name.ToLowerInvariant();
                    query = query.Where(p => p.Name.ToLower().Contains(searchTerm));
                }

                // Color ile LIKE (contains) - Color alanı veya ürün adında ara
                if (!string.IsNullOrWhiteSpace(request.Color))
                {
                    var colorTerm = request.Color.ToLowerInvariant();
                    query = query.Where(p =>
                        (p.Color != null && p.Color.ToLower().Contains(colorTerm)) ||
                        p.Name.ToLower().Contains(colorTerm));
                }

                // Size ile exact match
                if (!string.IsNullOrWhiteSpace(request.Size))
                {
                    query = query.Where(p => p.Size == request.Size);
                }

                // Category ile LIKE (contains)
                if (!string.IsNullOrWhiteSpace(request.Category))
                {
                    var categoryTerm = request.Category.ToLowerInvariant();
                    query = query.Where(p => p.Category != null && p.Category.ToLower().Contains(categoryTerm));
                }

                // ProductUrl ile LIKE (contains)
                if (!string.IsNullOrWhiteSpace(request.ProductUrl))
                {
                    var urlTerm = request.ProductUrl.ToLowerInvariant();
                    query = query.Where(p => p.ProductUrl != null && p.ProductUrl.ToLower().Contains(urlTerm));
                }

                // Stoklu stoksuz hepsini çek

                var products = await query 
                    .Take(request.MaxResults)
                    .Select(p => new ProductSearchItem(
                        p.Id,
                        p.ProductCode,
                        p.Name,
                        p.ItemCode,
                        p.Barcode,
                        p.Brand,
                        p.Category,
                        p.Color,
                        p.Size,
                        p.Price,
                        p.SalePrice,
                                 p.Currency,
                                p.Availability,
                                p.ImageUrl,
                                p.ProductUrl,
                                p.Stock
                            ))
                            .ToListAsync();

                        _logger.LogInformation(
                            "Ürün araması tamamlandı: CompanyId={CompanyId}, ItemCode={ItemCode}, Barcode={Barcode}, Name={Name}, Color={Color}, Size={Size}, Category={Category}, ProductUrl={ProductUrl}, Sonuç={Count}",
                            request.CompanyId, request.ItemCode, request.Barcode, request.Name, request.Color, request.Size, request.Category, request.ProductUrl, products.Count);

                return new ProductSearchResult(true, null, products);
            }
            catch (AppException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ürün arama hatası: {Message}", ex.Message);
                return new ProductSearchResult(false, $"Arama hatası: {ex.Message}", null);
            }
        }


        private async Task<string> HandleToolCallAsync(OpenAiToolCall toolCall, Guid companyId, Guid conversationId, Guid userId)
        {
            var toolName = toolCall.Function?.Name;

            // ConversationId'den customerId ve integrationUserId'yi çöz
            var conversation = await _conversationRepository
                .GetWhere(c => c.Id == conversationId, tracking: false)
                .Include(c => c.UserIntegrationUserSocialMediaAccount)
                    .ThenInclude(u => u!.IntegrationUser)
                .FirstOrDefaultAsync();

            var customerId = conversation?.CustomerId ?? Guid.Empty;
            Guid integrationUserId = conversation.UserIntegrationUserSocialMediaAccount.IntegrationUserId;

            try
            {
                return toolName switch
                {
                    AiToolDefinitions.ProductSearch => await HandleProductSearchAsync(toolCall, companyId, integrationUserId),
                    AiToolDefinitions.RecommendSimilarProducts => await HandleRecommendSimilarProductsAsync(toolCall, companyId, integrationUserId),
                    AiToolDefinitions.ImageSearch => await HandleImageSearchAsync(toolCall, companyId, conversationId),
                    AiToolDefinitions.AddCustomerName => await HandleAddCustomerNameAsync(toolCall, companyId, customerId),
                    AiToolDefinitions.UpdateCustomerDescription => await HandleUpdateCustomerDescriptionAsync(toolCall, companyId, customerId),
                    AiToolDefinitions.AddCustomerAddress => await HandleAddCustomerAddressAsync(toolCall, customerId),
                    AiToolDefinitions.AddCustomerContact => await HandleAddCustomerContactAsync(toolCall, companyId, customerId),
                    AiToolDefinitions.GetCustomer => await HandleGetCustomerAsync(toolCall, companyId, customerId),
                    AiToolDefinitions.CreateOrder => await HandleCreateOrderAsync(toolCall, companyId, customerId, conversationId, integrationUserId),
                    AiToolDefinitions.AddOrderItem => await HandleAddOrderItemAsync(toolCall, companyId, integrationUserId),
                    AiToolDefinitions.CompleteOrder => await HandleCompleteOrderAsync(toolCall, companyId),
                    AiToolDefinitions.RemoveOrderItem => await HandleRemoveOrderItemAsync(toolCall),
                    AiToolDefinitions.UpdateOrderItemQuantity => await HandleUpdateOrderItemQuantityAsync(toolCall, companyId, integrationUserId),
                    AiToolDefinitions.ProcessOrder => await HandleProcessOrderAsync(toolCall, companyId, customerId, conversationId, userId, integrationUserId),
                    AiToolDefinitions.TicimaxSendOrder => await HandleTicimaxSendOrderAsync(toolCall, companyId, conversationId, userId, integrationUserId),
                    AiToolDefinitions.GetOrderDetails => await HandleGetOrderDetailsAsync(toolCall, companyId, integrationUserId),
                    AiToolDefinitions.AddConversationNote => await HandleAddConversationNoteAsync(toolCall, companyId, conversationId, userId, customerId),
                    AiToolDefinitions.PreviewOrder => await HandlePreviewOrderAsync(toolCall, companyId, customerId, integrationUserId),
                    AiToolDefinitions.EscalateToHuman => await HandleEscalateToHumanAsync(toolCall, conversationId, companyId, userId),
                    AiToolDefinitions.TrendyolProductSearch => await HandleTrendyolProductSearchAsync(toolCall, companyId, integrationUserId),
                    AiToolDefinitions.GetNebimOrder => await HandleGetNebimOrderAsync(toolCall, companyId),
                    _ => JsonSerializer.Serialize(new { error = $"Bilinmeyen tool: {toolName}" })
                };
            }
            catch (AppException ex)
            {
                return JsonSerializer.Serialize(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Tool call hatası: {ToolName}", toolName);
                return JsonSerializer.Serialize(new { error = $"Tool çalıştırma hatası: {ex.Message}" });
            }
        }

        private async Task<string> HandleGetNebimOrderAsync(OpenAiToolCall toolCall, Guid companyId)
        {
            var args = JsonSerializer.Deserialize<GetNebimOrderArgs>(
                toolCall.Function?.Arguments ?? "{}",
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }
            );

            if (string.IsNullOrWhiteSpace(args?.Search))
            {
                return JsonSerializer.Serialize(new { error = "Sipariş veya belge numarası verilmedi." });
            }

            var rows = await _nebimQueryService.GetOrderAsync(companyId, args.Search.Trim());

            if (rows.Count == 0)
            {
                return JsonSerializer.Serialize(new
                {
                    found = false,
                    message = $"'{args.Search}' numaralı sipariş bulunamadı."
                }, JsonOptions);
            }

            return JsonSerializer.Serialize(new { found = true, orders = rows }, JsonOptions);
        }

        private async Task<string> HandleProductSearchAsync(OpenAiToolCall toolCall, Guid companyId ,Guid integrationUserId)
        {
            var args = JsonSerializer.Deserialize<ProductSearchToolArgs>(
                toolCall.Function?.Arguments ?? "{}",
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }
            );

            var searchRequest = new ProductSearchRequest(
                CompanyId: companyId,
                ItemCode: args?.ItemCode,
                Barcode: args?.Barcode,
                Name: args?.Name,
                Color: args?.Color,
                Size: args?.Size,
                Category: args?.Category,
                ProductUrl: args?.ProductUrl,
                MaxResults: args?.MaxResults ?? 10
            );

          
            var result = await _ticimaxProductService.SearchProductsFromXmlAsync(integrationUserId, searchRequest);

            return JsonSerializer.Serialize(result, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });
        }

        /// <summary>
        /// Trendyol ürün araması - ProductMainId, Barcode, StockCode veya Name ile filtreler.
        /// TrendyolService.FilterProductsAsync kullanarak Trendyol API'üzerinden arama yapar.
        /// </summary>
        private async Task<string> HandleTrendyolProductSearchAsync(OpenAiToolCall toolCall, Guid companyId, Guid integrationUserId)
        {
            var args = JsonSerializer.Deserialize<TrendyolProductSearchToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null)
                return JsonSerializer.Serialize(new TrendyolProductSearchToolResult(false, "Parametreler okunamadı.", null, null), JsonOptions);

            if (string.IsNullOrWhiteSpace(args.ProductMainId)
                && string.IsNullOrWhiteSpace(args.Barcode)
                && string.IsNullOrWhiteSpace(args.StockCode)
                && string.IsNullOrWhiteSpace(args.Name))
            {
                return JsonSerializer.Serialize(
                    new TrendyolProductSearchToolResult(false, "En az bir arama kriteri (product_main_id, barcode, stock_code veya name) gereklidir.", null, null),
                    JsonOptions);
            }

            var maxResults = args.MaxResults is > 0 and <= 50 ? args.MaxResults.Value : 10;

            var filterRequest = new TrendyolFilterProductsRequest(
                IntegrationUserId: integrationUserId,
                CompanyId: companyId,
                ProductMainId: args.ProductMainId,
                Barcode: args.Barcode,
                StockCode: args.StockCode,
                Size: maxResults);

            var pagedResponse = await _trendyolService.FilterProductsAsync(filterRequest);

            if (pagedResponse.Content is not { Count: > 0 })
            {
                _logger.LogInformation(
                    "Trendyol ürün araması sonuç bulunamadı: ProductMainId={ProductMainId}, Barcode={Barcode}, StockCode={StockCode}, Name={Name}",
                    args.ProductMainId, args.Barcode, args.StockCode, args.Name);

                return JsonSerializer.Serialize(
                    new TrendyolProductSearchToolResult(true, null, null, "Ürün bulunamadı."),
                    JsonOptions);
            }

            var products = pagedResponse.Content.AsEnumerable();

            // Name parametresi varsa client-side filtreleme yap (Trendyol API name filtresi desteklemiyor)
            if (!string.IsNullOrWhiteSpace(args.Name))
            {
                var nameTerm = args.Name.ToLowerInvariant();
                products = products.Where(p => p.Title is not null && p.Title.ToLowerInvariant().Contains(nameTerm));
            }

            var resultItems = products
                .Take(maxResults)
                .Select(p => new TrendyolProductSearchResultItem(
                    ProductMainId: p.ProductMainId,
                    ProductCode: p.ProductCode,
                    Title: p.Title,
                    Barcode: p.Barcode,
                    StockCode: p.StockCode,
                    Brand: p.Brand,
                    CategoryName: p.CategoryName,
                    Color: p.Color,
                    Size: p.Size,
                    ListPrice: p.ListPrice,
                    SalePrice: p.SalePrice,
                    Quantity: p.Quantity,
                    VatRate: p.VatRate,
                    Onsale: p.Onsale,
                    ImageUrl: p.Images?.FirstOrDefault()?.Url,
                    ProductUrl: p.ProductUrl,
                    AdditionalImages: p.Images?.Skip(1).Select(i => i.Url!).Where(u => u is not null).ToList()))
                .ToList();

            _logger.LogInformation(
                "Trendyol ürün araması tamamlandı: ProductMainId={ProductMainId}, Barcode={Barcode}, StockCode={StockCode}, Name={Name}, Sonuç={Count}",
                args.ProductMainId, args.Barcode, args.StockCode, args.Name, resultItems.Count);

            return JsonSerializer.Serialize(
                new TrendyolProductSearchToolResult(
                    true,
                    null,
                    resultItems,
                    resultItems.Count == 0 ? "Ürün bulunamadı." : null),
                JsonOptions);
        }

        private async Task<string> HandleRecommendSimilarProductsAsync(OpenAiToolCall toolCall, Guid companyId, Guid integrationUserId)
        {
            var args = JsonSerializer.Deserialize<RecommendSimilarProductsToolArgs>(
                toolCall.Function?.Arguments ?? "{}",
                JsonOptions);

            if (args is null || string.IsNullOrWhiteSpace(args.ItemCode))
            {
                return JsonSerializer.Serialize(
                    new SimilarProductsToolResult(false, "item_code zorunludur.", null, null),
                    JsonOptions);
            }

            var maxResults = args.MaxResults is > 0 and <= 50 ? args.MaxResults.Value : 10;

            // 1. Referans ürünü item_code ile ara → kategori bilgisini al
            var referenceResult = await _ticimaxProductService.SearchProductsFromXmlAsync(
                integrationUserId,
                new ProductSearchRequest(CompanyId: companyId, ItemCode: args.ItemCode, MaxResults: 1));

            if (!referenceResult.Success || referenceResult.Products is not { Count: > 0 })
            {
                return JsonSerializer.Serialize(
                    new SimilarProductsToolResult(false, "Referans ürün item_code ile bulunamadı.", null, null),
                    JsonOptions);
            }

            var category = referenceResult.Products[0].Category;

            if (string.IsNullOrWhiteSpace(category))
            {
                return JsonSerializer.Serialize(
                    new SimilarProductsToolResult(false, "Referans ürün için kategori bilgisi bulunamadı.", null, null),
                    JsonOptions);
            }

            // 2. Kategori + renk ile benzer ürünleri ara
            var searchResult = await _ticimaxProductService.SearchProductsFromXmlAsync(
                integrationUserId,
                new ProductSearchRequest(
                    CompanyId: companyId,
                    Category: category,
                    Color: args.Color,
                    MaxResults:1000));

            if (!searchResult.Success || searchResult.Products is not { Count: > 0 })
            {
                return JsonSerializer.Serialize(
                    new SimilarProductsToolResult(false, null, null, "Uygun benzer ürün bulunamadı."),
                    JsonOptions);
            }

            // 3. Referans ürün kodunu çıkart, sadece stokta olanları al
            var recommendations = searchResult.Products
                .Where(p => !string.Equals(p.ItemCode, args.ItemCode, StringComparison.OrdinalIgnoreCase))
                .Where(p => p.Stock > 0)
                .OrderByDescending(p => p.Stock)
                .Take(maxResults)
                .ToList();

            _logger.LogInformation(
                "Benzer ürün önerisi tamamlandı: CompanyId={CompanyId}, ItemCode={ItemCode}, Category={Category}, Color={Color}, ResultCount={ResultCount}",
                companyId, args.ItemCode, category, args.Color, recommendations.Count);

            return JsonSerializer.Serialize(
                new SimilarProductsToolResult(
                    true,
                    null,
                    recommendations,
                    recommendations.Count == 0 ? "Uygun benzer ürün bulunamadı." : null),
                JsonOptions);
        }

        private async Task<string> HandleImageSearchAsync(OpenAiToolCall toolCall, Guid companyId, Guid conversationId)
        {
            var args = JsonSerializer.Deserialize<ImageSearchToolArgs>(
                toolCall.Function?.Arguments ?? "{}",
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }
            );

            // Model image_url'i hallüsine edebilir, DB'deki gerçek resim URL'ini kullan
            var imageUrl = await _messageRepository
                .GetWhere(m => m.ConversationId == conversationId && m.File != null && m.FileType != null, tracking: false)
                .OrderByDescending(m => m.CreatedDate)
                .Select(m => m.File)
                .FirstOrDefaultAsync();

            // DB'de resim yoksa model'in sağladığını dene
            if (string.IsNullOrWhiteSpace(imageUrl))
                imageUrl = args?.ImageUrl;

            if (string.IsNullOrWhiteSpace(imageUrl))
            {
                return JsonSerializer.Serialize(new { error = "Konuşmada resim bulunamadı." });
            }

            _logger.LogInformation("Görsel arama başlatılıyor: {ImageUrl}", imageUrl);

            // 1. Resimden embedding üret
            float[] embedding;
            try
            {
                embedding = await _embeddingService.GenerateEmbeddingFromUrlAsync(imageUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Embedding üretme hatası: {ImageUrl}", imageUrl);
                return JsonSerializer.Serialize(new { error = $"Resim işlenemedi: {ex.Message}" });
            }

            // 2. Qdrant'ta benzer ürünleri ara
            var topK = args?.MaxResults ?? 10;
            var minSimilarity = args?.MinSimilarity ?? 0.7f;

            var similarProducts = await _vectorSearchService.SearchSimilarAsync(
                companyId,
                embedding,
                topK,
                minSimilarity);

            var productIds = similarProducts.Select(sp => sp.ProductId).ToList();

            if (productIds.Count == 0)
            {
                _logger.LogInformation("Benzer ürün bulunamadı: {ImageUrl}", imageUrl);
                return JsonSerializer.Serialize(new ImageSearchToolResult(true, null, [], "Benzer ürün bulunamadı."));
            }

            // 3. Ürün detaylarını veritabanından al
            var products = await _productRepository
                .GetWhere(p => productIds.Contains(p.Id) && p.CompanyId == companyId && p.IsActive, tracking: false)
                .Select(p => new ProductSearchItem(
                    p.Id,
                    p.ProductCode,
                    p.Name,
                    p.ItemCode,
                    p.Barcode,
                    p.Brand,
                    p.Category,
                    p.Color,
                    p.Size,
                    p.Price,
                    p.SalePrice,
                    p.Currency,
                    p.Availability,
                    p.ImageUrl,
                    p.ProductUrl,
                    p.Stock
                ))
                .ToListAsync();

            // Benzerlik skorlarını eşleştir
            var scoredProducts = products
                .Select(p =>
                {
                    var similarity = similarProducts.FirstOrDefault(sp => sp.ProductId == p.Id)?.SimilarityScore ?? 0;
                    return new ScoredProductItem(p, similarity);
                })
                .OrderByDescending(sp => sp.Similarity)
                .ToList();

            _logger.LogInformation(
                "Görsel arama tamamlandı: {ImageUrl}, Bulunan: {Count}",
                imageUrl, scoredProducts.Count);

            return JsonSerializer.Serialize(
                new ImageSearchToolResult(true, null, scoredProducts, null),
                new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                });
        }

        private async Task<string> HandleAddCustomerNameAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId)
        {
            var args = JsonSerializer.Deserialize<AddCustomerNameToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Parametreler okunamadı."), JsonOptions);
            }

            if (string.IsNullOrWhiteSpace(args.FirstName))
            {
                return JsonSerializer.Serialize(new ToolResult(false, "first_name zorunludur."), JsonOptions);
            }

            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Müşteri bulunamadı veya bu firmaya ait değil."), JsonOptions);
            }

            var existingDescriptions = await _customerDescriptionService.GetByCustomerIdAsync(customerId);
            var existingTr = existingDescriptions.FirstOrDefault(d => d.LangCode == "tr");

            if (existingTr is not null)
            {
                _logger.LogInformation("CustomerDescription zaten mevcut: Id={Id}, CustomerId={CustomerId}", existingTr.Id, customerId);
                return JsonSerializer.Serialize(new ToolResultWithId(true, "Müşteri ad-soyad bilgisi zaten kayıtlı.", existingTr.Id), JsonOptions);
            }

            var descResult = await _customerDescriptionService.CreateAsync(new CreateCustomerDescriptionRequest(
                CustomerId: customerId,
                LangCode: "tr",
                FirstName: args.FirstName,
                LastName: args.LastName,
                Description: null,
                TaxNumber: null,
                TaxOfficeCode: null,
                IsIndividualCustomer: false,
                IdentityNumber: null));

            _logger.LogInformation("CustomerDescription oluşturuldu: Id={Id}, CustomerId={CustomerId}", descResult.Id, customerId);
            return JsonSerializer.Serialize(new ToolResultWithId(true, "Müşteri ad-soyad bilgisi başarıyla kaydedildi.", descResult.Id), JsonOptions);
        }

        private async Task<string> HandleUpdateCustomerDescriptionAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId)
        {
            var args = JsonSerializer.Deserialize<UpdateCustomerDescriptionToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null)
                return JsonSerializer.Serialize(new ToolResult(false, "Parametreler okunamadı."), JsonOptions);

            if (string.IsNullOrWhiteSpace(args.TaxNumber)
                && string.IsNullOrWhiteSpace(args.IdentityNumber)
                && string.IsNullOrWhiteSpace(args.TaxOfficeCode)
                && args.IsIndividualCustomer is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "En az bir alan (tax_number, identity_number, tax_office_code, is_individual_customer) gereklidir."), JsonOptions);
            }

            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
                return JsonSerializer.Serialize(new ToolResult(false, "Müşteri bulunamadı veya bu firmaya ait değil."), JsonOptions);

            var existingDescriptions = await _customerDescriptionService.GetByCustomerIdAsync(customerId);
            var existingTr = existingDescriptions.FirstOrDefault(d => d.LangCode == "tr");

            if (existingTr is null)
                return JsonSerializer.Serialize(new ToolResult(false, "Müşteri açıklaması bulunamadı. Önce add_customer_name ile müşteri adı kaydedin."), JsonOptions);

            await _customerDescriptionService.UpdateAsync(existingTr.Id, new UpdateCustomerDescriptionRequest(
                CustomerId: customerId,
                LangCode: existingTr.LangCode,
                FirstName: existingTr.FirstName,
                LastName: existingTr.LastName,
                Description: existingTr.Description,
                TaxNumber: args.TaxNumber ?? existingTr.TaxNumber,
                TaxOfficeCode: args.TaxOfficeCode ?? existingTr.TaxOfficeCode,
                IsIndividualCustomer: args.IsIndividualCustomer ?? existingTr.IsIndividualCustomer,
                IdentityNumber: args.IdentityNumber ?? existingTr.IdentityNumber));

            _logger.LogInformation("CustomerDescription vergi/kimlik bilgileri güncellendi: Id={Id}, CustomerId={CustomerId}", existingTr.Id, customerId);
            return JsonSerializer.Serialize(new ToolResultWithId(true, "Müşteri vergi/kimlik bilgileri başarıyla güncellendi.", existingTr.Id), JsonOptions);
        }

        private async Task<string> HandleAddCustomerAddressAsync(OpenAiToolCall toolCall, Guid customerId)
        {
            var args = JsonSerializer.Deserialize<AddCustomerAddressToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null)
                return JsonSerializer.Serialize(new ToolResult(false, "Parametreler okunamadı."), JsonOptions);

            if (string.IsNullOrWhiteSpace(args.City) || string.IsNullOrWhiteSpace(args.AddressLine))
                return JsonSerializer.Serialize(new ToolResult(false, "city ve address_line zorunludur."), JsonOptions);

            // Fuzzy matching ile şehir bul (cache'li + Türkçe normalize + Levenshtein)
            var city = await _locationCacheService.FindCityAsync(args.City);
            Guid? districtIdFromCityFallback = null;

            // Şehir bulunamadı → ilçe adı olarak dene (kullanıcı "Kadıköy" gibi direkt ilçe yazmış olabilir)
            if (city is null)
            {
                var cityByDistrict = await _locationCacheService.FindCityByDistrictAsync(args.City);
                if (cityByDistrict is not null)
                {
                    city = cityByDistrict.Value.City;
                    districtIdFromCityFallback = cityByDistrict.Value.District.Id;
                    _logger.LogInformation(
                        "İlçe adından şehir eşleştirildi: Girdi='{Input}' → İlçe='{District}', Şehir='{City}'",
                        args.City, cityByDistrict.Value.District.Name, city.Name);
                }
            }

            if (city is null)
            {
                var allCities = await _locationCacheService.GetCitiesAsync();
                var cityNames = allCities.Select(c => c.Name).ToList();

                _logger.LogWarning("Şehir bulunamadı (fuzzy dahil): Input='{Input}'", args.City);
                return JsonSerializer.Serialize(new
                {
                    success = false,
                    message = $"'{args.City}' adlı şehir veya ilçe Türkiye'de bulunamadı. Lütfen aşağıdaki illerden doğru olanını seçerek tekrar deneyin.",
                    available_cities = cityNames
                }, JsonOptions);
            }

            _logger.LogInformation("Şehir eşleştirildi: Girdi='{Input}' → '{Match}'", args.City, city.Name);

            // İlçe çözümleme: Fuzzy match → başarısızsa ilçe listesini AI'a dön
            Guid? districtId = districtIdFromCityFallback;
            if (districtId is null && !string.IsNullOrWhiteSpace(args.District))
            {
                var district = await _locationCacheService.FindDistrictAsync(city.Id, args.District);

                if (district is not null)
                {
                    districtId = district.Id;
                    _logger.LogInformation("İlçe eşleştirildi: Girdi='{Input}' → '{Match}'", args.District, district.Name);
                }
                else
                {
                    // İlçe bulunamadı → mahalle adından ilçeyi bulmayı dene
                    var districtFromNeighbourhood = await _locationCacheService.FindDistrictByNeighbourhoodAsync(city.Id, args.District);

                    if (districtFromNeighbourhood is not null)
                    {
                        districtId = districtFromNeighbourhood.Id;
                        _logger.LogInformation(
                            "Mahalle üzerinden ilçe eşleştirildi: Girdi='{Input}' → Mahalle → İlçe='{District}'",
                            args.District, districtFromNeighbourhood.Name);
                    }
                    else
                    {
                        // Mahallede de bulunamadı → şehrin ilçe listesini AI'a gönder, doğrusunu seçsin
                        var allDistricts = await _locationCacheService.GetDistrictsByCityIdAsync(city.Id);
                        var districtNames = allDistricts.Select(d => d.Name).ToList();

                        _logger.LogWarning("İlçe ve mahalle eşleşmesi bulunamadı: Input='{Input}', City='{City}'",
                            args.District, city.Name);

                        return JsonSerializer.Serialize(new
                        {
                            success = false,
                            message = $"'{args.District}' adında bir ilçe veya mahalle bulunamadı. " +
                                      $"Lütfen aşağıdaki {city.Name} ilçelerinden doğru olanını seçerek tekrar deneyin.",
                            available_districts = districtNames
                        }, JsonOptions);
                    }
                }
            }

            var request = new CreateCustomerAddressRequest(
                CustomerId: customerId,
                AddressTypeId: AddressTypeTeslimat,
                CountryId: CountryTurkiye,
                CityId: city.Id,
                DistrictId: districtId,
                AddressLine: args.AddressLine,
                PostalCode: args.PostalCode,
                IsDefault: args.IsDefault ?? false);

            var result = await _customerAddressService.CreateAsync(request);

            _logger.LogInformation("Müşteri adresi eklendi: AddressId={AddressId}, CustomerId={CustomerId}", result.Id, customerId);
            return JsonSerializer.Serialize(new ToolResultWithId(true, "Adres başarıyla eklendi.", result.Id), JsonOptions);
        }

        private async Task<string> HandleAddCustomerContactAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId)
        {
            var args = JsonSerializer.Deserialize<AddCustomerContactToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Parametreler okunamadı."), JsonOptions);
            }

            if (string.IsNullOrWhiteSpace(args.Value))
            {
                return JsonSerializer.Serialize(new ToolResult(false, "value zorunludur (telefon numarası veya e-posta adresi)."), JsonOptions);
            }

            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Müşteri bulunamadı veya bu firmaya ait değil."), JsonOptions);
            }

            // Contact tipini belirle
            Guid contactTypeId;
            string contactTypeName;

            if (!string.IsNullOrWhiteSpace(args.ContactType))
            {
                var contactTypeLower = args.ContactType.ToLowerInvariant();
                if (contactTypeLower is "email" or "e-posta" or "eposta" or "mail")
                {
                    contactTypeId = ContactTypeEposta;
                    contactTypeName = "E-Posta";
                }
                else
                {
                    contactTypeId = ContactTypeTelefon;
                    contactTypeName = "Telefon";
                }
            }
            else
            {
                if (args.Value.Contains('@'))
                {
                    contactTypeId = ContactTypeEposta;
                    contactTypeName = "E-Posta";
                }
                else
                {
                    contactTypeId = ContactTypeTelefon;
                    contactTypeName = "Telefon";
                }
            }

            // Aynı tipte ve değerde kayıt var mı kontrol et
            var existingContact = await _customerContactRepository
                .GetWhere(c => c.CustomerId == customerId && c.ContactTypeId == contactTypeId && c.Value == args.Value && !c.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (existingContact is not null)
            {
                _logger.LogInformation("CustomerContact zaten mevcut: Id={Id}, CustomerId={CustomerId}", existingContact.Id, customerId);
                return JsonSerializer.Serialize(new ToolResultWithId(true, $"{contactTypeName} bilgisi zaten kayıtlı.", existingContact.Id), JsonOptions);
            }

            var contactRequest = new CreateCustomerContactRequest(
                CustomerId: customerId,
                ContactTypeId: contactTypeId,
                Value: args.Value,
                IsDefault: args.IsDefault ?? false);

            var result = await _customerContactService.CreateAsync(contactRequest);

            _logger.LogInformation("CustomerContact eklendi: ContactId={ContactId}, CustomerId={CustomerId}", result.Id, customerId);
            return JsonSerializer.Serialize(new ToolResultWithId(true, $"{contactTypeName} bilgisi başarıyla kaydedildi.", result.Id), JsonOptions);
        }

        private async Task<string> HandleGetCustomerAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId)
        {

            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Müşteri bulunamadı veya bu firmaya ait değil."), JsonOptions);
            }

            // CustomerDescription
            var descriptions = await _customerDescriptionService.GetByCustomerIdAsync(customerId);
            var descriptionItems = descriptions
                .Select(d => new CustomerDescriptionItem(d.Id, d.LangCode, d.FirstName, d.LastName, d.Description))
                .ToList();

            // CustomerContact
            var contacts = await _customerContactRepository
                .GetWhere(c => c.CustomerId == customerId && !c.IsBlocked, tracking: false)
                .Include(c => c.ContactType)
                .ToListAsync();

            var contactItems = contacts
                .Select(c => new CustomerContactItem(c.Id, c.ContactTypeId, c.ContactType?.Name ?? "Bilinmiyor", c.Value, c.IsDefault))
                .ToList();

            // CustomerAddress
            var addresses = await _customerAddressRepository
                .GetWhere(a => a.CustomerId == customerId && !a.IsBlocked, tracking: false)
                .Include(a => a.AddressType)
                .Include(a => a.Country)
                .Include(a => a.City)
                .Include(a => a.District)
                .ToListAsync();

            var addressItems = addresses
                .Select(a => new CustomerAddressItem(
                    a.Id, a.AddressTypeId, a.AddressType?.Name ?? "Bilinmiyor",
                    a.CountryId, a.Country?.Name ?? "Bilinmiyor",
                    a.CityId, a.City?.Name ?? "Bilinmiyor",
                    a.DistrictId, a.District?.Name, a.AddressLine, a.PostalCode, a.IsDefault))
                .ToList();

            // IntegrationCustomer
            var integrationCustomers = await _integrationCustomerService.GetByCustomerIdAsync(customerId);
            var integrationItems = integrationCustomers
                .Select(ic => new IntegrationCustomerItem(ic.Id, ic.IntegrationUserId, ic.CreatedUserId))
                .ToList();

            var customerData = new GetCustomerData(
                CustomerId: customer.Id,
                PlatformAccountId: customer.PlatformAccountId,
                PlatformUsername: customer.PlatformUsername,
                PlatformName: customer.PlatformName,
                Status: customer.Status,
                IsBlocked: customer.IsBlocked,
                Descriptions: descriptionItems,
                Contacts: contactItems,
                Addresses: addressItems,
                IntegrationCustomers: integrationItems);

            _logger.LogInformation(
                "Müşteri bilgileri alındı: CustomerId={CustomerId}, Descriptions={DescCount}, Contacts={ContactCount}",
                customerId, descriptionItems.Count, contactItems.Count);

            return JsonSerializer.Serialize(new GetCustomerToolResult(true, "Müşteri bilgileri başarıyla alındı.", customerData), JsonOptions);
        }

        private async Task<string> HandleCreateOrderAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId, Guid conversationId, Guid? conversationIntegrationUserId)
        {
            var args = JsonSerializer.Deserialize<CreateOrderToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            // Conversation'dan gelen integrationUserId'yi kullan, yoksa fallback olarak companyId'ye göre bul
            var resolvedIntegrationUserId = await ResolveIntegrationUserIdAsync(companyId, conversationIntegrationUserId);

            if (resolvedIntegrationUserId is null)
            {
                return JsonSerializer.Serialize(new CreateOrderToolResult(false, "Bu firmaya ait aktif IntegrationUser bulunamadı.", null, null), JsonOptions);
            }

            var integrationUserId = resolvedIntegrationUserId.Value;

            // IntegrationUser'dan UserId'yi al
            var integrationUser = await _integrationUserRepository
                .GetWhere(iu => iu.Id == integrationUserId && !iu.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            var userId = integrationUser?.UserId ?? Guid.Empty;

            var paymentTypeId = args?.PaymentType?.ToLowerInvariant() switch
            {
                "havale" => PaymentTypeHavaleEft,
                "kapida" => PaymentTypeKapidaOdeme,
                _ => (Guid?)null
            };

            if (paymentTypeId is null)
            {
                return JsonSerializer.Serialize(new CreateOrderToolResult(false, "Geçersiz ödeme tipi. Yalnızca 'havale' veya 'kapida' kabul edilir.", null, null), JsonOptions);
            }

            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId && c.Status == 1, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
            {
                return JsonSerializer.Serialize(new CreateOrderToolResult(false, "Müşteri bulunamadı veya aktif değil.", null, new[] { "add_customer_name" }), JsonOptions);
            }

            var customerAddresses = await _customerAddressRepository
                .GetWhere(ca => ca.CustomerId == customerId && !ca.IsBlocked, tracking: false)
                .ToListAsync();

            if (customerAddresses.Count == 0)
            {
                return JsonSerializer.Serialize(new CreateOrderToolResult(false, "Müşterinin en az 1 adresi olmalıdır.", null, new[] { "add_customer_address" }), JsonOptions);
            }

            Guid? addressId = null;
            if (!string.IsNullOrWhiteSpace(args.AddressId) && Guid.TryParse(args.AddressId, out var parsedAddressId))
            {
                addressId = parsedAddressId;
            }
            else
            {
                var defaultAddress = customerAddresses.FirstOrDefault(a => a.IsDefault) ?? customerAddresses.First();
                addressId = defaultAddress.Id;
            }

            var now = DateTime.Now;
            var order = new Order
            {
                Id = Guid.NewGuid(),
                IntegrationUserId = integrationUserId,
                CompanyId = companyId,
                UserId = userId,
                CustomerId = customerId,
                ConversationId = conversationId,
                OrderStatusId = OrderStatusSiparisAlindi,
                PaymentTypeId = paymentTypeId.Value,
                AddressId = addressId,
                OrderDate = DateOnly.FromDateTime(now),
                OrderTime = TimeOnly.FromDateTime(now),
                Description = args.Description,
                CurrencyCode = args.CurrencyCode ?? "TRY",
                IsCreatedByAgent = true,
                IsCompleted = false,
                IsCancel = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            var result = await _orderService.CreateAsync(order);

            _logger.LogInformation("Sipariş oluşturuldu: OrderId={OrderId}, CompanyId={CompanyId}", result.Id, companyId);
            return JsonSerializer.Serialize(new CreateOrderToolResult(true, "Sipariş başarıyla oluşturuldu.", result.Id, null), JsonOptions);
        }

        private async Task<string> HandleAddOrderItemAsync(OpenAiToolCall toolCall, Guid companyId, Guid integrationUserId)
        {
            var args = JsonSerializer.Deserialize<AddOrderItemToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null ||
                !Guid.TryParse(args.OrderId, out var orderId) ||
                !Guid.TryParse(args.ProductId, out var productId))
            {
                return JsonSerializer.Serialize(new ToolResult(false, "order_id ve product_id zorunludur ve geçerli GUID formatında olmalıdır."), JsonOptions);
            }

            var quantity = args.Quantity ?? 1;
            var unitPrice = args.UnitPrice ?? 0;
            var discountRate = args.DiscountRate ?? 0;
            var taxRate = args.TaxRate ?? 0;

            // Stok kontrolü - XML feed'den güncel stoğu doğrula
            if (!string.IsNullOrWhiteSpace(args.Barcode))
            {
                var stockResult = await _ticimaxProductService.SearchProductsFromXmlAsync(
                    integrationUserId,
                    new ProductSearchRequest(CompanyId: companyId, Barcode: args.Barcode, MaxResults: 1));

                if (stockResult.Success && stockResult.Products is { Count: > 0 })
                {
                    var availableStock = stockResult.Products[0].Stock;
                    if (quantity > availableStock)
                    {
                        return JsonSerializer.Serialize(new ToolResult(false,
                            $"'{stockResult.Products[0].Name}' (Barkod: {args.Barcode}) için yeterli stok yok. Mevcut stok: {availableStock}, İstenen: {quantity}"), JsonOptions);
                    }
                }
            }

            var discountTotal = unitPrice * quantity * (discountRate / 100m);
            var priceAfterDiscount = (unitPrice * quantity) - discountTotal;
            var taxTotal = priceAfterDiscount * (taxRate / 100m);
            var totalPrice = priceAfterDiscount + taxTotal;

            var now = DateTime.Now;
            var orderItem = new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                ProductId = productId,
                Quantity = quantity,
                UnitPrice = unitPrice,
                DiscountRate = discountRate,
                DiscountTotal = discountTotal,
                TaxRate = taxRate,
                TaxTotal = taxTotal,
                TotalPrice = totalPrice,
                CreatedDate = now,
                UpdatedDate = now
            };

            var result = await _orderItemService.CreateAsync(orderItem);

            _logger.LogInformation("Siparişe ürün eklendi: OrderItemId={OrderItemId}, OrderId={OrderId}", result.Id, orderId);
            return JsonSerializer.Serialize(new ToolResultWithId(true, "Ürün siparişe başarıyla eklendi.", result.Id), JsonOptions);
        }

        private async Task<string> HandleCompleteOrderAsync(OpenAiToolCall toolCall, Guid companyId)
        {
            var args = JsonSerializer.Deserialize<CompleteOrderToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null || !Guid.TryParse(args.OrderId, out var orderId))
            {
                return JsonSerializer.Serialize(new CompleteOrderToolResult(false, "order_id zorunludur ve geçerli GUID formatında olmalıdır.", null, false), JsonOptions);
            }

            var order = await _orderService.GetByIdAsync(orderId);
            if (order is null)
            {
                return JsonSerializer.Serialize(new CompleteOrderToolResult(false, "Sipariş bulunamadı.", null, false), JsonOptions);
            }

            if (order.CompanyId != companyId)
            {
                return JsonSerializer.Serialize(new CompleteOrderToolResult(false, "Bu sipariş bu firmaya ait değil.", null, false), JsonOptions);
            }

            if (order.IsCompleted)
            {
                return JsonSerializer.Serialize(new CompleteOrderToolResult(true, "Sipariş zaten tamamlanmış.", orderId, true), JsonOptions);
            }

            if (order.IsCancel)
            {
                return JsonSerializer.Serialize(new CompleteOrderToolResult(false, "İptal edilmiş sipariş tamamlanamaz.", null, false), JsonOptions);
            }

            var integrationUser = await _integrationUserRepository
                .GetWhere(iu => iu.Id == order.IntegrationUserId && !iu.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (integrationUser is null)
            {
                return JsonSerializer.Serialize(new CompleteOrderToolResult(false, "IntegrationUser bulunamadı.", null, false), JsonOptions);
            }

            order.IsCompleted = true;
            order.UpdatedDate = DateTime.Now;
            await _orderService.UpdateAsync(order);

            _logger.LogInformation("Sipariş tamamlandı: OrderId={OrderId}, CompanyId={CompanyId}", orderId, companyId);
            return JsonSerializer.Serialize(new CompleteOrderToolResult(true, "Sipariş başarıyla tamamlandı.", orderId, true), JsonOptions);
        }

        private async Task<string> HandleRemoveOrderItemAsync(OpenAiToolCall toolCall)
        {
            var args = JsonSerializer.Deserialize<RemoveOrderItemToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null || !Guid.TryParse(args.OrderItemId, out var orderItemId))
            {
                return JsonSerializer.Serialize(new ToolResult(false, "order_item_id zorunludur ve geçerli GUID formatında olmalıdır."), JsonOptions);
            }

            var orderItem = await _orderItemService.GetByIdAsync(orderItemId);
            if (orderItem is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Sipariş kalemi bulunamadı."), JsonOptions);
            }

            await _orderItemService.DeleteAsync(orderItemId);

            _logger.LogInformation("Sipariş kalemi silindi: OrderItemId={OrderItemId}", orderItemId);
            return JsonSerializer.Serialize(new ToolResult(true, "Ürün siparişten başarıyla kaldırıldı."), JsonOptions);
        }

        private async Task<string> HandleUpdateOrderItemQuantityAsync(OpenAiToolCall toolCall, Guid companyId, Guid integrationUserId)
        {
            var args = JsonSerializer.Deserialize<UpdateOrderItemQuantityToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null || !Guid.TryParse(args.OrderItemId, out var orderItemId))
            {
                return JsonSerializer.Serialize(new ToolResult(false, "order_item_id zorunludur ve geçerli GUID formatında olmalıdır."), JsonOptions);
            }

            if (args.Quantity is null or <= 0)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "quantity 1 veya daha büyük olmalıdır."), JsonOptions);
            }

            var orderItem = await _orderItemService.GetByIdAsync(orderItemId);
            if (orderItem is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Sipariş kalemi bulunamadı."), JsonOptions);
            }

            // Stok kontrolü - XML feed'den güncel stoğu doğrula
            if (!string.IsNullOrWhiteSpace(args.Barcode))
            {
                var stockResult = await _ticimaxProductService.SearchProductsFromXmlAsync(
                    integrationUserId,
                    new ProductSearchRequest(CompanyId: companyId, Barcode: args.Barcode, MaxResults: 1));

                if (stockResult.Success && stockResult.Products is { Count: > 0 })
                {
                    var availableStock = stockResult.Products[0].Stock;
                    if (args.Quantity.Value > availableStock)
                    {
                        return JsonSerializer.Serialize(new ToolResult(false,
                            $"'{stockResult.Products[0].Name}' (Barkod: {args.Barcode}) için yeterli stok yok. Mevcut stok: {availableStock}, İstenen: {args.Quantity.Value}"), JsonOptions);
                    }
                }
            }

            orderItem.Quantity = args.Quantity.Value;

            var discountTotal = orderItem.UnitPrice * orderItem.Quantity * (orderItem.DiscountRate / 100m);
            var priceAfterDiscount = (orderItem.UnitPrice * orderItem.Quantity) - discountTotal;
            var taxTotal = priceAfterDiscount * (orderItem.TaxRate / 100m);

            orderItem.DiscountTotal = discountTotal;
            orderItem.TaxTotal = taxTotal;
            orderItem.TotalPrice = priceAfterDiscount + taxTotal;
            orderItem.UpdatedDate = DateTime.Now;

            await _orderItemService.UpdateAsync(orderItem);

            _logger.LogInformation("Sipariş kalemi adedi güncellendi: OrderItemId={OrderItemId}, Quantity={Quantity}", orderItemId, args.Quantity);
            return JsonSerializer.Serialize(new ToolResultWithId(true, $"Ürün adedi {args.Quantity} olarak güncellendi.", orderItemId), JsonOptions);
        }

        private async Task<string> HandleProcessOrderAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId, Guid conversationId, Guid userId, Guid? conversationIntegrationUserId)
        {
            var args = JsonSerializer.Deserialize<ProcessOrderToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null || args.Items is not { Count: > 0 })
                return JsonSerializer.Serialize(new ProcessOrderToolResult(false, "items zorunludur ve en az 1 ürün içermelidir.", null, null), JsonOptions);

            if (string.IsNullOrWhiteSpace(args.ConfirmationText))
                return JsonSerializer.Serialize(new ProcessOrderToolResult(false, "confirmation_text zorunludur.", null, null), JsonOptions);

            var paymentTypeId = args.PaymentType?.ToLowerInvariant() switch
            {
                "havale" => PaymentTypeHavaleEft,
                "kapida" => PaymentTypeKapidaOdeme,
                _ => (Guid?)null
            };

            if (paymentTypeId is null)
                return JsonSerializer.Serialize(new ProcessOrderToolResult(false, "Geçersiz ödeme tipi. Yalnızca 'havale' veya 'kapida' kabul edilir.", null, null), JsonOptions);

            // 1. Conversation'dan gelen integrationUserId'yi kullan, yoksa fallback olarak companyId'ye göre bul
            var resolvedIntegrationUserId = await ResolveIntegrationUserIdAsync(companyId, conversationIntegrationUserId);

            if (resolvedIntegrationUserId is null)
                return JsonSerializer.Serialize(new ProcessOrderToolResult(false, "Aktif IntegrationUser bulunamadı.", null, null), JsonOptions);

            var integrationUserId = resolvedIntegrationUserId.Value;

            // IntegrationUser'dan UserId'yi al
            var integrationUser = await _integrationUserRepository
                .GetWhere(iu => iu.Id == integrationUserId && !iu.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            // 2. Müşteri kontrolü
            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId && c.Status == 1, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
                return JsonSerializer.Serialize(new ProcessOrderToolResult(false, "Müşteri bulunamadı veya aktif değil.", null, null), JsonOptions);

            // 3. Adres belirle
            var customerAddresses = await _customerAddressRepository
                .GetWhere(ca => ca.CustomerId == customerId && !ca.IsBlocked, tracking: false)
                .ToListAsync();

            if (customerAddresses.Count == 0)
                return JsonSerializer.Serialize(new ProcessOrderToolResult(false, "Müşterinin en az 1 adresi olmalıdır.", null, null), JsonOptions);

            Guid addressId;
            if (!string.IsNullOrWhiteSpace(args.AddressId) && Guid.TryParse(args.AddressId, out var parsedAddressId))
                addressId = parsedAddressId;
            else
                addressId = (customerAddresses.FirstOrDefault(a => a.IsDefault) ?? customerAddresses.First()).Id;

            // 4. Stok kontrolü - XML feed'den güncel stokları doğrula
            var itemBarcodes = args.Items
                .Where(i => !string.IsNullOrWhiteSpace(i.Barcode))
                .Select(i => i.Barcode!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var xmlStockByBarcode = new Dictionary<string, ProductSearchItem>(StringComparer.OrdinalIgnoreCase);
            if (itemBarcodes.Count > 0)
            {
                // XML feed'den tüm ürünleri tek seferde çek
                var xmlStockResult = await _ticimaxProductService.SearchProductsFromXmlAsync(
                    integrationUserId,
                    new ProductSearchRequest(CompanyId: companyId, MaxResults: 100000));

                if (xmlStockResult.Success && xmlStockResult.Products is { Count: > 0 })
                {
                    foreach (var xp in xmlStockResult.Products)
                    {
                        if (!string.IsNullOrWhiteSpace(xp.Barcode))
                            xmlStockByBarcode.TryAdd(xp.Barcode, xp);
                    }
                }
            }

            var stockErrors = new List<string>();
            foreach (var item in args.Items)
            {
                var qty = item.Quantity ?? 1;
                if (!string.IsNullOrWhiteSpace(item.Barcode)
                    && xmlStockByBarcode.TryGetValue(item.Barcode, out var xmlProduct)
                    && qty > xmlProduct.Stock)
                {
                    stockErrors.Add($"'{xmlProduct.Name}' (Barkod: {item.Barcode}) için yeterli stok yok. Mevcut: {xmlProduct.Stock}, İstenen: {qty}");
                }
            }

            if (stockErrors.Count > 0)
            {
                return JsonSerializer.Serialize(new ProcessOrderToolResult(
                    false,
                    $"Stok yetersiz: {string.Join(" | ", stockErrors)}",
                    null, null), JsonOptions);
            }

            // 5. Onay notunu kaydet
            try
            {
                await _conversationNoteService.CreateAsync(new CreateConversationNoteRequest(
                    ConversationId: conversationId,
                    UserId: userId,
                    CompanyId: companyId,
                    NoteText: $"[SİPARİŞ ONAYI] {args.ConfirmationText}"));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Onay notu kaydedilemedi");
            }

            // 6. Sipariş oluştur
            var now = DateTime.Now;
            var order = new Order
            {
                Id = Guid.NewGuid(),
                IntegrationUserId = integrationUserId,
                CompanyId = companyId,
                UserId = integrationUser?.UserId ?? Guid.Empty,
                CustomerId = customerId,
                ConversationId = conversationId,
                OrderStatusId = OrderStatusSiparisAlindi,
                PaymentTypeId = paymentTypeId.Value,
                AddressId = addressId,
                OrderDate = DateOnly.FromDateTime(now),
                OrderTime = TimeOnly.FromDateTime(now),
                Description = args.Description,
                CurrencyCode = args.CurrencyCode ?? "TRY",
                IsCreatedByAgent = true,
                IsCompleted = false,
                IsCancel = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            var createdOrder = await _orderService.CreateAsync(order);
            _logger.LogInformation("process_order: Sipariş oluşturuldu: OrderId={OrderId}", createdOrder.Id);

            // 7. Ürün kalemlerini ekle
            decimal grandTotal = 0;
            foreach (var item in args.Items)
            {
                if (!Guid.TryParse(item.ProductId, out var productId))
                    continue;

                // ProductId boşsa barkoddan ürünü bul
                if (productId == Guid.Empty)
                {
                    if (string.IsNullOrWhiteSpace(item.Barcode))
                    {
                        return JsonSerializer.Serialize(new ProcessOrderToolResult(
                            false, "Ürün ID'si boş ve barkod belirtilmemiş. Lütfen product_id veya barcode sağlayın.", null, null), JsonOptions);
                    }

                    var productByBarcode = await _productRepository
                        .GetWhere(p => p.Barcode == item.Barcode && p.CompanyId == companyId && p.IsActive, tracking: false)
                        .FirstOrDefaultAsync();

                    if (productByBarcode is null)
                    {
                        return JsonSerializer.Serialize(new ProcessOrderToolResult(
                            false, $"Barkod '{item.Barcode}' ile eşleşen ürün Products tablosunda bulunamadı.", null, null), JsonOptions);
                    }

                    productId = productByBarcode.Id;
                }

                var qty = item.Quantity ?? 1;
                var unitPrice = item.UnitPrice ?? 0;
                var discountRate = item.DiscountRate ?? 0;
                var taxRate = item.TaxRate ?? 0;

                var discountTotal = unitPrice * qty * (discountRate / 100m);
                var priceAfterDiscount = (unitPrice * qty) - discountTotal;
                var taxTotal = priceAfterDiscount * (taxRate / 100m);
                var totalPrice = priceAfterDiscount + taxTotal;

                grandTotal += totalPrice;

                var orderItem = new OrderItem
                {
                    Id = Guid.NewGuid(),
                    OrderId = createdOrder.Id,
                    ProductId = productId,
                    Quantity = qty,
                    UnitPrice = unitPrice,
                    DiscountRate = discountRate,
                    DiscountTotal = discountTotal,
                    TaxRate = taxRate,
                    TaxTotal = taxTotal,
                    TotalPrice = totalPrice,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _orderItemService.CreateAsync(orderItem);
            }

            // 8. Siparişi tamamla
            createdOrder.IsCompleted = true;
            createdOrder.UpdatedDate = DateTime.Now;
            await _orderService.UpdateAsync(createdOrder);

            // 9. Ticimax'e gönder (integrationUserId zaten yukarıda çözüldü)
            var integrationCustomer = await _integrationCustomerService
                .GetByIntegrationUserAndCustomerAsync(integrationUserId, customerId);

            if (integrationCustomer is null)
            {
                var memberResult = await _ticimaxCustomerService
                    .SaveCustomerToTicimaxAsync(integrationUserId, companyId, customerId);

                if (!memberResult.Success)
                    return JsonSerializer.Serialize(new ProcessOrderToolResult(false, $"Ticimax müşteri oluşturulamadı: {memberResult.Message}", createdOrder.Id, null), JsonOptions);
            }

            var ticimaxResult = await _ticimaxOrderService
                .SaveOrderToTicimaxAsync(integrationUserId, companyId, createdOrder.Id);

            _logger.LogInformation("process_order: Ticimax gönderme: OrderId={OrderId}, Success={Success}", createdOrder.Id, ticimaxResult.Success);

            // 10. Sipariş özetini nota kaydet
            if (ticimaxResult.Success)
            {
                try
                {
                    var paymentLabel = paymentTypeId == PaymentTypeHavaleEft ? "Havale/EFT" : "Kapıda Ödeme";
                    var noteLines = new System.Text.StringBuilder();
                    noteLines.AppendLine($"Ticimax Sipariş No: {ticimaxResult.TicimaxOrderNo}");
                    noteLines.AppendLine($"Ödeme Yöntemi: {paymentLabel}");
                    noteLines.AppendLine($"Para Birimi: {args.CurrencyCode ?? "TRY"}");
                    if (!string.IsNullOrWhiteSpace(args.Description))
                        noteLines.AppendLine($"Sipariş Notu: {args.Description}");
                    noteLines.AppendLine($"Genel Toplam: {grandTotal:F2} {args.CurrencyCode ?? "TRY"}");

                    await _conversationNoteService.CreateAsync(new CreateConversationNoteRequest(
                        ConversationId: conversationId,
                        UserId: userId,
                        CompanyId: companyId,
                        NoteText: $"[SİPARİŞ] {noteLines}"));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "process_order: Sipariş notu kaydedilemedi: OrderId={OrderId}", createdOrder.Id);
                }
            }

            return JsonSerializer.Serialize(new ProcessOrderToolResult(
                ticimaxResult.Success,
                ticimaxResult.Success
                    ? $"Sipariş başarıyla oluşturuldu ve Ticimax'e gönderildi. Sipariş No: {ticimaxResult.TicimaxOrderNo}"
                    : $"Sipariş oluşturuldu ancak Ticimax'e gönderilemedi: {ticimaxResult.Message}",
                createdOrder.Id,
                ticimaxResult.TicimaxOrderNo), JsonOptions);
        }

        /// <summary>
        /// Sipariş önizlemesi oluşturur. Müşteri bilgileri, adres, ürünler, stok durumu ve toplam tutarı döner.
        /// Sipariş oluşturulmadan önce müşteriye özet göstermek için kullanılır.
        /// </summary>
        private async Task<string> HandlePreviewOrderAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId, Guid integrationUserId)
        {
            var args = JsonSerializer.Deserialize<PreviewOrderToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null || args.Items is not { Count: > 0 })
                return JsonSerializer.Serialize(new PreviewOrderToolResult(false, "items zorunludur ve en az 1 ürün içermelidir.", null), JsonOptions);

            var paymentLabel = args.PaymentType?.ToLowerInvariant() switch
            {
                "havale" => "Havale/EFT",
                "kapida" => "Kapıda Ödeme",
                _ => "Belirtilmedi"
            };

            var currencyCode = args.CurrencyCode ?? "TRY";

            // 1. Müşteri bilgilerini al
            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
                return JsonSerializer.Serialize(new PreviewOrderToolResult(false, "Müşteri bulunamadı veya aktif değil.", null), JsonOptions);

            var descriptions = await _customerDescriptionService.GetByCustomerIdAsync(customerId);
            var descTr = descriptions.FirstOrDefault(d => d.LangCode == "tr");

            var contacts = await _customerContactRepository
                .GetWhere(c => c.CustomerId == customerId && !c.IsBlocked, tracking: false)
                .Include(c => c.ContactType)
                .ToListAsync();

            var phone = contacts.FirstOrDefault(c => c.ContactTypeId == ContactTypeTelefon)?.Value;
            var email = contacts.FirstOrDefault(c => c.ContactTypeId == ContactTypeEposta)?.Value;

            var customerInfo = new PreviewCustomerInfo(
                FirstName: descTr?.FirstName,
                LastName: descTr?.LastName,
                Phone: phone,
                Email: email,
                PlatformUsername: customer.PlatformUsername);

            // 2. Adres bilgisini al
            PreviewAddressInfo? addressInfo = null;
            var customerAddresses = await _customerAddressRepository
                .GetWhere(a => a.CustomerId == customerId && !a.IsBlocked, tracking: false)
                .Include(a => a.City)
                .Include(a => a.District)
                .ToListAsync();

            if (customerAddresses.Count > 0)
            {
                Domain.Entities.CustomerAddress? selectedAddress = null;

                if (!string.IsNullOrWhiteSpace(args.AddressId) && Guid.TryParse(args.AddressId, out var parsedAddressId))
                    selectedAddress = customerAddresses.FirstOrDefault(a => a.Id == parsedAddressId);

                selectedAddress ??= customerAddresses.FirstOrDefault(a => a.IsDefault) ?? customerAddresses[0];

                addressInfo = new PreviewAddressInfo(
                    AddressId: selectedAddress.Id,
                    CityName: selectedAddress.City?.Name,
                    DistrictName: selectedAddress.District?.Name,
                    AddressLine: selectedAddress.AddressLine,
                    PostalCode: selectedAddress.PostalCode);
            }

            // 3. Stok bilgilerini XML feed'den al
            var itemBarcodes = args.Items
                .Where(i => !string.IsNullOrWhiteSpace(i.Barcode))
                .Select(i => i.Barcode!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var xmlStockByBarcode = new Dictionary<string, ProductSearchItem>(StringComparer.OrdinalIgnoreCase);
            if (itemBarcodes.Count > 0)
            {
                var xmlResult = await _ticimaxProductService.SearchProductsFromXmlAsync(
                    integrationUserId,
                    new ProductSearchRequest(CompanyId: companyId, MaxResults: 100000));

                if (xmlResult.Success && xmlResult.Products is { Count: > 0 })
                {
                    foreach (var xp in xmlResult.Products)
                    {
                        if (!string.IsNullOrWhiteSpace(xp.Barcode))
                            xmlStockByBarcode.TryAdd(xp.Barcode, xp);
                    }
                }
            }

            // 4. Satır kalemlerini hesapla
            var lineItems = new List<PreviewOrderLineItem>();
            decimal subTotal = 0;
            decimal totalDiscount = 0;
            decimal totalTax = 0;

            foreach (var item in args.Items)
            {
                var qty = item.Quantity ?? 1;
                var unitPrice = item.UnitPrice ?? 0;
                var discountRate = item.DiscountRate ?? 0;
                var taxRate = item.TaxRate ?? 0;

                var discountTotal = unitPrice * qty * (discountRate / 100m);
                var priceAfterDiscount = (unitPrice * qty) - discountTotal;
                var taxTotal = priceAfterDiscount * (taxRate / 100m);
                var lineTotal = priceAfterDiscount + taxTotal;

                // Stok kontrolü
                int availableStock = 0;
                var resolvedName = item.Name;

                if (!string.IsNullOrWhiteSpace(item.Barcode) && xmlStockByBarcode.TryGetValue(item.Barcode, out var xmlProduct))
                {
                    availableStock = xmlProduct.Stock;
                    if (string.IsNullOrWhiteSpace(resolvedName))
                        resolvedName = xmlProduct.Name;
                }

                lineItems.Add(new PreviewOrderLineItem(
                    ProductId: item.ProductId,
                    Barcode: item.Barcode,
                    Name: resolvedName,
                    Quantity: qty,
                    UnitPrice: unitPrice,
                    DiscountRate: discountRate,
                    DiscountTotal: discountTotal,
                    TaxRate: taxRate,
                    TaxTotal: taxTotal,
                    LineTotal: lineTotal,
                    AvailableStock: availableStock,
                    InStock: qty <= availableStock));

                subTotal += unitPrice * qty;
                totalDiscount += discountTotal;
                totalTax += taxTotal;
            }

            var grandTotal = subTotal - totalDiscount + totalTax;

            var summary = new PreviewOrderSummary(
                Customer: customerInfo,
                DeliveryAddress: addressInfo,
                PaymentType: paymentLabel,
                CurrencyCode: currencyCode,
                Items: lineItems,
                SubTotal: subTotal,
                TotalDiscount: totalDiscount,
                TotalTax: totalTax,
                GrandTotal: grandTotal);

            _logger.LogInformation(
                "Sipariş önizlemesi oluşturuldu: CustomerId={CustomerId}, ItemCount={ItemCount}, GrandTotal={GrandTotal}",
                customerId, lineItems.Count, grandTotal);

            return JsonSerializer.Serialize(new PreviewOrderToolResult(true, null, summary), JsonOptions);
        }

        /// <summary>
        /// Firmanın aktif aboneliğindeki UsedMessageCount'u artırır, RemainMessageCount'u azaltır.
        /// Aktif abonelik bulunamazsa sessizce atlar.
        /// </summary>
        private async Task IncrementSubscriptionUsageAsync(Guid companyId)
        {
            var subscription = await _subscriptionRepository
                .GetWhere(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled, tracking: true)
                .FirstOrDefaultAsync();

            if (subscription is null)
                return;

            subscription.UsedMessageCount++;
            subscription.RemainMessageCount = Math.Max(0, subscription.RemainMessageCount - 1);
            _subscriptionRepository.Update(subscription);
            await _subscriptionRepository.SaveChangesAsync();
        }

        /// <summary>
        /// Conversation'dan gelen integrationUserId öncelikli, bulunamazsa companyId'ye göre ilk aktif kullanıcıyı döner.
        /// </summary>
        private async Task<Guid?> ResolveIntegrationUserIdAsync(Guid companyId, Guid? integrationUserId)
        {
            // Conversation'dan gelen integrationUserId varsa ve aktifse kullan
            if (integrationUserId.HasValue)
            {
                var user = await _integrationUserRepository
                    .GetWhere(iu => iu.Id == integrationUserId.Value && !iu.IsBlocked, tracking: false)
                    .FirstOrDefaultAsync();

                if (user is not null)
                    return user.Id;
            }

            // Fallback: companyId'ye göre ilk aktif IntegrationUser
            var fallbackUser = await _integrationUserRepository
                .GetWhere(iu => iu.CompanyId == companyId && !iu.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            return fallbackUser?.Id;
        }

        private async Task<string> HandleGetOrderDetailsAsync(OpenAiToolCall toolCall, Guid companyId, Guid? conversationIntegrationUserId)
        {
            var args = JsonSerializer.Deserialize<GetOrderDetailsToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            int? ticimaxOrderId = null;
            if (!string.IsNullOrWhiteSpace(args?.TicimaxOrderId) && int.TryParse(args.TicimaxOrderId, out var parsedId))
                ticimaxOrderId = parsedId;

            if (ticimaxOrderId is null or <= 0 && string.IsNullOrWhiteSpace(args?.TicimaxOrderNo))
                return JsonSerializer.Serialize(new ToolResult(false, "ticimax_order_id veya ticimax_order_no zorunludur."), JsonOptions);

            var resolvedIntegrationUserId = await ResolveIntegrationUserIdAsync(companyId, conversationIntegrationUserId);

            if (resolvedIntegrationUserId is null)
                return JsonSerializer.Serialize(new ToolResult(false, "Bu firmaya ait aktif IntegrationUser bulunamadı."), JsonOptions);

            var result = await _ticimaxOrderService.GetOrderFromTicimaxAsync(
                resolvedIntegrationUserId.Value,
                companyId,
                ticimaxOrderId,
                args?.TicimaxOrderNo);

            _logger.LogInformation("Ticimax sipariş sorgulandı: OrderId={OrderId}, OrderNo={OrderNo}, Success={Success}, Message={Message}",
                ticimaxOrderId, args?.TicimaxOrderNo, result.Success, result.Message);

            return JsonSerializer.Serialize(result, JsonOptions);
        }

        private async Task<string> HandleTicimaxSendOrderAsync(OpenAiToolCall toolCall, Guid companyId, Guid conversationId, Guid userId, Guid? conversationIntegrationUserId)
        {
            var args = JsonSerializer.Deserialize<TicimaxSendOrderToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null || !Guid.TryParse(args.OrderId, out var orderId))
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(false, "order_id zorunludur ve geçerli GUID formatında olmalıdır.", null, null, null), JsonOptions);
            }

            // Conversation'dan gelen integrationUserId'yi kullan, yoksa fallback olarak companyId'ye göre bul
            var resolvedIntegrationUserId = await ResolveIntegrationUserIdAsync(companyId, conversationIntegrationUserId);

            if (resolvedIntegrationUserId is null)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(false, "Bu firmaya ait aktif IntegrationUser bulunamadı.", null, null, null), JsonOptions);
            }

            var integrationUserId = resolvedIntegrationUserId.Value;

            var order = await _orderService.GetByIdAsync(orderId);
            if (order is null)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(false, "Sipariş bulunamadı.", null, null, null), JsonOptions);
            }

            if (order.CompanyId != companyId)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(false, "Bu sipariş bu firmaya ait değil.", null, null, null), JsonOptions);
            }

            if (!order.IsCompleted)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(false, "Sipariş henüz tamamlanmamış.", null, null, new[] { "complete_order" }), JsonOptions);
            }

            if (order.IsCancel)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(false, "İptal edilmiş sipariş gönderilemez.", null, null, null), JsonOptions);
            }

            // IntegrationCustomer kontrolü - yoksa oluştur
            var integrationCustomer = await _integrationCustomerService.GetByIntegrationUserAndCustomerAsync(integrationUserId, order.CustomerId);
            if (integrationCustomer is null)
            {
                _logger.LogInformation("IntegrationCustomer bulunamadı, Ticimax'te oluşturuluyor: IntegrationUserId={IntegrationUserId}", integrationUserId);

                var memberResult = await _ticimaxCustomerService.SaveCustomerToTicimaxAsync(integrationUserId, companyId, order.CustomerId);

                if (!memberResult.Success)
                {
                    return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(false, $"Ticimax'te müşteri oluşturulamadı: {memberResult.Message}", null, null, null), JsonOptions);
                }

                _logger.LogInformation("Ticimax'te müşteri oluşturuldu: TicimaxCustomerId={TicimaxCustomerId}", memberResult.TicimaxCustomerId);
            }

            var result = await _ticimaxOrderService.SaveOrderToTicimaxAsync(integrationUserId, companyId, orderId);

            _logger.LogInformation("Ticimax sipariş gönderme: OrderId={OrderId}, TicimaxOrderId={TicimaxOrderId}, Success={Success}",
                orderId, result.TicimaxOrderId, result.Success);

            if (result.Success)
            {
                // Sipariş ve kalemlerini konuşma notuna kaydet
                try
                {
                    var orderItems = await _orderItemService.GetByOrderIdAsync(orderId);

                    var paymentLabel = order.PaymentTypeId == PaymentTypeHavaleEft ? "Havale/EFT" : "Kapıda Ödeme";
                    var lines = new System.Text.StringBuilder();
                    lines.AppendLine($"Ticimax Sipariş No: {result.TicimaxOrderNo}");
                    lines.AppendLine($"Ödeme Yöntemi: {paymentLabel}");
                    lines.AppendLine($"Para Birimi: {order.CurrencyCode}");
                    if (!string.IsNullOrWhiteSpace(order.Description))
                        lines.AppendLine($"Sipariş Notu: {order.Description}");
                    lines.AppendLine("--- Ürünler ---");

                    decimal grandTotal = 0;
                    foreach (var item in orderItems)
                    {
                        lines.AppendLine($"- Ürün ID: {item.ProductId} | Adet: {item.Quantity} | Birim Fiyat: {item.UnitPrice:F2} | Toplam: {item.TotalPrice:F2} {order.CurrencyCode}");
                        grandTotal += item.TotalPrice;
                    }
                    lines.AppendLine($"Genel Toplam: {grandTotal:F2} {order.CurrencyCode}");

                    var noteRequest = new CreateConversationNoteRequest(
                        ConversationId: conversationId,
                        UserId: userId,
                        CompanyId: companyId,
                        NoteText: $"[SİPARİŞ] {lines}");

                    await _conversationNoteService.CreateAsync(noteRequest);
                    _logger.LogInformation("Sipariş notu kaydedildi: OrderId={OrderId}", orderId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Sipariş notu kaydedilemedi: OrderId={OrderId}", orderId);
                }
            }

            return JsonSerializer.Serialize(new TicimaxSendOrderToolResult(result.Success, result.Message, result.TicimaxOrderId, result.TicimaxOrderNo, null), JsonOptions);
        }

        private async Task<string> HandleAddConversationNoteAsync(OpenAiToolCall toolCall, Guid companyId, Guid conversationId, Guid userId, Guid customerId)
        {
            var args = JsonSerializer.Deserialize<AddConversationNoteToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null || string.IsNullOrWhiteSpace(args.NoteText))
            {
                return JsonSerializer.Serialize(new ToolResult(false, "note_text zorunludur."), JsonOptions);
            }

            var noteTypeUpper = args.NoteType?.ToUpperInvariant();
            var noteTypeLabel = noteTypeUpper switch
            {
                "CUSTOMER_NAME" => "[MÜŞTERİ ADI]",
                "CUSTOMER LIKED PRODUCT" => "[BEĞENİLEN ÜRÜN]",
                "ADDRESS" => "[ADRES]",
                "CONTACT" => "[İLETİŞİM]",
                "PAYMENT" => "[ÖDEME]",
                "ORDER_CONFIRMED" => "[SİPARİŞ ONAYI]",
                _ => "[NOT]"
            };

            var fullNoteText = $"{noteTypeLabel} {args.NoteText}";

            // Aynı not daha önce kaydedilmiş mi kontrol et
            var existingNotes = await _conversationNoteService.GetByConversationIdAsync(conversationId);
            var duplicateNote = existingNotes.FirstOrDefault(n =>
                string.Equals(n.NoteText, fullNoteText, StringComparison.OrdinalIgnoreCase));

            if (duplicateNote is not null)
            {
                _logger.LogInformation("Aynı not zaten mevcut: NoteId={NoteId}", duplicateNote.Id);
                return JsonSerializer.Serialize(new ToolResultWithId(true, "Bu not zaten kayıtlı.", duplicateNote.Id), JsonOptions);
            }

            var noteRequest = new CreateConversationNoteRequest(
                ConversationId: conversationId,
                UserId: userId,
                CompanyId: companyId,
                NoteText: fullNoteText);

            var noteResult = await _conversationNoteService.CreateAsync(noteRequest);

            _logger.LogInformation("Konuşma notu eklendi: NoteId={NoteId}", noteResult.Id);

            // CUSTOMER_NAME tipinde ise CustomerDescription'a da kaydet
            Guid? customerDescriptionId = null;
            if (noteTypeUpper == "CUSTOMER_NAME" && customerId != Guid.Empty)
            {
                try
                {
                    var nameParts = args.NoteText.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    var firstName = nameParts.Length > 0 ? nameParts[0] : args.NoteText.Trim();
                    var lastName = nameParts.Length > 1 ? nameParts[1] : null;

                    var existingDescriptions = await _customerDescriptionService.GetByCustomerIdAsync(customerId);
                    var existingTr = existingDescriptions.FirstOrDefault(d => d.LangCode == "tr");

                    if (existingTr is not null)
                    {
                        await _customerDescriptionService.UpdateAsync(existingTr.Id, new UpdateCustomerDescriptionRequest(
                            CustomerId: customerId,
                            LangCode: "tr",
                            FirstName: firstName,
                            LastName: lastName,
                            Description: existingTr.Description,
                            TaxNumber: existingTr.TaxNumber,
                            TaxOfficeCode: existingTr.TaxOfficeCode,
                            IsIndividualCustomer: existingTr.IsIndividualCustomer,
                            IdentityNumber: existingTr.IdentityNumber));
                        customerDescriptionId = existingTr.Id;
                    }
                    else
                    {
                        var descResult = await _customerDescriptionService.CreateAsync(new CreateCustomerDescriptionRequest(
                            CustomerId: customerId,
                            LangCode: "tr",
                            FirstName: firstName,
                            LastName: lastName,
                            Description: null,
                            TaxNumber: null,
                            TaxOfficeCode: null,
                            IsIndividualCustomer: false,
                            IdentityNumber: null));
                        customerDescriptionId = descResult.Id;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "CustomerDescription kaydetme hatası: CustomerId={CustomerId}", customerId);
                }
            }

            return JsonSerializer.Serialize(new AddConversationNoteToolResult(true, "Not başarıyla kaydedildi.", noteResult.Id, customerDescriptionId), JsonOptions);
        }

        /// <summary>
        /// Tool sonucu JSON'ından ürün adı ve image_url çiftlerini çıkarır.
        /// </summary>
        private static void ExtractProductImagesFromJson(string json, List<(string Name, string ImageUrl)> productImages)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                ExtractProductImagesFromElement(doc.RootElement, productImages);
            }
            catch
            {
                // JSON parse hatası → sessizce atla
            }
        }

        private static void ExtractProductImagesFromElement(JsonElement element, List<(string Name, string ImageUrl)> productImages)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    if (element.TryGetProperty("name", out var nameProp)
                        && nameProp.ValueKind == JsonValueKind.String
                        && element.TryGetProperty("image_url", out var urlProp)
                        && urlProp.ValueKind == JsonValueKind.String)
                    {
                        var name = nameProp.GetString();
                        var url = urlProp.GetString();
                        if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(url))
                            productImages.Add((name, url));
                    }
                    foreach (var prop in element.EnumerateObject())
                        ExtractProductImagesFromElement(prop.Value, productImages);
                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                        ExtractProductImagesFromElement(item, productImages);
                    break;
            }
        }

        private async Task<string> HandleEscalateToHumanAsync(OpenAiToolCall toolCall, Guid conversationId, Guid companyId, Guid userId)
        {
            var args = JsonSerializer.Deserialize<EscalateToHumanToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            var conversation = await _conversationRepository
                .GetWhere(c => c.Id == conversationId, tracking: true)
                .FirstOrDefaultAsync();

            if (conversation is null)
            {
                return JsonSerializer.Serialize(new EscalateToHumanToolResult(false, "Konuşma bulunamadı."), JsonOptions);
            }

            if (conversation.IsEscalateToHuman)
            {
                return JsonSerializer.Serialize(new EscalateToHumanToolResult(true, "Konuşma zaten bir satış temsilcisine aktarılmıştır."), JsonOptions);
            }

            conversation.IsEscalateToHuman = true;
            conversation.UpdatedDate = DateTime.Now;
            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();

            // Devir sebebini konuşma notuna kaydet
            var reasonText = !string.IsNullOrWhiteSpace(args?.Reason) ? args.Reason : "Müşteri talebi";
            try
            {
                await _conversationNoteService.CreateAsync(new CreateConversationNoteRequest(
                    ConversationId: conversationId,
                    UserId: userId,
                    CompanyId: companyId,
                    NoteText: $"[İNSANA DEVİR] {reasonText}"));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Devir notu kaydedilemedi: ConversationId={ConversationId}", conversationId);
            }

            _logger.LogInformation(
                "Konuşma insana devredildi: ConversationId={ConversationId}, Reason={Reason}",
                conversationId, reasonText);

            return JsonSerializer.Serialize(
                new EscalateToHumanToolResult(true, "Konuşma bir başka satış temsilcimize aktarılıyor, lütfen bekleyiniz."),
                JsonOptions);
        }

            }
        }
