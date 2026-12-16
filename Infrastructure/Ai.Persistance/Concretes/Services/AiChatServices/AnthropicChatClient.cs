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
using Anthropic.Helpers;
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

    /// <summary>İnternette arama sınırları; boşsa model internette arayamaz.</summary>
    public AiWebSearchLimits? WebSearch { get; init; }

    /// <summary>Araçlar gönderilir ama çağrılamaz; model eldeki sonuçlarla cevap verir.</summary>
    public bool IsToolUseClosed { get; init; }

    /// <summary>Uzun rapor yazılacak: modelin çıkış sınırı yerine daha geniş bir sınır kullanılır.</summary>
    public bool IsLongAnswer { get; init; }

    /// <summary>Verilirse Claude'un ara cümleleri ve internet aramaları oldukça bildirilir.</summary>
    public Action<AiModelProgress>? OnProgress { get; init; }

    /// <summary>
    /// Sorunun güncel araç listesi. <see cref="Tools"/> sorunun ilk listesidir; sonradan değişenler konuşmanın içinde (sistem
    /// mesajıyla) verilir. Claude bu biçimi kabul etmezse istek güncel listeyle ve talimata eklenen metinlerle yinelenir.
    /// </summary>
    public IReadOnlyList<OpenAiTool>? CurrentTools { get; init; }

    /// <summary>Araç değişiklikleri konuşmanın içinde değil, eski biçimde (güncel liste + talimata ekli metin) gönderilir.</summary>
    public bool AreToolChangesFlattened { get; init; }

    /// <summary>Araç değişikliği konuşmanın içinde sistem mesajıyla gidecek.</summary>
    public bool HasInlineToolChanges => !AreToolChangesFlattened && Input.Any(item => item.ToolChange is not null);
}

/// <summary>
/// Claude isteğinin sonucu. InputTokens önbellekten okunan ve önbelleğe yazılanları da içerir. IsSkipped: istek hiç
/// gönderilmedi (Claude'a az önce ulaşılamadı).
/// </summary>
public sealed record AnthropicChatResult(bool IsSuccess, string? Error)
{
    public bool IsSkipped { get; init; }

    /// <summary>Çağıran isteği durdurdu; o ana kadar bilinen token'lar sonuçtadır.</summary>
    public bool IsCanceled { get; init; }
    public string? Text { get; init; }
    public List<OpenAiToolCall>? ToolCalls { get; init; }
    public string? Model { get; init; }
    public string? ResponseId { get; init; }
    public int? InputTokens { get; init; }
    public int? OutputTokens { get; init; }
    public int? CachedTokens { get; init; }
    public int? CacheWriteTokens { get; init; }

    /// <summary>En uzun istemin token'ı. İnternette arayan model tek istekte birkaç kez çalışır, InputTokens bunların toplamıdır.</summary>
    public int? LongestPromptTokens { get; init; }

    /// <summary>Ücretli arama sayısı; hata alan arama sayılmaz.</summary>
    public int WebSearchCount { get; init; }

    /// <summary>Model internetten bir şey okudu.</summary>
    public bool HasWebContent { get; init; }

    /// <summary>Cevabın dayandığı sayfalar; yoksa null.</summary>
    public List<AiAnswerSource>? Sources { get; init; }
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
    /// İsteği gönderir. Sağlayıcı hatasında ve çağıranın iptalinde exception fırlatmaz, başarısız sonuç döner; yalnız sıra
    /// beklenirken gelen iptal fırlatılır.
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

    // Konuşmanın içinde araç ekleme / değiştirme (sistem mesajındaki tool_addition / tool_removal)
    private const string BetaHeader = "anthropic-beta";
    private const string InlineToolsBeta = "inline-tools-2026-09-15";

    // Akışsız istekte daha uzun cevap bağlantıyı zaman aşımına düşürür; sohbet cevabı için fazlasıyla yeter.
    private const int MaxOutputTokens = 16_000;

    // Derin araştırmada düşünme de bu sınırdan harcar; böyle isteğin zaman aşımı da uzundur
    private const int MaxLongAnswerTokens = 64_000;
    private const int MinTimeoutSeconds = 5;
    private const int MaxErrorLength = 500;

    // Yarıda bırakılan uzun arama ve metinsiz biten cevap en fazla bu kadar sürdürülür
    private const int MaxContinuations = 3;

