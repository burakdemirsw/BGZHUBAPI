using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Repositories;
using Application.Services;
using Application.DTOs.Ai;
using Application.DTOs.CustomerAddress;
using Application.DTOs.IntegrationCustomer;
using Application.DTOs.ConversationNote;
using Application.DTOs.CustomerDescription;
using Application.DTOs.CustomerContact;
using Application.DTOs.Message;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using ExternalServices.Ticimax.Customer;
using ExternalServices.Ticimax.Order;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// AI Chat servisi - OpenAI entegrasyonu ile müşteri mesajlarına yanıt üretir.
    /// </summary>
    public class AiChatService : IAiChatService
    {
        private readonly IAiProviderRepository _providerRepository;
        private readonly IAiProviderSettingRepository _providerSettingRepository;
        private readonly IPromptRepository _promptRepository;
        private readonly IChatHistoryService _chatHistoryService;
        private readonly IMessageService _messageService;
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

        private const int MaxChatHistory = 50;
        private const int MaxToolCalls = 5;
        private const string ProductSearchToolName = "search_products";
        private const string ImageSearchToolName = "search_products_by_image";
        private const string AddCustomerNameToolName = "add_customer_name";
        private const string AddCustomerAddressToolName = "add_customer_address";
        private const string GetCustomerToolName = "get_customer";
        private const string CreateOrderToolName = "create_order";
        private const string AddOrderItemToolName = "add_order_item";
        private const string CompleteOrderToolName = "complete_order";
        private const string TicimaxSendOrderToolName = "ticimax_send_order";
        private const string AddConversationNoteToolName = "add_conversation_note";
        private const string AddCustomerContactToolName = "add_customer_contact";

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
            IAiProviderRepository providerRepository,
            IAiProviderSettingRepository providerSettingRepository,
            IPromptRepository promptRepository,
            IChatHistoryService chatHistoryService,
            IMessageService messageService,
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
            IConversationRepository conversationRepository)
        {
            _providerRepository = providerRepository;
            _providerSettingRepository = providerSettingRepository;
            _promptRepository = promptRepository;
            _chatHistoryService = chatHistoryService;
            _messageService = messageService;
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
        }

        public async Task<AiChatResponse> SendMessageAsync(AiChatRequest request)
        {
            try
            {
                // 1. OpenAI Provider'ı bul
                var provider = await _providerRepository
                    .GetWhere(p => p.FirmDescription.Contains("Open AI") && !p.IsBlocked, tracking: false)
                    .FirstOrDefaultAsync();

                if (provider is null)
                {
                    return new AiChatResponse(false, null, "Open AI provider bulunamadı.", null, null, null, null, null);
                }

                // 2. Ayarları çek (ApiKey, Temperature, TopP)
                var settings = await GetProviderSettingsAsync(provider.Id);

                if (string.IsNullOrEmpty(settings.ApiKey))
                {
                    return new AiChatResponse(false, null, "Open AI API Key bulunamadı.", null, null, null, null, null);
                }

                // 3. Promptları al (companyId'ye göre, order'a göre sıralı)
                var prompts = await _promptRepository
                    .GetWhere(p => p.CompanyId == request.CompanyId, tracking: false)
                    .OrderBy(p => p.Order)
                    .ToListAsync();

                // 4. Chat geçmişini al (Messages + AiMessages + ConversationNotes birleşik)
                var chatHistory = await _chatHistoryService.GetChatHistoryAsync(request.ConversationId, MaxChatHistory);

                // 5. Son kullanıcı mesajının ID'sini al
                var userMessageId = chatHistory
                    .LastOrDefault(h => h.ItemType == ChatHistoryItemType.Message && h.Source?.ToLowerInvariant() == nameof(AiMessageSource.user))
                    ?.Id;

                // 6. OpenAI mesajlarını hazırla (File ve FileType dahil)
                var openAiMessages = BuildOpenAiMessages(prompts, chatHistory, request.Message, request.File, request.FileType);

                // 7. OpenAI'a gönder (tool call desteği ile)
                var toolDefinitions = GetToolDefinitions();
                var logContext = new AiRequestLogContext(request.CompanyId, request.UserId, request.ConversationId, request.AssistantId);
                var openAiResult = await _openAiClientService.SendChatCompletionAsync(settings.ApiKey, openAiMessages, settings.Temperature, settings.TopP, toolDefinitions, logContext);

                if (!openAiResult.Success)
                {
                    return new AiChatResponse(false, null, openAiResult.Error, null, null, null, null, null, userMessageId);
                }

                // 8. Tool call varsa işle
                int totalInputTokens = openAiResult.InputTokens ?? 0;
                int totalOutputTokens = openAiResult.OutputTokens ?? 0;
                decimal totalCost = openAiResult.CostUsd ?? 0;
                string? finalResponse = openAiResult.Response;

                if (openAiResult.ToolCalls is { Count: > 0 })
                {
                    var toolCalls = openAiResult.ToolCalls.Count > MaxToolCalls
                        ? openAiResult.ToolCalls.Take(MaxToolCalls).ToList()
                        : openAiResult.ToolCalls;

                    _logger.LogInformation("Tool call tespit edildi: {Count} adet (limit: {Max})", openAiResult.ToolCalls.Count, MaxToolCalls);

                    // Assistant mesajını tool_calls ile ekle
                    openAiMessages.Add(new OpenAiChatMessage
                    {
                        Role = "assistant",
                        Content = openAiResult.Response,
                        ToolCalls = toolCalls
                    });

                    // Her tool call için sonucu al ve mesajlara ekle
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

                        var toolResult = await HandleToolCallAsync(toolCall, request.CompanyId, request.ConversationId, request.UserId ?? Guid.Empty);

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

                        openAiMessages.Add(new OpenAiChatMessage
                        {
                            Role = "tool",
                            Content = toolResult,
                            ToolCallId = toolCall.Id
                        });

                        _logger.LogInformation("Tool call işlendi ve kaydedildi: {ToolName}, CallId={CallId}",
                            toolCall.Function?.Name, toolCall.Id);
                    }

                    // OpenAI'a tekrar gönder (tool sonuçları ile)
                    var followUpResult = await _openAiClientService.SendChatCompletionAsync(settings.ApiKey, openAiMessages, settings.Temperature, settings.TopP, tools: null, logContext);

                    if (!followUpResult.Success)
                    {
                        return new AiChatResponse(false, null, followUpResult.Error, null, null, null, null, null, userMessageId);
                    }

                    finalResponse = followUpResult.Response;
                    totalInputTokens += followUpResult.InputTokens ?? 0;
                    totalOutputTokens += followUpResult.OutputTokens ?? 0;
                    totalCost += followUpResult.CostUsd ?? 0;
                }

                // 9. AI yanıtını Messages tablosuna kaydet
                var assistantMessage = await _messageService.CreateAsync(new CreateMessageRequest(
                    ConversationId: request.ConversationId,
                    PlatformMessageId: null,
                    MessageContent: finalResponse,
                    File: null,
                    FileType: null,
                    StoryUrl: null,
                    Source: nameof(AiMessageSource.assistant),
                    CreatedUserId: request.UserId));

                // 10. AiMessages tablosuna kaydet (toplam token bilgileri ile)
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

                // Color ile LIKE (contains)
                if (!string.IsNullOrWhiteSpace(request.Color))
                {
                    var colorTerm = request.Color.ToLowerInvariant();
                    query = query.Where(p => p.Color != null && p.Color.ToLower().Contains(colorTerm));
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
                        p.ProductUrl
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

        private async Task<AiProviderSettings> GetProviderSettingsAsync(Guid providerId)
        {
            var providerSettings = await _providerSettingRepository
                .GetWhere(ps => ps.AiProviderId == providerId, tracking: false)
                .Include(ps => ps.AiSetting)
                .ToListAsync();

            var settings = new AiProviderSettings();

            foreach (var ps in providerSettings)
            {
                var settingName = ps.AiSetting?.SettingDescription?.ToLowerInvariant() ?? "";
                var value = ps.AiSetting?.Value;

                if (settingName.Contains("apikey") || settingName.Contains("api_key") || settingName.Contains("key"))
                {
                    settings.ApiKey = value;
                }
                else if (settingName.Contains("temperature"))
                {
                    if (decimal.TryParse(value, out var temp))
                        settings.Temperature = temp;
                }
                else if (settingName.Contains("top_p") || settingName.Contains("topp"))
                {
                    if (decimal.TryParse(value, out var topP))
                        settings.TopP = topP;
                }
            }

            return settings;
        }

        private async Task<string> HandleToolCallAsync(OpenAiToolCall toolCall, Guid companyId, Guid conversationId, Guid userId)
        {
            var toolName = toolCall.Function?.Name;

            // ConversationId'den customerId'yi çöz
            var conversation = await _conversationRepository
                .GetWhere(c => c.Id == conversationId, tracking: false)
                .FirstOrDefaultAsync();

            var customerId = conversation?.CustomerId ?? Guid.Empty;

            try
            {
                return toolName switch
                {
                    ProductSearchToolName => await HandleProductSearchAsync(toolCall, companyId),
                    ImageSearchToolName => await HandleImageSearchAsync(toolCall, companyId),
                    AddCustomerNameToolName => await HandleAddCustomerNameAsync(toolCall, companyId, customerId),
                    AddCustomerAddressToolName => await HandleAddCustomerAddressAsync(toolCall, customerId),
                    AddCustomerContactToolName => await HandleAddCustomerContactAsync(toolCall, companyId, customerId),
                    GetCustomerToolName => await HandleGetCustomerAsync(toolCall, companyId, customerId),
                    CreateOrderToolName => await HandleCreateOrderAsync(toolCall, companyId, customerId),
                    AddOrderItemToolName => await HandleAddOrderItemAsync(toolCall),
                    CompleteOrderToolName => await HandleCompleteOrderAsync(toolCall, companyId),
                    TicimaxSendOrderToolName => await HandleTicimaxSendOrderAsync(toolCall, companyId),
                    AddConversationNoteToolName => await HandleAddConversationNoteAsync(toolCall, companyId, conversationId, userId, customerId),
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

        private async Task<string> HandleProductSearchAsync(OpenAiToolCall toolCall, Guid companyId)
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

            var result = await SearchProductsAsync(searchRequest);

            return JsonSerializer.Serialize(result, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });
        }

        private async Task<string> HandleImageSearchAsync(OpenAiToolCall toolCall, Guid companyId)
        {
            var args = JsonSerializer.Deserialize<ImageSearchToolArgs>(
                toolCall.Function?.Arguments ?? "{}",
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }
            );

            if (string.IsNullOrWhiteSpace(args?.ImageUrl))
            {
                return JsonSerializer.Serialize(new { error = "Resim URL'i gerekli." });
            }

            _logger.LogInformation("Görsel arama başlatılıyor: {ImageUrl}", args.ImageUrl);

            // 1. Resimden embedding üret
            float[] embedding;
            try
            {
                embedding = await _embeddingService.GenerateEmbeddingFromUrlAsync(args.ImageUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Embedding üretme hatası: {ImageUrl}", args.ImageUrl);
                return JsonSerializer.Serialize(new { error = $"Resim işlenemedi: {ex.Message}" });
            }

            // 2. Qdrant'ta benzer ürünleri ara
            var topK = args?.MaxResults ?? 10;
            var minSimilarity = args?.MinSimilarity ?? 0.7f;

            var similarProducts = await _vectorSearchService.SearchSimilarAsync(
                embedding,
                topK,
                minSimilarity);

            var productIds = similarProducts.Select(sp => sp.ProductId).ToList();

            if (productIds.Count == 0)
            {
                _logger.LogInformation("Benzer ürün bulunamadı: {ImageUrl}", args.ImageUrl);
                return JsonSerializer.Serialize(new ImageSearchResult(true, null, [], "Benzer ürün bulunamadı."));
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
                    p.ProductUrl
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
                args.ImageUrl, scoredProducts.Count);

            return JsonSerializer.Serialize(
                new ImageSearchResult(true, null, scoredProducts, null),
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
                Description: null));

            _logger.LogInformation("CustomerDescription oluşturuldu: Id={Id}, CustomerId={CustomerId}", descResult.Id, customerId);
            return JsonSerializer.Serialize(new ToolResultWithId(true, "Müşteri ad-soyad bilgisi başarıyla kaydedildi.", descResult.Id), JsonOptions);
        }

        private async Task<string> HandleAddCustomerAddressAsync(OpenAiToolCall toolCall, Guid customerId)
        {
            var args = JsonSerializer.Deserialize<AddCustomerAddressToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, "Parametreler okunamadı."), JsonOptions);
            }

            if (string.IsNullOrWhiteSpace(args.City) || string.IsNullOrWhiteSpace(args.AddressLine))
            {
                return JsonSerializer.Serialize(new ToolResult(false, "city ve address_line zorunludur."), JsonOptions);
            }

            // Şehri bul (Türkiye'ye bağlı)
            var cityName = args.City.ToLowerInvariant();
            var city = await _cityRepository
                .GetWhere(c => !c.IsBlocked && c.CountryId == CountryTurkiye && c.Name.ToLower().Contains(cityName), tracking: false)
                .FirstOrDefaultAsync();

            if (city is null)
            {
                return JsonSerializer.Serialize(new ToolResult(false, $"'{args.City}' adlı şehir Türkiye'de bulunamadı."), JsonOptions);
            }

            // İlçeyi bul (opsiyonel)
            Guid? districtId = null;
            if (!string.IsNullOrWhiteSpace(args.District))
            {
                var districtName = args.District.ToLowerInvariant();
                var district = await _districtRepository
                    .GetWhere(d => !d.IsBlocked && d.CityId == city.Id && d.Name.ToLower().Contains(districtName), tracking: false)
                    .FirstOrDefaultAsync();

                if (district is not null)
                {
                    districtId = district.Id;
                }
                else
                {
                    _logger.LogWarning("İlçe bulunamadı: District={District}, City={City}", args.District, args.City);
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

            return JsonSerializer.Serialize(new GetCustomerResult(true, "Müşteri bilgileri başarıyla alındı.", customerData), JsonOptions);
        }

        private async Task<string> HandleCreateOrderAsync(OpenAiToolCall toolCall, Guid companyId, Guid customerId)
        {
            var args = JsonSerializer.Deserialize<CreateOrderToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null ||
                !Guid.TryParse(args.IntegrationUserId, out var integrationUserId) ||
                !Guid.TryParse(args.UserId, out var userId))
            {
                return JsonSerializer.Serialize(new CreateOrderResult(false, "integration_user_id ve user_id zorunludur ve geçerli GUID formatında olmalıdır.", null, null), JsonOptions);
            }

            var paymentTypeId = args.PaymentType?.ToLowerInvariant() switch
            {
                "havale" or "eft" or "havale/eft" => PaymentTypeHavaleEft,
                "kapida" or "kapıda" or "kapida odeme" or "kapıda ödeme" => PaymentTypeKapidaOdeme,
                _ => PaymentTypeKapidaOdeme
            };

            var customer = await _customerRepository
                .GetWhere(c => c.Id == customerId && c.CompanyId == companyId && c.Status == 1, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
            {
                return JsonSerializer.Serialize(new CreateOrderResult(false, "Müşteri bulunamadı veya aktif değil.", null, new[] { "add_customer_name" }), JsonOptions);
            }

            var customerAddresses = await _customerAddressRepository
                .GetWhere(ca => ca.CustomerId == customerId && !ca.IsBlocked, tracking: false)
                .ToListAsync();

            if (customerAddresses.Count == 0)
            {
                return JsonSerializer.Serialize(new CreateOrderResult(false, "Müşterinin en az 1 adresi olmalıdır.", null, new[] { "add_customer_address" }), JsonOptions);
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

            var now = DateTime.UtcNow;
            var order = new Order
            {
                Id = Guid.NewGuid(),
                IntegrationUserId = integrationUserId,
                CompanyId = companyId,
                UserId = userId,
                CustomerId = customerId,
                OrderStatusId = OrderStatusSiparisAlindi,
                PaymentTypeId = paymentTypeId,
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
            return JsonSerializer.Serialize(new CreateOrderResult(true, "Sipariş başarıyla oluşturuldu.", result.Id, null), JsonOptions);
        }

        private async Task<string> HandleAddOrderItemAsync(OpenAiToolCall toolCall)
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

            var discountTotal = unitPrice * quantity * (discountRate / 100m);
            var priceAfterDiscount = (unitPrice * quantity) - discountTotal;
            var taxTotal = priceAfterDiscount * (taxRate / 100m);
            var totalPrice = priceAfterDiscount + taxTotal;

            var now = DateTime.UtcNow;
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
                return JsonSerializer.Serialize(new CompleteOrderResult(false, "order_id zorunludur ve geçerli GUID formatında olmalıdır.", null, false), JsonOptions);
            }

            var order = await _orderService.GetByIdAsync(orderId);
            if (order is null)
            {
                return JsonSerializer.Serialize(new CompleteOrderResult(false, "Sipariş bulunamadı.", null, false), JsonOptions);
            }

            if (order.CompanyId != companyId)
            {
                return JsonSerializer.Serialize(new CompleteOrderResult(false, "Bu sipariş bu firmaya ait değil.", null, false), JsonOptions);
            }

            if (order.IsCompleted)
            {
                return JsonSerializer.Serialize(new CompleteOrderResult(true, "Sipariş zaten tamamlanmış.", orderId, true), JsonOptions);
            }

            if (order.IsCancel)
            {
                return JsonSerializer.Serialize(new CompleteOrderResult(false, "İptal edilmiş sipariş tamamlanamaz.", null, false), JsonOptions);
            }

            var integrationUser = await _integrationUserRepository
                .GetWhere(iu => iu.Id == order.IntegrationUserId && !iu.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (integrationUser is null)
            {
                return JsonSerializer.Serialize(new CompleteOrderResult(false, "IntegrationUser bulunamadı.", null, false), JsonOptions);
            }

            order.IsCompleted = true;
            order.UpdatedDate = DateTime.UtcNow;
            await _orderService.UpdateAsync(order);

            _logger.LogInformation("Sipariş tamamlandı: OrderId={OrderId}, CompanyId={CompanyId}", orderId, companyId);
            return JsonSerializer.Serialize(new CompleteOrderResult(true, "Sipariş başarıyla tamamlandı.", orderId, true), JsonOptions);
        }

        private async Task<string> HandleTicimaxSendOrderAsync(OpenAiToolCall toolCall, Guid companyId)
        {
            var args = JsonSerializer.Deserialize<TicimaxSendOrderToolArgs>(
                toolCall.Function?.Arguments ?? "{}", JsonOptions);

            if (args is null ||
                !Guid.TryParse(args.IntegrationUserId, out var integrationUserId) ||
                !Guid.TryParse(args.OrderId, out var orderId))
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderResult(false, "integration_user_id ve order_id zorunludur ve geçerli GUID formatında olmalıdır.", null, null, null), JsonOptions);
            }

            var order = await _orderService.GetByIdAsync(orderId);
            if (order is null)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderResult(false, "Sipariş bulunamadı.", null, null, null), JsonOptions);
            }

            if (order.CompanyId != companyId)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderResult(false, "Bu sipariş bu firmaya ait değil.", null, null, null), JsonOptions);
            }

            if (!order.IsCompleted)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderResult(false, "Sipariş henüz tamamlanmamış.", null, null, new[] { "complete_order" }), JsonOptions);
            }

            if (order.IsCancel)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderResult(false, "İptal edilmiş sipariş gönderilemez.", null, null, null), JsonOptions);
            }

            var integrationUser = await _integrationUserRepository
                .GetWhere(iu => iu.Id == integrationUserId && !iu.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (integrationUser is null)
            {
                return JsonSerializer.Serialize(new TicimaxSendOrderResult(false, "IntegrationUser bulunamadı veya bloklu.", null, null, null), JsonOptions);
            }

            // IntegrationCustomer kontrolü - yoksa oluştur
            var integrationCustomer = await _integrationCustomerService.GetByIntegrationUserAndCustomerAsync(integrationUserId, order.CustomerId);
            if (integrationCustomer is null)
            {
                _logger.LogInformation("IntegrationCustomer bulunamadı, Ticimax'te oluşturuluyor: IntegrationUserId={IntegrationUserId}", integrationUserId);

                var memberResult = await _ticimaxCustomerService.SaveCustomerToTicimaxAsync(integrationUserId, companyId, order.CustomerId);

                if (!memberResult.Success)
                {
                    return JsonSerializer.Serialize(new TicimaxSendOrderResult(false, $"Ticimax'te müşteri oluşturulamadı: {memberResult.Message}", null, null, null), JsonOptions);
                }

                _logger.LogInformation("Ticimax'te müşteri oluşturuldu: TicimaxCustomerId={TicimaxCustomerId}", memberResult.TicimaxCustomerId);
            }

            var result = await _ticimaxOrderService.SaveOrderToTicimaxAsync(integrationUserId, companyId, orderId);

            _logger.LogInformation("Ticimax sipariş gönderme: OrderId={OrderId}, TicimaxOrderId={TicimaxOrderId}, Success={Success}",
                orderId, result.TicimaxOrderId, result.Success);

            return JsonSerializer.Serialize(new TicimaxSendOrderResult(result.Success, result.Message, result.TicimaxOrderId, result.TicimaxOrderNo, null), JsonOptions);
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
                "ADDRESS" => "[ADRES]",
                "CONTACT" => "[İLETİŞİM]",
                "PAYMENT" => "[ÖDEME]",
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
                            Description: existingTr.Description));
                        customerDescriptionId = existingTr.Id;
                    }
                    else
                    {
                        var descResult = await _customerDescriptionService.CreateAsync(new CreateCustomerDescriptionRequest(
                            CustomerId: customerId,
                            LangCode: "tr",
                            FirstName: firstName,
                            LastName: lastName,
                            Description: null));
                        customerDescriptionId = descResult.Id;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "CustomerDescription kaydetme hatası: CustomerId={CustomerId}", customerId);
                }
            }

            return JsonSerializer.Serialize(new AddConversationNoteResult(true, "Not başarıyla kaydedildi.", noteResult.Id, customerDescriptionId), JsonOptions);
        }

        private static List<OpenAiTool> GetToolDefinitions()
        {
            return
            [
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = ProductSearchToolName,
                        Description = "Ürün kataloğunda arama yapar. ItemCode veya Barcode ile birebir eşleşme, Name, Color, Category ve ProductUrl ile içerik araması, Size ile tam eşleşme yapılır. En az bir arama kriteri gereklidir.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["item_code"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün stok kodu (tam eşleşme)"
                                },
                                ["barcode"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün barkodu (tam eşleşme)"
                                },
                                ["name"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün adı (içerik araması - LIKE)"
                                },
                                ["color"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün rengi (içerik araması - LIKE). Örn: Kırmızı, Mavi, Siyah"
                                },
                                ["size"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün bedeni (tam eşleşme). Örn: S, M, L, XL, 38, 40, 42"
                                },
                                ["category"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün kategorisi (içerik araması - LIKE). Örn: Elbise, Ayakkabı, Çanta,T-Shirt,Gömlek"
                                },
                                ["product_url"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün URL'i (içerik araması - LIKE). Müşteri link paylaştığında kullanılır."
                                },
                                ["max_results"] = new OpenAiPropertyDefinition
                                {
                                    Type = "integer",
                                    Description = "Maksimum sonuç sayısı (varsayılan: 10)"
                                }
                            },
                            Required = []
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = ImageSearchToolName,
                        Description = "Resim URL'i kullanarak görsel benzerlik ile ürün arar. Müşteri bir ürün resmi paylaştığında bu tool kullanılır. AI görsel embedding teknolojisi ile benzer ürünleri bulur.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["image_url"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Aranacak ürünün resim URL'i. Müşterinin paylaştığı görsel linki."
                                },
                                ["max_results"] = new OpenAiPropertyDefinition
                                {
                                    Type = "integer",
                                    Description = "Maksimum sonuç sayısı (varsayılan: 10)"
                                },
                                ["min_similarity"] = new OpenAiPropertyDefinition
                                {
                                    Type = "number",
                                    Description = "Minimum benzerlik skoru 0-1 arası (varsayılan: 0.7). Daha yüksek değer daha az ama daha benzer sonuçlar döner."
                                }
                            },
                            Required = ["image_url"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = AddCustomerNameToolName,
                        Description = "Mevcut müşteriye ad-soyad bilgisi ekler. Müşteri zaten sistemde kayıtlı olmalıdır.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["first_name"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Müşterinin adı"
                                },
                                ["last_name"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Müşterinin soyadı (opsiyonel)"
                                }
                            },
                            Required = ["first_name"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = AddCustomerAddressToolName,
                        Description = "Müşteriye teslimat adresi ekler. Şehir ve ilçe isimlerini alır ve otomatik olarak ID'lere dönüştürür.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["city"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Şehir/İl adı"
                                },
                                ["district"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "İlçe adı (opsiyonel)"
                                },
                                ["address_line"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Açık adres"
                                },
                                ["postal_code"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Posta kodu (varsayılan: 34000)"
                                },
                                ["is_default"] = new OpenAiPropertyDefinition
                                {
                                    Type = "boolean",
                                    Description = "Varsayılan adres mi? (varsayılan: true)"
                                }
                            },
                            Required = ["city", "district", "address_line"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = AddCustomerContactToolName,
                        Description = "Müşteriye iletişim bilgisi (telefon veya e-posta) ekler. Contact tipi otomatik olarak belirlenir.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["value"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Telefon numarası veya e-posta adresi"
                                },
                                ["contact_type"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "İletişim tipi: 'telefon' veya 'email' (opsiyonel)"
                                },
                                ["is_default"] = new OpenAiPropertyDefinition
                                {
                                    Type = "boolean",
                                    Description = "Varsayılan iletişim bilgisi mi? (varsayılan: false)"
                                }
                            },
                            Required = ["value"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = GetCustomerToolName,
                        Description = "Müşteri bilgilerini tüm ilişkili verilerle birlikte getirir. Müşteri ID otomatik olarak konuşmadan alınır.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>(),
                            Required = []
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = CreateOrderToolName,
                        Description = "Yeni sipariş başlığı oluşturur. Sipariş durumu otomatik olarak 'Sipariş Alındı' olarak ayarlanır.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["integration_user_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Entegrasyon kullanıcı ID'si (GUID formatında)"
                                },
                                ["user_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Siparişi oluşturan kullanıcı ID'si (GUID formatında)"
                                },
                                ["payment_type"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ödeme tipi: 'havale' veya 'kapida' (varsayılan: kapida)"
                                },
                                ["address_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Teslimat adresi ID'si (GUID formatında, opsiyonel)"
                                },
                                ["description"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Sipariş notu (opsiyonel)"
                                },
                                ["currency_code"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Para birimi kodu (varsayılan: TRY)"
                                }
                            },
                            Required = ["integration_user_id", "user_id"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = AddOrderItemToolName,
                        Description = "Siparişe ürün ekler.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["order_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Sipariş ID'si (GUID formatında)"
                                },
                                ["product_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Ürün ID'si (GUID formatında)"
                                },
                                ["quantity"] = new OpenAiPropertyDefinition
                                {
                                    Type = "integer",
                                    Description = "Adet (varsayılan: 1)"
                                },
                                ["unit_price"] = new OpenAiPropertyDefinition
                                {
                                    Type = "number",
                                    Description = "Birim fiyat"
                                },
                                ["discount_rate"] = new OpenAiPropertyDefinition
                                {
                                    Type = "number",
                                    Description = "İndirim oranı % (varsayılan: 0)"
                                },
                                ["tax_rate"] = new OpenAiPropertyDefinition
                                {
                                    Type = "number",
                                    Description = "KDV oranı % (varsayılan: 0)"
                                }
                            },
                            Required = ["order_id", "product_id", "unit_price"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = CompleteOrderToolName,
                        Description = "Siparişi tamamlar (IsCompleted = true yapar).",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["order_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Tamamlanacak sipariş ID'si (GUID formatında)"
                                }
                            },
                            Required = ["order_id"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = TicimaxSendOrderToolName,
                        Description = "Siparişi Ticimax e-ticaret sistemine gönderir. Müşteri Ticimax'te yoksa otomatik olarak oluşturulur.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["integration_user_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Entegrasyon kullanıcı ID'si (GUID formatında)"
                                },
                                ["order_id"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Sipariş ID'si (GUID formatında)"
                                }
                            },
                            Required = ["integration_user_id", "order_id"]
                        }
                    }
                },
                new OpenAiTool
                {
                    Type = "function",
                    Function = new OpenAiFunction
                    {
                        Name = AddConversationNoteToolName,
                        Description = "Müşteriden alınan önemli bilgileri konuşma notlarına kaydeder.",
                        Parameters = new OpenAiFunctionParameters
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["note_type"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Not tipi: CUSTOMER_NAME, ADDRESS, CONTACT, PAYMENT"
                                },
                                ["note_text"] = new OpenAiPropertyDefinition
                                {
                                    Type = "string",
                                    Description = "Kaydedilecek bilgi"
                                }
                            },
                            Required = ["note_type", "note_text"]
                        }
                    }
                }
            ];
        }

        private List<OpenAiChatMessage> BuildOpenAiMessages(
            List<Prompt> prompts,
            List<ChatHistoryItem> chatHistory,
            string newMessage,
            string? newMessageFile = null,
            string? newMessageFileType = null)
        {
            var messages = new List<OpenAiChatMessage>();

            // Tüm promptları ve konuşma notlarını tek bir system mesajında birleştir
            var systemParts = new List<string>();

            foreach (var prompt in prompts.Where(p => p.IsFirst))
            {
                systemParts.Add(prompt.PromptText);
            }

            foreach (var prompt in prompts.Where(p => !p.IsFirst))
            {
                systemParts.Add(prompt.PromptText);
            }

            var conversationNotes = chatHistory
                .Where(h => h.ItemType == ChatHistoryItemType.ConversationNote && !string.IsNullOrEmpty(h.MessageText))
                .Select(h => h.MessageText!)
                .ToList();

            if (conversationNotes.Count > 0)
            {
                systemParts.Add("ÖNCEKİ KONUŞMALARDAN ALINAN BİLGİLER:\n" + string.Join("\n", conversationNotes));
            }

            if (systemParts.Count > 0)
            {
                messages.Add(new OpenAiChatMessage { Role = "system", Content = string.Join("\n\n", systemParts) });
            }

            // Birleşik chat geçmişini ekle (son user mesajı hariç - aşağıda newMessage olarak ekleniyor)
            var lastUserItem = chatHistory
                .LastOrDefault(h => h.ItemType == ChatHistoryItemType.Message && h.Source?.ToLowerInvariant() == nameof(AiMessageSource.user));

            foreach (var item in chatHistory)
            {
                // Son user mesajını atla (newMessage olarak aşağıda eklenecek)
                if (item == lastUserItem)
                    continue;

                // function_call → assistant mesajı (tool_calls ile)
                if (item.ItemType == ChatHistoryItemType.FunctionCall)
                {
                    messages.Add(new OpenAiChatMessage
                    {
                        Role = "assistant",
                        Content = null,
                        ToolCalls =
                        [
                            new OpenAiToolCall
                            {
                                Id = Guid.NewGuid().ToString("N")[..24],
                                Type = nameof(AiMessageSource.function_call),
                                Function = new OpenAiFunctionCall
                                {
                                    Name = item.ToolName,
                                    Arguments = item.ToolArgs ?? "{}"
                                }
                            }
                        ]
                    });
                    continue;
                }

                // function_call_output → tool mesajı
                if (item.ItemType == ChatHistoryItemType.FunctionCallOutput)
                {
                    messages.Add(new OpenAiChatMessage
                    {
                        Role = "tool",
                        Content = item.MessageText ?? "",
                        ToolCallId = messages
                            .LastOrDefault(m => m.Role == "assistant" && m.ToolCalls is { Count: > 0 })
                            ?.ToolCalls?.FirstOrDefault()?.Id
                    });
                    continue;
                }

                // ConversationNote → yukarıda toplu eklendi, burada atla
                if (item.ItemType == ChatHistoryItemType.ConversationNote)
                {
                    continue;
                }

                // Normal mesajlar (user, assistant, system)
                var role = item.Source?.ToLowerInvariant() switch
                {
                    "assistant" => "assistant",
                    "system" => "system",
                    _ => "user"
                };

                // Dosya varsa multimodal content oluştur
                if (!string.IsNullOrEmpty(item.File) && IsImageFile(item.FileType))
                {
                    var contentParts = new List<OpenAiContentPart>();

                    if (!string.IsNullOrEmpty(item.MessageText))
                    {
                        contentParts.Add(new OpenAiContentPart
                        {
                            Type = "text",
                            Text = item.MessageText
                        });
                    }

                    contentParts.Add(new OpenAiContentPart
                    {
                        Type = "image_url",
                        ImageUrl = new OpenAiImageUrl
                        {
                            Url = item.File,
                            Detail = "auto"
                        }
                    });

                    messages.Add(new OpenAiChatMessage { Role = role, Content = contentParts });
                }
                else
                {
                    messages.Add(new OpenAiChatMessage { Role = role, Content = item.MessageText ?? "" });
                }
            }

            // Yeni kullanıcı mesajını ekle (dosya ile birlikte)
            if (!string.IsNullOrEmpty(newMessageFile) && IsImageFile(newMessageFileType))
            {
                var contentParts = new List<OpenAiContentPart>();

                if (!string.IsNullOrEmpty(newMessage))
                {
                    contentParts.Add(new OpenAiContentPart
                    {
                        Type = "text",
                        Text = newMessage
                    });
                }

                contentParts.Add(new OpenAiContentPart
                {
                    Type = "image_url",
                    ImageUrl = new OpenAiImageUrl
                    {
                        Url = newMessageFile,
                        Detail = "auto"
                    }
                });

                messages.Add(new OpenAiChatMessage { Role = "user", Content = contentParts });
            }
            else
            {
                messages.Add(new OpenAiChatMessage { Role = "user", Content = newMessage });
            }

            // OpenAI API requires a tool response for every tool_call_id
            SanitizeToolCallMessages(messages);

            return messages;
        }

        /// <summary>
        /// FileType'a göre resim dosyası olup olmadığını kontrol eder.
        /// </summary>
        private static bool IsImageFile(string? fileType)
        {
            if (string.IsNullOrEmpty(fileType)) return false;
            return fileType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Orphaned tool_calls düzeltir: her tool_call_id için bir tool yanıt mesajı yoksa sentetik hata yanıtı ekler.
        /// OpenAI API, assistant mesajındaki her tool_call_id için karşılık gelen bir tool yanıtı bekler.
        /// </summary>
        private static void SanitizeToolCallMessages(List<OpenAiChatMessage> messages)
        {
            for (int i = 0; i < messages.Count; i++)
            {
                var msg = messages[i];
                if (msg.Role != "assistant" || msg.ToolCalls is not { Count: > 0 })
                    continue;

                var missingIds = new HashSet<string>(
                    msg.ToolCalls.Where(tc => tc.Id is not null).Select(tc => tc.Id!));

                int j = i + 1;
                while (j < messages.Count && messages[j].Role == "tool")
                {
                    if (messages[j].ToolCallId is not null)
                        missingIds.Remove(messages[j].ToolCallId);
                    j++;
                }

                if (missingIds.Count == 0)
                    continue;

                foreach (var id in missingIds)
                {
                    messages.Insert(j, new OpenAiChatMessage
                    {
                        Role = "tool",
                        Content = "{\"error\":\"Tool yanıtı bulunamadı.\"}",
                        ToolCallId = id
                    });
                    j++;
                }
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // HELPER CLASSES
        // ══════════════════════════════════════════════════════════════════════════════

        private class AiProviderSettings
        {
            public string? ApiKey { get; set; }
            public decimal? Temperature { get; set; }
            public decimal? TopP { get; set; }
        }

        private class ProductSearchToolArgs
        {
            public string? ItemCode { get; set; }
            public string? Barcode { get; set; }
            public string? Name { get; set; }
            public string? Color { get; set; }
            public string? Size { get; set; }
            public string? Category { get; set; }
            public string? ProductUrl { get; set; }
            public int? MaxResults { get; set; }
        }

        private class ImageSearchToolArgs
        {
            public string? ImageUrl { get; set; }
            public int? MaxResults { get; set; }
            public float? MinSimilarity { get; set; }
        }

        // Tool Args - Customer, Order, Ticimax
        private class AddCustomerNameToolArgs
        {
            public string? CustomerId { get; set; }
            public string? FirstName { get; set; }
            public string? LastName { get; set; }
        }

        private class AddCustomerAddressToolArgs
        {
            public string? CustomerId { get; set; }
            public string? City { get; set; }
            public string? District { get; set; }
            public string? AddressLine { get; set; }
            public string? PostalCode { get; set; }
            public bool? IsDefault { get; set; }
        }

        private class AddCustomerContactToolArgs
        {
            public string? CustomerId { get; set; }
            public string? Value { get; set; }
            public string? ContactType { get; set; }
            public bool? IsDefault { get; set; }
        }

        private class GetCustomerToolArgs
        {
            public string? CustomerId { get; set; }
        }

        private class CreateOrderToolArgs
        {
            public string? IntegrationUserId { get; set; }
            public string? UserId { get; set; }
            public string? CustomerId { get; set; }
            public string? PaymentType { get; set; }
            public string? AddressId { get; set; }
            public string? Description { get; set; }
            public string? CurrencyCode { get; set; }
        }

        private class AddOrderItemToolArgs
        {
            public string? OrderId { get; set; }
            public string? ProductId { get; set; }
            public int? Quantity { get; set; }
            public decimal? UnitPrice { get; set; }
            public decimal? DiscountRate { get; set; }
            public decimal? TaxRate { get; set; }
        }

        private class CompleteOrderToolArgs
        {
            public string? OrderId { get; set; }
        }

        private class TicimaxSendOrderToolArgs
        {
            public string? IntegrationUserId { get; set; }
            public string? OrderId { get; set; }
        }
        private class AddConversationNoteToolArgs
        {
            public string? NoteType { get; set; }
            public string? NoteText { get; set; }
            public string? CustomerId { get; set; }
        }

        // Tool Results
        private record ToolResult(bool Success, string Message);
        private record ToolResultWithId(bool Success, string Message, Guid? Id);
        private record CreateOrderResult(bool Success, string Message, Guid? OrderId, string[]? RequiredTools);
        private record CompleteOrderResult(bool Success, string Message, Guid? OrderId, bool CanSendToTicimax);
        private record TicimaxSendOrderResult(bool Success, string Message, int? TicimaxOrderId, string? TicimaxOrderNo, string[]? RequiredTools);
        private record AddConversationNoteResult(bool Success, string Message, Guid? NoteId, Guid? CustomerDescriptionId);

        // Customer Data Items
        private record CustomerDescriptionItem(Guid Id, string LangCode, string FirstName, string? LastName, string? Description);
        private record CustomerContactItem(Guid Id, Guid ContactTypeId, string ContactTypeName, string Value, bool IsDefault);
        private record CustomerAddressItem(Guid Id, Guid AddressTypeId, string AddressTypeName, Guid CountryId, string CountryName, Guid CityId, string CityName, Guid? DistrictId, string? DistrictName, string AddressLine, string? PostalCode, bool IsDefault);
        private record IntegrationCustomerItem(Guid Id, Guid IntegrationUserId, string CreatedUserId);
        private record GetCustomerData(Guid CustomerId, string PlatformAccountId, string PlatformUsername, string PlatformName, byte Status, bool IsBlocked, List<CustomerDescriptionItem> Descriptions, List<CustomerContactItem> Contacts, List<CustomerAddressItem> Addresses, List<IntegrationCustomerItem> IntegrationCustomers);
        private record GetCustomerResult(bool Success, string Message, GetCustomerData? Data);

        private record ImageSearchResult(
            bool Success,
            string? Error,
            List<ScoredProductItem>? Products,
            string? Message
        );

        private record ScoredProductItem(
            ProductSearchItem Product,
            float Similarity
        );
    }
}
