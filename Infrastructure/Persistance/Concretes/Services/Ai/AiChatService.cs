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
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<AiChatService> _logger;

        private const string OpenAiApiUrl = "https://api.openai.com/v1/chat/completions";
        private const string DefaultModel = "gpt-4o-mini";
        private const int MaxChatHistory = 20;

        public AiChatService(
            IAiProviderRepository providerRepository,
            IAiProviderSettingRepository providerSettingRepository,
            IPromptRepository promptRepository,
            IMessageRepository messageRepository,
            IAiMessageRepository aiMessageRepository,
            IHttpClientFactory httpClientFactory,
            ILogger<AiChatService> logger)
        {
            _providerRepository = providerRepository;
            _providerSettingRepository = providerSettingRepository;
            _promptRepository = promptRepository;
            _messageRepository = messageRepository;
            _aiMessageRepository = aiMessageRepository;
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

                // 5. Kullanıcı mesajını Messages tablosuna kaydet
                var userMessage = new Message
                {
                    Id = Guid.NewGuid(),
                    ConversationId = request.ConversationId,
                    MessageContent = request.Message,
                    Source = "user",
                    IsRead = false,
                    CreatedUserId = request.UserId,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };
                await _messageRepository.AddAsync(userMessage);
                await _messageRepository.SaveChangesAsync();

                // 6. OpenAI mesajlarını hazırla
                var openAiMessages = BuildOpenAiMessages(prompts, chatHistory, request.Message);

                // 7. OpenAI'a gönder
                var openAiResult = await CallOpenAiAsync(settings.ApiKey, openAiMessages, settings.Temperature, settings.TopP);

                if (!openAiResult.Success)
                {
                    return new AiChatResponse(false, null, openAiResult.Error, null, null, null, null, null, userMessage.Id);
                }

                // 8. AI yanıtını Messages tablosuna kaydet
                var assistantMessage = new Message
                {
                    Id = Guid.NewGuid(),
                    ConversationId = request.ConversationId,
                    MessageContent = openAiResult.Response,
                    Source = "assistant",
                    IsRead = false,
                    CreatedUserId = request.UserId,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };
                await _messageRepository.AddAsync(assistantMessage);
                await _messageRepository.SaveChangesAsync();

                // 9. AiMessages tablosuna kaydet (token bilgileri ile)
                var aiMessage = new AiMessage
                {
                    Id = Guid.NewGuid(),
                    MessageId = assistantMessage.Id,
                    AssistantId = request.AssistantId,
                    ConversationId = request.ConversationId,
                    Role = "assistant",
                    ResponseId = openAiResult.ResponseId,
                    InputTokens = openAiResult.InputTokens,
                    OutputTokens = openAiResult.OutputTokens,
                    TotalTokens = openAiResult.TotalTokens,
                    CostUsd = openAiResult.CostUsd,
                    Source = "openai",
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };
                await _aiMessageRepository.AddAsync(aiMessage);
                await _aiMessageRepository.SaveChangesAsync();

                _logger.LogInformation("AI Chat tamamlandı: ConversationId={ConversationId}, InputTokens={InputTokens}, OutputTokens={OutputTokens}",
                    request.ConversationId, openAiResult.InputTokens, openAiResult.OutputTokens);

                return new AiChatResponse(
                    true,
                    openAiResult.Response,
                    null,
                    openAiResult.Model,
                    openAiResult.InputTokens,
                    openAiResult.OutputTokens,
                    openAiResult.TotalTokens,
                    openAiResult.CostUsd,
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

        private List<OpenAiMessage> BuildOpenAiMessages(
            List<Prompt> prompts,
            List<Message> chatHistory,
            string newMessage)
        {
            var messages = new List<OpenAiMessage>();

            // System promptları ekle
            foreach (var prompt in prompts.Where(p => p.IsFirst))
            {
                messages.Add(new OpenAiMessage("system", prompt.PromptText));
            }

            // Diğer promptları ekle
            foreach (var prompt in prompts.Where(p => !p.IsFirst))
            {
                messages.Add(new OpenAiMessage("system", prompt.PromptText));
            }

            // Chat geçmişini ekle
            foreach (var msg in chatHistory)
            {
                var role = msg.Source?.ToLowerInvariant() switch
                {
                    "assistant" => "assistant",
                    "system" => "system",
                    _ => "user"
                };
                messages.Add(new OpenAiMessage(role, msg.MessageContent ?? ""));
            }

            // Yeni kullanıcı mesajını ekle
            messages.Add(new OpenAiMessage("user", newMessage));

            return messages;
        }

        private async Task<OpenAiCallResult> CallOpenAiAsync(
            string apiKey,
            List<OpenAiMessage> messages,
            decimal? temperature,
            decimal? topP)
        {
            using var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            client.Timeout = TimeSpan.FromSeconds(60);

            var requestBody = new OpenAiRequest
            {
                Model = DefaultModel,
                Messages = messages,
                Temperature = temperature ?? 0.7m,
                TopP = topP ?? 1.0m
            };

            var json = JsonSerializer.Serialize(requestBody, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });

            var content = new StringContent(json, Encoding.UTF8, "application/json");

            _logger.LogInformation("OpenAI isteği gönderiliyor: {MessageCount} mesaj", messages.Count);

            var response = await client.PostAsync(OpenAiApiUrl, content);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("OpenAI hatası: {StatusCode} - {Response}", response.StatusCode, responseJson);
                return new OpenAiCallResult(false, null, $"OpenAI API hatası: {response.StatusCode}", null, null, null, null, null, null);
            }

            var openAiResponse = JsonSerializer.Deserialize<OpenAiResponse>(responseJson, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            });

            var assistantMessage = openAiResponse?.Choices?.FirstOrDefault()?.Message?.Content;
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

            _logger.LogInformation("OpenAI yanıtı alındı: {InputTokens} input, {OutputTokens} output",
                usage?.PromptTokens, usage?.CompletionTokens);

            return new OpenAiCallResult(
                true,
                assistantMessage,
                null,
                openAiResponse?.Model ?? DefaultModel,
                openAiResponse?.Id,
                usage?.PromptTokens,
                usage?.CompletionTokens,
                usage?.TotalTokens,
                costUsd
            );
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

        private record OpenAiMessage(string Role, string Content);

        private record OpenAiCallResult(
            bool Success,
            string? Response,
            string? Error,
            string? Model,
            string? ResponseId,
            int? InputTokens,
            int? OutputTokens,
            int? TotalTokens,
            decimal? CostUsd
        );

        private class OpenAiRequest
        {
            public string Model { get; set; } = DefaultModel;
            public List<OpenAiMessage> Messages { get; set; } = new();
            public decimal Temperature { get; set; } = 0.7m;
            public decimal TopP { get; set; } = 1.0m;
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
        }

        private class OpenAiUsage
        {
            public int? PromptTokens { get; set; }
            public int? CompletionTokens { get; set; }
            public int? TotalTokens { get; set; }
        }
    }
}