    // Aramalı ya da uzun istek dakikalar sürebilir; zaman aşımında baştan iki kez daha denenmez
    private const int MaxLongRequestRetries = 1;
    private const string CanceledError = "AI isteği iptal edildi.";
    private const string AnswerRequest = "Araçlar artık kapalı. Eldeki bilgilerle cevabını şimdi yaz.";
    private const string TruncatedNote = "…\n\n(Cevap uzunluk sınırında kesildi. Devamı için \"devam et\" yazabilirsiniz.)";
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
        var headers = AnthropicAdminClient.CreateWorkspaceHeaders(workspaceId);
        if (request.HasInlineToolChanges)
            headers[BetaHeader] = InlineToolsBeta;
        // Adres ve kimlik açıkça verilir: sunucudaki ANTHROPIC_* ortam değişkenleri isteği başka yere yönlendirmesin
        var client = new AnthropicClient(new ClientOptions
        {
            ApiKey = request.ApiKey,
            AuthToken = null,
            BaseUrl = baseUrl,
            HttpClient = httpClient,
            MaxRetries = Math.Clamp(_processingOptions.LlmMaxRetries, 0, IsLongRequest(request) ? MaxLongRequestRetries : int.MaxValue),
            Timeout = TimeSpan.FromSeconds(Math.Max(MinTimeoutSeconds, request.TimeoutSeconds)),
            ExtraHeaders = headers
        });

