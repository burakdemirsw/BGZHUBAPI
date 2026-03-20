using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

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
        private readonly IMessageRepository _messageRepository;
        private readonly IAiMessageRepository _aiMessageRepository;
        private readonly IProductRepository _productRepository;
        private readonly IEmbeddingService _embeddingService;
        private readonly IVectorSearchService _vectorSearchService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<AiChatService> _logger;

        private const string OpenAiApiUrl = "https://api.openai.com/v1/chat/completions";
        private const string DefaultModel = "gpt-4o-mini";
        private const int MaxChatHistory = 20;
        private const string ProductSearchToolName = "search_products";
        private const string ImageSearchToolName = "search_products_by_image";

        public AiChatService(
            IAiProviderRepository providerRepository,
            IAiProviderSettingRepository providerSettingRepository,
            IPromptRepository promptRepository,
            IMessageRepository messageRepository,
            IAiMessageRepository aiMessageRepository,
            IProductRepository productRepository,
            IEmbeddingService embeddingService,
            IVectorSearchService vectorSearchService,
            IHttpClientFactory httpClientFactory,
            ILogger<AiChatService> logger)
        {
            _providerRepository = providerRepository;
            _providerSettingRepository = providerSettingRepository;
            _promptRepository = promptRepository;
            _messageRepository = messageRepository;
            _aiMessageRepository = aiMessageRepository;
            _productRepository = productRepository;
            _embeddingService = embeddingService;
            _vectorSearchService = vectorSearchService;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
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

                // 4. Chat geçmişini al (Messages tablosundan son 20 mesaj)
                var chatHistory = await _messageRepository
                    .GetWhere(m => m.ConversationId == request.ConversationId, tracking: false)
                    .OrderByDescending(m => m.CreatedDate)
                    .Take(MaxChatHistory)
                    .OrderBy(m => m.CreatedDate)
                    .ToListAsync();

                // 5. Kullanıcı mesajını Messages tablosuna kaydet (File ve FileType dahil)
                var userMessage = new Message
                {
                    Id = Guid.NewGuid(),
                    ConversationId = request.ConversationId,
                    MessageContent = request.Message,
                    File = request.File,
                    FileType = request.FileType,
                    Source = "user",
                    IsRead = false,
                    CreatedUserId = request.UserId,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };
                await _messageRepository.AddAsync(userMessage);
                await _messageRepository.SaveChangesAsync();

                // 6. OpenAI mesajlarını hazırla (File ve FileType dahil)
                var openAiMessages = BuildOpenAiMessages(prompts, chatHistory, request.Message, request.File, request.FileType);

                // 7. OpenAI'a gönder (tool call desteği ile)
                var openAiResult = await CallOpenAiAsync(settings.ApiKey, openAiMessages, settings.Temperature, settings.TopP);

                if (!openAiResult.Success)
                {
                    return new AiChatResponse(false, null, openAiResult.Error, null, null, null, null, null, userMessage.Id);
                }

                // 8. Tool call varsa işle
                int totalInputTokens = openAiResult.InputTokens ?? 0;
                int totalOutputTokens = openAiResult.OutputTokens ?? 0;
                decimal totalCost = openAiResult.CostUsd ?? 0;
                string? finalResponse = openAiResult.Response;

                if (openAiResult.ToolCalls is { Count: > 0 })
                {
                    _logger.LogInformation("Tool call tespit edildi: {Count} adet", openAiResult.ToolCalls.Count);

                    // Assistant mesajını tool_calls ile ekle
                    openAiMessages.Add(new OpenAiChatMessage
                    {
                        Role = "assistant",
                        Content = openAiResult.Response,
                        ToolCalls = openAiResult.ToolCalls
                    });

                    // Her tool call için sonucu al ve mesajlara ekle
                    foreach (var toolCall in openAiResult.ToolCalls)
                    {
                        var toolResult = await HandleToolCallAsync(toolCall, request.CompanyId);

                        openAiMessages.Add(new OpenAiChatMessage
                        {
                            Role = "tool",
                            Content = toolResult,
                            ToolCallId = toolCall.Id
                        });

                        _logger.LogInformation("Tool call işlendi: {ToolName}, CallId={CallId}",
                            toolCall.Function?.Name, toolCall.Id);
                    }

                    // OpenAI'a tekrar gönder (tool sonuçları ile)
                    var followUpResult = await CallOpenAiAsync(settings.ApiKey, openAiMessages, settings.Temperature, settings.TopP, includeTools: false);

                    if (!followUpResult.Success)
                    {
                        return new AiChatResponse(false, null, followUpResult.Error, null, null, null, null, null, userMessage.Id);
                    }

                    finalResponse = followUpResult.Response;
                    totalInputTokens += followUpResult.InputTokens ?? 0;
                    totalOutputTokens += followUpResult.OutputTokens ?? 0;
                    totalCost += followUpResult.CostUsd ?? 0;
                }

                // 9. AI yanıtını Messages tablosuna kaydet
                var assistantMessage = new Message
                {
                    Id = Guid.NewGuid(),
                    ConversationId = request.ConversationId,
                    MessageContent = finalResponse,
                    Source = "assistant",
                    IsRead = false,
                    CreatedUserId = request.UserId,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };
                await _messageRepository.AddAsync(assistantMessage);
                await _messageRepository.SaveChangesAsync();

                // 10. AiMessages tablosuna kaydet (toplam token bilgileri ile)
                var aiMessage = new AiMessage
                {
                    Id = Guid.NewGuid(),
                    MessageId = assistantMessage.Id,
                    AssistantId = request.AssistantId,
                    ConversationId = request.ConversationId,
                    Role = "assistant",
                    ResponseId = openAiResult.ResponseId,
                    InputTokens = totalInputTokens,
                    OutputTokens = totalOutputTokens,
                    TotalTokens = totalInputTokens + totalOutputTokens,
                    CostUsd = totalCost,
                    Source = "openai",
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };
                await _aiMessageRepository.AddAsync(aiMessage);
                await _aiMessageRepository.SaveChangesAsync();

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
                    userMessage.Id,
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

        private async Task<OpenAiCallResult> CallOpenAiAsync(
            string apiKey,
            List<OpenAiChatMessage> messages,
            decimal? temperature,
            decimal? topP,
            bool includeTools = true)
        {
            using var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            client.Timeout = TimeSpan.FromSeconds(60);

            var requestBody = new OpenAiRequest
            {
                Model = DefaultModel,
                Messages = messages,
                Temperature = temperature ?? 0.7m,
                TopP = topP ?? 1.0m,
                Tools = includeTools ? GetToolDefinitions() : null
            };

            var json = JsonSerializer.Serialize(requestBody, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });

            var content = new StringContent(json, Encoding.UTF8, "application/json");

            _logger.LogInformation("OpenAI isteği gönderiliyor: {MessageCount} mesaj, Tools={IncludeTools}", messages.Count, includeTools);

            var response = await client.PostAsync(OpenAiApiUrl, content);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("OpenAI hatası: {StatusCode} - {Response}", response.StatusCode, responseJson);
                return new OpenAiCallResult(false, null, $"OpenAI API hatası: {response.StatusCode}", null, null, null, null, null, null, null);
            }

            var openAiResponse = JsonSerializer.Deserialize<OpenAiResponse>(responseJson, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            });

            var choice = openAiResponse?.Choices?.FirstOrDefault();
            var assistantMessage = choice?.Message?.Content;
            var toolCalls = choice?.Message?.ToolCalls;
            var finishReason = choice?.FinishReason;
            var usage = openAiResponse?.Usage;

            // Token maliyeti hesapla (gpt-4o-mini fiyatları)
            decimal? costUsd = null;
            if (usage is not null)
            {
                // gpt-4o-mini: $0.15/1M input, $0.60/1M output
                var inputCost = (usage.PromptTokens ?? 0) * 0.00000015m;
                var outputCost = (usage.CompletionTokens ?? 0) * 0.0000006m;
                costUsd = inputCost + outputCost;
            }

            _logger.LogInformation("OpenAI yanıtı alındı: {InputTokens} input, {OutputTokens} output, FinishReason={FinishReason}",
                usage?.PromptTokens, usage?.CompletionTokens, finishReason);

            return new OpenAiCallResult(
                true,
                assistantMessage,
                null,
                openAiResponse?.Model ?? DefaultModel,
                openAiResponse?.Id,
                usage?.PromptTokens,
                usage?.CompletionTokens,
                usage?.TotalTokens,
                costUsd,
                toolCalls
            );
        }

        private async Task<string> HandleToolCallAsync(OpenAiToolCall toolCall, Guid companyId)
        {
            var toolName = toolCall.Function?.Name;

            try
            {
                return toolName switch
                {
                    ProductSearchToolName => await HandleProductSearchAsync(toolCall, companyId),
                    ImageSearchToolName => await HandleImageSearchAsync(toolCall, companyId),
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
                }
            ];
        }

        private List<OpenAiChatMessage> BuildOpenAiMessages(
            List<Prompt> prompts,
            List<Message> chatHistory,
            string newMessage,
            string? newMessageFile = null,
            string? newMessageFileType = null)
        {
            var messages = new List<OpenAiChatMessage>();

            // System promptları ekle
            foreach (var prompt in prompts.Where(p => p.IsFirst))
            {
                messages.Add(new OpenAiChatMessage { Role = "system", Content = prompt.PromptText });
            }

            // Diğer promptları ekle
            foreach (var prompt in prompts.Where(p => !p.IsFirst))
            {
                messages.Add(new OpenAiChatMessage { Role = "system", Content = prompt.PromptText });
            }

            // Chat geçmişini ekle (File ve FileType dahil)
            foreach (var msg in chatHistory)
            {
                var role = msg.Source?.ToLowerInvariant() switch
                {
                    "assistant" => "assistant",
                    "system" => "system",
                    _ => "user"
                };

                // Dosya varsa multimodal content oluştur
                if (!string.IsNullOrEmpty(msg.File) && IsImageFile(msg.FileType))
                {
                    var contentParts = new List<OpenAiContentPart>();

                    // Metin varsa ekle
                    if (!string.IsNullOrEmpty(msg.MessageContent))
                    {
                        contentParts.Add(new OpenAiContentPart
                        {
                            Type = "text",
                            Text = msg.MessageContent
                        });
                    }

                    // Resim ekle
                    contentParts.Add(new OpenAiContentPart
                    {
                        Type = "image_url",
                        ImageUrl = new OpenAiImageUrl
                        {
                            Url = msg.File,
                            Detail = "auto"
                        }
                    });

                    messages.Add(new OpenAiChatMessage { Role = role, Content = contentParts });
                }
                else
                {
                    // Sadece metin
                    messages.Add(new OpenAiChatMessage { Role = role, Content = msg.MessageContent ?? "" });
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

        private record OpenAiCallResult(
            bool Success,
            string? Response,
            string? Error,
            string? Model,
            string? ResponseId,
            int? InputTokens,
            int? OutputTokens,
            int? TotalTokens,
            decimal? CostUsd,
            List<OpenAiToolCall>? ToolCalls
        );

        private class OpenAiChatMessage
        {
            public string Role { get; set; } = "";

            /// <summary>
            /// String content veya multimodal content array.
            /// OpenAI Vision API için content array olabilir.
            /// </summary>
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public object? Content { get; set; }

            public List<OpenAiToolCall>? ToolCalls { get; set; }
            public string? ToolCallId { get; set; }
        }

        /// <summary>
        /// OpenAI Vision API için content part.
        /// </summary>
        private class OpenAiContentPart
        {
            public string Type { get; set; } = "text";

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? Text { get; set; }

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public OpenAiImageUrl? ImageUrl { get; set; }
        }

        private class OpenAiImageUrl
        {
            public string Url { get; set; } = "";
            public string Detail { get; set; } = "auto";
        }

        private class OpenAiRequest
        {
            public string Model { get; set; } = DefaultModel;
            public List<OpenAiChatMessage> Messages { get; set; } = [];
            public decimal Temperature { get; set; } = 0.7m;
            public decimal TopP { get; set; } = 1.0m;
            public List<OpenAiTool>? Tools { get; set; }
        }

        private class OpenAiTool
        {
            public string Type { get; set; } = "function";
            public OpenAiFunction? Function { get; set; }
        }

        private class OpenAiFunction
        {
            public string Name { get; set; } = "";
            public string? Description { get; set; }
            public OpenAiFunctionParameters? Parameters { get; set; }
        }

        private class OpenAiFunctionParameters
        {
            public string Type { get; set; } = "object";
            public Dictionary<string, OpenAiPropertyDefinition>? Properties { get; set; }
            public List<string>? Required { get; set; }
        }

        private class OpenAiPropertyDefinition
        {
            public string Type { get; set; } = "string";
            public string? Description { get; set; }
        }

        private class OpenAiResponse
        {
            public string? Id { get; set; }
            public string? Model { get; set; }
            public List<OpenAiChoice>? Choices { get; set; }
            public OpenAiUsage? Usage { get; set; }
        }

        private class OpenAiChoice
        {
            public int Index { get; set; }
            public OpenAiMessageResponse? Message { get; set; }
            public string? FinishReason { get; set; }
        }

        private class OpenAiMessageResponse
        {
            public string? Role { get; set; }
            public string? Content { get; set; }
            public List<OpenAiToolCall>? ToolCalls { get; set; }
        }

        private class OpenAiToolCall
        {
            public string? Id { get; set; }
            public string? Type { get; set; }
            public OpenAiFunctionCall? Function { get; set; }
        }

        private class OpenAiFunctionCall
        {
            public string? Name { get; set; }
            public string? Arguments { get; set; }
        }

        private class OpenAiUsage
        {
            public int? PromptTokens { get; set; }
            public int? CompletionTokens { get; set; }
            public int? TotalTokens { get; set; }
        }
    }
}
