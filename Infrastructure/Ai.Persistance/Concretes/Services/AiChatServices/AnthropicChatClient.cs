#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.Services;
using Anthropic;
using Anthropic.Core;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Claude isteği. IsThinkingIncluded false ise önceki yanıtların düşünme blokları geri verilmez.</summary>
public sealed record AnthropicChatRequest(
    string ApiKey,
    string? BaseUrl,
    int TimeoutSeconds,
    string Model,
    int? OutputTokenLimit,
    string? Effort,
    string? Instructions,
    IReadOnlyList<OpenAiInputItem> Input,
    IReadOnlyList<OpenAiTool>? Tools)
{
    public bool IsThinkingIncluded { get; init; } = true;

    /// <summary>İsteğin yazılacağı çalışma alanı; yalnız kuruluş anahtarıyla verilir, boşsa anahtarın kendi alanı.</summary>
    public string? WorkspaceId { get; init; }
}

/// <summary>
/// Claude isteğinin sonucu. InputTokens önbellekten okunan ve önbelleğe yazılanları da içerir. IsSkipped: istek hiç
/// gönderilmedi (Claude'a az önce ulaşılamadı).
/// </summary>
public sealed record AnthropicChatResult(bool IsSuccess, string? Error)
{
    public bool IsSkipped { get; init; }
    public string? Text { get; init; }
    public List<OpenAiToolCall>? ToolCalls { get; init; }
    public string? Model { get; init; }
    public string? ResponseId { get; init; }
    public int? InputTokens { get; init; }
    public int? OutputTokens { get; init; }
    public int? CachedTokens { get; init; }
    public int? CacheWriteTokens { get; init; }
    public string? RequestBody { get; init; }
    public string? ResponseBody { get; init; }
    public int? StatusCode { get; init; }
    public long? DurationMs { get; init; }
    public string? ApiUrl { get; init; }
}