        var stopwatch = Stopwatch.StartNew();
        var messages = new List<Message>();
        var progress = request.OnProgress is { } onProgress ? new AnthropicProgressReader(onProgress) : null;
        try
        {
            messages.Add(await CreateAsync(client, parameters, request, progress, cancellationToken));
            while (messages.Count <= MaxContinuations && ContinueAfter(messages[^1], request.IsToolUseClosed) is { } continuation)
            {
                parameters = parameters with { Messages = [.. parameters.Messages, .. continuation] };
                messages.Add(await CreateAsync(client, parameters, request, progress, cancellationToken));
            }

            return ReadMessages(messages, request, failure with { DurationMs = stopwatch.ElapsedMilliseconds, StatusCode = 200 });
        }
        catch (AnthropicApiException ex)
        {
            var statusCode = (int)ex.StatusCode;
            if (statusCode == 429)
                Pause(workspaceId);
            else if (statusCode >= 500)
                Pause(AllWorkspaces);

            logger.LogWarning("Claude isteği başarısız. Model={Model}, StatusCode={StatusCode}", request.Model, statusCode);
            return AddUsage(failure, messages) with
            {
                Error = $"Claude API hatası: {statusCode}",
                StatusCode = statusCode,
                ResponseBody = ex.ResponseBody,
                DurationMs = stopwatch.ElapsedMilliseconds
            };
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            return AddUsage(failure, messages) with { IsCanceled = true, Error = CanceledError, DurationMs = stopwatch.ElapsedMilliseconds };
        }
        catch (Exception ex) when (ex is AnthropicException or HttpRequestException or OperationCanceledException or TimeoutException)
        {
            // Uzun süren bir araştırma Claude'un kapalı olduğunu göstermez; diğer sohbetler bekletilmez
            if (!IsLongRequest(request) || ex is HttpRequestException)
                Pause(AllWorkspaces);
            logger.LogWarning(ex, "Claude'a ulaşılamadı. Model={Model}", request.Model);
            return AddUsage(failure, messages) with { Error = Truncate($"Claude'a ulaşılamadı: {ex.Message}"), DurationMs = stopwatch.ElapsedMilliseconds };
        }
    }

    /// <summary>
    /// Tek yanıtı alır. İnternette arayan istek dakikalar sürebilir: ilerleme isteniyorsa yanıt akışla okunur, aramalar oldukça
    /// bildirilir.
    /// </summary>
    private static async Task<Message> CreateAsync(
        AnthropicClient client, MessageCreateParams parameters, AnthropicChatRequest request, AnthropicProgressReader? progress, CancellationToken cancellationToken)
    {
        if (progress is null || request.WebSearch is null)
        {
            var message = await client.Messages.Create(parameters, cancellationToken);
            progress?.Read(message);
            return message;
        }

        // SDK'nın zaman aşımı akışın yalnız başlamasını sınırlar; burada yanıtın tamamı sınırlanır
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(MinTimeoutSeconds, request.TimeoutSeconds)));
        var aggregator = new MessageContentAggregator();
        await foreach (var streamEvent in client.Messages.CreateStreaming(parameters, timeout.Token).CollectAsync(aggregator).WithCancellation(timeout.Token))
            progress.Read(streamEvent);
        return aggregator.Message();
    }

    private bool IsPaused(string key) => _pausedUntil.TryGetValue(key, out var until) && DateTime.UtcNow < until;

    private static bool IsLongRequest(AnthropicChatRequest request) => request.WebSearch is not null || request.IsLongAnswer;

    private void Pause(string key) => _pausedUntil[key] = DateTime.UtcNow.Add(PauseDuration);

    // temperature / top_p gönderilmez: güncel Claude modelleri reddeder.
    private static MessageCreateParams BuildParameters(AnthropicChatRequest request)
    {
        // Soru sürerken değişen araçlar konuşmanın içinde verilir: araç listesi ve talimat ilk istekteki gibi kalır. Eski biçimde
        // güncel liste gider, değişikliklerin metni talimata eklenir.
        var isInline = request.HasInlineToolChanges;
        var tools = isInline ? request.Tools : request.CurrentTools ?? request.Tools;
        var instructions = isInline ? request.Instructions : AppendToolChangeTexts(request.Instructions, request.Input);
        var hasTools = tools is { Count: > 0 } || request.WebSearch is not null;
        // Araçlar kapatıldıysa (token sınırı) istemin başı değişmiştir; eski düşünme blokları geçersizdir.
        var conversation = AnthropicMessageMapper.MapConversation(request.Input, request.IsThinkingIncluded && hasTools, isInline);
        // Geçmişinde araç çağrısı olan istek araç tanımı da ister; kullanılmasın diye tool_choice none verilir.
        var closedTools = hasTools ? [] : conversation.CalledToolNames.Select(name => new OpenAiTool { Name = name }).ToList();

        return new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = request.IsLongAnswer ? MaxLongAnswerTokens : Math.Clamp(request.OutputTokenLimit ?? MaxOutputTokens, 1, MaxOutputTokens),
            Messages = conversation.Messages,
            System = string.IsNullOrWhiteSpace(instructions)
                ? null
                : (MessageCreateParamsSystem)new List<TextBlockParam> { new() { Text = instructions, CacheControl = new CacheControlEphemeral() } },
            Tools = hasTools
                ? [.. AnthropicMessageMapper.MapTools(tools ?? []), .. AnthropicMessageMapper.MapWebTools(request.WebSearch)]
                : closedTools.Count > 0 ? AnthropicMessageMapper.MapTools(closedTools) : null,
            ToolChoice = closedTools.Count > 0 || (hasTools && request.IsToolUseClosed) ? (ToolChoice)new ToolChoiceNone() : null,
            // Araç döngüsünde sonraki tur aynı konuşmayı önbellekten okur; tek seferlik istekte yazma ücreti boşa gider
            CacheControl = hasTools ? new CacheControlEphemeral() : null,
            OutputConfig = ResolveEffort(request.Effort) is { } effort ? new OutputConfig { Effort = effort } : null
        };
    }

    /// <summary>Eski biçim: soru sürerken gelen talimat metinleri sırasıyla talimatın sonuna eklenir.</summary>
    private static string? AppendToolChangeTexts(string? instructions, IReadOnlyList<OpenAiInputItem> input)
    {
        var texts = input
            .Where(item => item.ToolChange is not null)
            .Select(item => item.Content as string)
            .OfType<string>()
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Select(text => text.Trim())
            .ToList();
        if (texts.Count == 0)
            return instructions;

        if (!string.IsNullOrWhiteSpace(instructions))
            texts.Insert(0, instructions);
        return string.Join("\n\n", texts);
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

    /// <summary>
    /// Yanıt bitmediyse konuşmaya eklenecek mesajlar; bittiyse null. Claude uzun süren aramayı yarıda bırakıp yanıtını geri ister;
    /// araçlar kapalıyken de bazen yalnız düşünüp metin yazmadan bitirir.
    /// </summary>
    private static List<MessageParam>? ContinueAfter(Message message, bool isToolUseClosed)
    {
        var stopReason = message.StopReason?.Raw();
        var isPaused = stopReason == "pause_turn";
        var isEmptyAnswer = isToolUseClosed && stopReason == "end_turn"
            && !message.Content.Select(block => block.Value).OfType<TextBlock>().Any(block => !string.IsNullOrWhiteSpace(block.Text));
        if (!isPaused && !isEmptyAnswer)
            return null;

        var continuation = new List<MessageParam>();
        if (message.Content.Count > 0)
            continuation.Add(new AssistantMessageParam { Content = message.Content.Select(block => new ContentBlockParam(block.Json)).ToList() });
        if (isEmptyAnswer)
            continuation.Add(new UserMessageParam { Content = AnswerRequest });
        return continuation;
    }

    /// <summary>Yanıtların token ve arama toplamı; hiç yanıt gelmediyse sonuç aynen döner.</summary>
    private static AnthropicChatResult AddUsage(AnthropicChatResult result, IReadOnlyList<Message> messages)
    {
        if (messages.Count == 0)
            return result;

        var cached = (int)messages.Sum(message => message.Usage.CacheReadInputTokens ?? 0);
        var written = (int)messages.Sum(message => message.Usage.CacheCreationInputTokens ?? 0);
        return result with
        {
            InputTokens = (int)messages.Sum(message => message.Usage.InputTokens) + cached + written,
            OutputTokens = (int)messages.Sum(message => message.Usage.OutputTokens),
            CachedTokens = cached,
            CacheWriteTokens = written,
            LongestPromptTokens = messages.Max(EstimateLongestPrompt),
            WebSearchCount = (int)messages.Sum(message => message.Usage.ServerToolUse?.WebSearchRequests ?? 0)
        };
    }

    /// <summary>
    /// Yanıt üretilirken çalışan istemlerin en uzunu. Claude yalnız toplamı verir: istem her aramada uzar ve yeni kısmı bir kez
    /// ücretlenir, bu yüzden önbellekten okunmayan giriş ile ortalama istemin büyüğü alınır.
    /// </summary>
    private static int EstimateLongestPrompt(Message message)
    {
        var usage = message.Usage;
        var fresh = usage.InputTokens + (usage.CacheCreationInputTokens ?? 0);
        var total = fresh + (usage.CacheReadInputTokens ?? 0);
        var webResultCount = message.Content.Count(block => AnthropicMessageMapper.IsWebResult(AnthropicMessageMapper.TypeOf(block.Json)));
        return (int)(webResultCount == 0 ? total : Math.Max(fresh, total / (webResultCount + 1)));
    }

    /// <param name="messages">Claude'un yanıtı; yarıda bırakıp sürdürdüyse parçaları, sırayla.</param>
    private static AnthropicChatResult ReadMessages(IReadOnlyList<Message> messages, AnthropicChatRequest request, AnthropicChatResult response)
    {
        var message = messages[^1];
        var blocks = messages.SelectMany(part => part.Content).Select(block => block.Json).ToList();
        var result = AddUsage(response, messages) with
        {
            Model = message.Model.Raw(),
            ResponseId = message.ID,
            ResponseBody = messages.Count == 1 ? JsonSerializer.Serialize(message.RawData) : JsonSerializer.Serialize(messages.Select(part => part.RawData)),
            HasWebContent = blocks.Exists(block => AnthropicMessageMapper.IsWebResult(AnthropicMessageMapper.TypeOf(block)))
        };

        var stopReason = message.StopReason?.Raw();
        if (stopReason == "refusal")
            return result with { Error = Truncate($"Claude cevap vermeyi reddetti: {message.StopDetails?.Category?.Raw() ?? "belirtilmedi"}") };

        var toolCalls = ReadToolCalls(message, blocks);
        var (text, sources) = AnthropicAnswerReader.Read(blocks, request.Input);

        // Yarıda kesilen araç çağrısının parametreleri eksik olabilir, çalıştırılmaz
        if (stopReason == "max_tokens" && (toolCalls is not null || text is null))
            return result with { Error = "Claude cevabı token sınırında yarıda kaldı." };

        if (toolCalls is null && text is null && (request.IsToolUseClosed || request.WebSearch is not null))
            return result with { Error = "Claude cevap metni yazmadı." };

        return toolCalls is null
            ? result with { IsSuccess = true, Text = stopReason == "max_tokens" ? text + TruncatedNote : text, Sources = sources }
            : result with { IsSuccess = true, ToolCalls = toolCalls };
    }

    /// <summary>
    /// Araç çağrıları; ilk çağrı yanıtın tamamını (düşünme blokları ve internette bulunan sayfalar dahil) taşır, sonraki istekte
    /// Claude'a aynen geri verilir.
    /// </summary>
    private static List<OpenAiToolCall>? ReadToolCalls(Message message, IReadOnlyList<JsonElement> blocks)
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
                ProviderContentJson = JsonSerializer.Serialize(blocks)
            }
        ];
        return toolCalls;
    }

    private static string Truncate(string text) => text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];
}