/// <summary>Claude Messages API istemcisi.</summary>
public interface IAnthropicChatClient
{
    /// <summary>
    /// İsteği gönderir. Sağlayıcı hatasında exception fırlatmaz, başarısız sonuç döner; yalnız çağıranın iptali fırlatılır.
    /// </summary>
    Task<AnthropicChatResult> SendAsync(AnthropicChatRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Resmi Anthropic SDK'sıyla çalışır; bağlantı havuzu ve global LLM slotu diğer sağlayıcılarla ortaktır. 429/5xx tekrar
/// denemesini SDK yapar. Claude'a ulaşılamazsa kısa süre hiç denenmez: araç döngüsünün her turu zaman aşımını beklemesin.
/// Sınıra (429) takılan çalışma alanı yalnız kendisi bekletilir, diğer şirketler etkilenmez.
/// </summary>
public sealed class AnthropicChatClient(
    IHttpClientFactory httpClientFactory,
    IAiChatConcurrencyLimiter concurrencyLimiter,
    IOptions<AiChatProcessingOptions> processingOptions,
    ILogger<AnthropicChatClient> logger) : IAnthropicChatClient
{
    private const string DefaultBaseUrl = "https://api.anthropic.com";
    private const string MessagesPath = "/v1/messages";
    private const string NoEffort = "none";
    private const string AllWorkspaces = "*";

    // Akışsız istekte daha uzun cevap bağlantıyı zaman aşımına düşürür; sohbet cevabı için fazlasıyla yeter.
    private const int MaxOutputTokens = 16_000;
    private const int MinTimeoutSeconds = 5;
    private const int MaxErrorLength = 500;
    private static readonly TimeSpan PauseDuration = TimeSpan.FromMinutes(1);

    private readonly AiChatProcessingOptions _processingOptions = processingOptions.Value;
    private readonly ConcurrentDictionary<string, DateTime> _pausedUntil = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public async Task<AnthropicChatResult> SendAsync(AnthropicChatRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var workspaceId = request.WorkspaceId ?? string.Empty;
        if (IsPaused(AllWorkspaces) || IsPaused(workspaceId))
            return new AnthropicChatResult(false, "Claude'a az önce ulaşılamadı, istek gönderilmedi.") { IsSkipped = true };

        var baseUrl = string.IsNullOrWhiteSpace(request.BaseUrl) ? DefaultBaseUrl : request.BaseUrl.Trim().TrimEnd('/');
        var parameters = BuildParameters(request);
        var failure = new AnthropicChatResult(false, null)
        {
            Model = request.Model,
            RequestBody = JsonSerializer.Serialize(parameters.RawBodyData),
            ApiUrl = baseUrl + MessagesPath
        };

        using var slot = await concurrencyLimiter.AcquireLlmSlotAsync(cancellationToken);
        using var httpClient = httpClientFactory.CreateClient(LlmHttpTransport.HttpClientName);
        httpClient.Timeout = Timeout.InfiniteTimeSpan; // Süreyi SDK yönetir
        // Adres ve kimlik açıkça verilir: sunucudaki ANTHROPIC_* ortam değişkenleri isteği başka yere yönlendirmesin
        var client = new AnthropicClient(new ClientOptions
        {
            ApiKey = request.ApiKey,
            AuthToken = null,
            BaseUrl = baseUrl,
            HttpClient = httpClient,
            MaxRetries = Math.Max(0, _processingOptions.LlmMaxRetries),
            Timeout = TimeSpan.FromSeconds(Math.Max(MinTimeoutSeconds, request.TimeoutSeconds)),
            ExtraHeaders = AnthropicAdminClient.CreateWorkspaceHeaders(workspaceId)
        });

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var message = await client.Messages.Create(parameters, cancellationToken);
            return ReadMessage(message, failure with { DurationMs = stopwatch.ElapsedMilliseconds, StatusCode = 200 });
        }
        catch (AnthropicApiException ex)
        {
            var statusCode = (int)ex.StatusCode;
            if (statusCode == 429)
                Pause(workspaceId);
            else if (statusCode >= 500)
                Pause(AllWorkspaces);

            logger.LogWarning("Claude isteği başarısız. Model={Model}, StatusCode={StatusCode}", request.Model, statusCode);
            return failure with
            {
                Error = $"Claude API hatası: {statusCode}",
                StatusCode = statusCode,
                ResponseBody = ex.ResponseBody,
                DurationMs = stopwatch.ElapsedMilliseconds
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is AnthropicException or HttpRequestException or OperationCanceledException or TimeoutException)
        {
            Pause(AllWorkspaces);
            logger.LogWarning(ex, "Claude'a ulaşılamadı. Model={Model}", request.Model);
            return failure with { Error = Truncate($"Claude'a ulaşılamadı: {ex.Message}"), DurationMs = stopwatch.ElapsedMilliseconds };
        }
    }

    private bool IsPaused(string key) => _pausedUntil.TryGetValue(key, out var until) && DateTime.UtcNow < until;

    private void Pause(string key) => _pausedUntil[key] = DateTime.UtcNow.Add(PauseDuration);

    // temperature / top_p gönderilmez: güncel Claude modelleri reddeder.
    private static MessageCreateParams BuildParameters(AnthropicChatRequest request)
    {
        var hasTools = request.Tools is { Count: > 0 };
        // Araçlar kapatıldıysa (token sınırı) istemin başı değişmiştir; eski düşünme blokları geçersizdir.
        var conversation = AnthropicMessageMapper.MapConversation(request.Input, request.IsThinkingIncluded && hasTools);
        // Geçmişinde araç çağrısı olan istek araç tanımı da ister; kullanılmasın diye tool_choice none verilir.
        var closedTools = hasTools ? [] : conversation.CalledToolNames.Select(name => new OpenAiTool { Name = name }).ToList();

        return new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = Math.Clamp(request.OutputTokenLimit ?? MaxOutputTokens, 1, MaxOutputTokens),
            Messages = conversation.Messages,
            System = string.IsNullOrWhiteSpace(request.Instructions)
                ? null
                : (MessageCreateParamsSystem)new List<TextBlockParam> { new() { Text = request.Instructions, CacheControl = new CacheControlEphemeral() } },
            Tools = hasTools
                ? AnthropicMessageMapper.MapTools(request.Tools!)
                : closedTools.Count > 0 ? AnthropicMessageMapper.MapTools(closedTools) : null,
            ToolChoice = closedTools.Count > 0 ? (ToolChoice)new ToolChoiceNone() : null,
            // Araç döngüsünde sonraki tur aynı konuşmayı önbellekten okur; tek seferlik istekte yazma ücreti boşa gider
            CacheControl = hasTools ? new CacheControlEphemeral() : null,
            OutputConfig = ResolveEffort(request.Effort) is { } effort ? new OutputConfig { Effort = effort } : null
        };
    }

    // Güncel Claude modellerinin bir kısmında düşünme kapatılamaz; "none" en düşük seviyeye çevrilir.
    private static Effort? ResolveEffort(string? effort) => effort?.Trim().ToLowerInvariant() switch
    {
        NoEffort or "low" => Effort.Low,
        "medium" => Effort.Medium,
        "high" => Effort.High,
        "xhigh" => Effort.Xhigh,
        "max" => Effort.Max,
        _ => null
    };

    private static AnthropicChatResult ReadMessage(Message message, AnthropicChatResult response)
    {
        var usage = message.Usage;
        var cached = (int)(usage.CacheReadInputTokens ?? 0);
        var written = (int)(usage.CacheCreationInputTokens ?? 0);
        var result = response with
        {
            Model = message.Model.Raw(),
            ResponseId = message.ID,
            ResponseBody = JsonSerializer.Serialize(message.RawData),
            InputTokens = (int)usage.InputTokens + cached + written,
            OutputTokens = (int)usage.OutputTokens,
            CachedTokens = cached,
            CacheWriteTokens = written
        };

        var stopReason = message.StopReason?.Raw();
        if (stopReason == "refusal")
            return result with { Error = Truncate($"Claude cevap vermeyi reddetti: {message.StopDetails?.Category?.Raw() ?? "belirtilmedi"}") };

        var toolCalls = ReadToolCalls(message);
        var text = string.Concat(message.Content.Select(block => block.Value).OfType<TextBlock>().Select(block => block.Text)).Trim();

        // Yarıda kesilen araç çağrısının parametreleri eksik olabilir, çalıştırılmaz
        if (stopReason == "max_tokens" && (toolCalls is not null || text.Length == 0))
            return result with { Error = "Claude cevabı token sınırında yarıda kaldı." };

        return result with { IsSuccess = true, ToolCalls = toolCalls, Text = toolCalls is null && text.Length > 0 ? text : null };
    }

    /// <summary>
    /// Araç çağrıları; ilk çağrı yanıtın tamamını (düşünme blokları dahil) taşır, sonraki istekte Claude'a aynen geri verilir.
    /// </summary>
    private static List<OpenAiToolCall>? ReadToolCalls(Message message)
    {
        var toolUses = message.Content.Select(block => block.Value).OfType<ToolUseBlock>().ToList();
        if (toolUses.Count == 0)
            return null;

        var toolCalls = toolUses.ConvertAll(toolUse => new OpenAiToolCall
        {
            Id = toolUse.ID,
            Type = nameof(AiMessageSource.function_call),
            Function = new OpenAiFunctionCall { Name = toolUse.Name, Arguments = JsonSerializer.Serialize(toolUse.Input) }
        });
        toolCalls[0].Reasoning =
        [
            new OpenAiInputItem
            {
                Type = OpenAiInputItem.ReasoningType,
                ProviderContentJson = JsonSerializer.Serialize(message.Content.Select(block => block.Json))
            }
        ];
        return toolCalls;
    }

    private static string Truncate(string text) => text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];
}
