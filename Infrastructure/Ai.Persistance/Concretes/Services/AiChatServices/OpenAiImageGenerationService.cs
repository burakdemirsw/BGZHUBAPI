#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Ai.Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class OpenAiImageGenerationService(
    ILlmHttpTransport transport,
    IAiChatContextService contextService,
    IAiRequestLogService aiRequestLogService,
    ICompanyAiKeyRouter companyAiKeyRouter,
    IOptions<ImageGenerationOptions> options,
    ILogger<OpenAiImageGenerationService> logger) : IImageGenerationService
{
    private const string DefaultApiUrl = "https://api.openai.com/v1/images/edits";
    private const string ResponsesPath = "/responses";
    private const string EditsPath = "/images/edits";
    /// <summary>Loga yazılan prompt'un en fazla uzunluğu.</summary>
    private const int MaxLoggedPromptLength = 4000;
    private const decimal TokensPerMillion = 1_000_000m;

    private readonly ImageGenerationOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => !string.IsNullOrWhiteSpace((await GetSettingsAsync(cancellationToken)).ApiKey);

    /// <inheritdoc />
    public async Task<GeneratedImage?> EditAsync(ImageGenerationRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Images.Count == 0)
            return null;

        var settings = await GetSettingsAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            return null;

        var url = ResolveUrl(settings.ApiUrl);
        try
        {
            var response = await companyAiKeyRouter.SendAsync(request.LogContext.CompanyId, url, settings.ApiKey,
                apiKey => transport.SendContentAsync(HttpMethod.Post, url, () => CreateContent(request), apiKey, _options.TimeoutSeconds, cancellationToken),
                cancellationToken);
            var result = response.IsSuccess ? Read(response.Body) : default;
            var error = response.IsSuccess ? null : ReadError(response.Body);
            await LogAsync(request, url, response, result, error);
            if (result.Image is null)
                logger.LogWarning("Görsel üretilemedi. Status={Status} Model={Model} Error={Error}", (int)response.StatusCode, _options.Model, error);
            return result.Image;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Görsel üretilemedi.");
            await LogAsync(request, url, null, default, ex.Message);
            return null;
        }
    }

    private async Task<AiChatProviderSettings> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var providers = await contextService.GetActiveProvidersAsync(cancellationToken);
        return providers.FirstOrDefault(p => AiProviderKind.Resolve(p.Name) == AiProviderKind.OpenAi) is { } provider
            ? await contextService.GetProviderSettingsAsync(provider.Id, cancellationToken)
            : new AiChatProviderSettings();
    }

    /// <summary>Sağlayıcının kayıtlı adresi sohbet ucudur (…/v1/responses); görsel ucu aynı kökün altındadır.</summary>
    private static string ResolveUrl(string? apiUrl)
        => apiUrl?.Trim().TrimEnd('/') is { } url && url.EndsWith(ResponsesPath, StringComparison.OrdinalIgnoreCase)
            ? url[..^ResponsesPath.Length] + EditsPath
            : DefaultApiUrl;

    private MultipartFormDataContent CreateContent(ImageGenerationRequest request)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(_options.Model), "model" },
            { new StringContent(request.Prompt), "prompt" },
            { new StringContent("1"), "n" },
            { new StringContent(request.Size ?? _options.Size), "size" },
            { new StringContent(_options.Quality), "quality" },
            { new StringContent(_options.OutputFormat), "output_format" },
        };
        if (_options.OutputFormat is "jpeg" or "webp")
            content.Add(new StringContent(_options.OutputCompression.ToString(CultureInfo.InvariantCulture)), "output_compression");
        if (!string.IsNullOrWhiteSpace(_options.InputFidelity))
            content.Add(new StringContent(_options.InputFidelity), "input_fidelity");

        foreach (var image in request.Images)
        {
            var file = new ByteArrayContent(image.Data);
            file.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
            content.Add(file, "image[]", image.FileName);
        }
        return content;
    }

    /// <summary>OpenAI'nin hata cevabındaki açıklama (örn. modelin kapandığı); okunamazsa null.</summary>
    private static string? ReadError(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String
                ? message.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Görsel ve harcanan tokenlar; cevapta görsel yoksa Image null.</summary>
    private (GeneratedImage? Image, ImageUsage? Usage) Read(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var usage = root.TryGetProperty("usage", out var usageElement) ? ReadUsage(usageElement) : null;
        var base64 = root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray().Select(item => item.TryGetProperty("b64_json", out var value) ? value.GetString() : null).FirstOrDefault(v => !string.IsNullOrEmpty(v))
            : null;
        if (base64 is null)
            return (null, usage);

        var format = root.TryGetProperty("output_format", out var formatElement) ? formatElement.GetString() : _options.OutputFormat;
        var (contentType, extension) = format switch
        {
            "png" => ("image/png", ".png"),
            "webp" => ("image/webp", ".webp"),
            _ => ("image/jpeg", ".jpg"),
        };
        return (new GeneratedImage(Convert.FromBase64String(base64), contentType, extension), usage);
    }

    private static ImageUsage ReadUsage(JsonElement usage)
    {
        var details = usage.TryGetProperty("input_tokens_details", out var value) ? value : default;
        return new ImageUsage(
            Int(usage, "input_tokens"),
            Int(usage, "output_tokens"),
            Int(usage, "total_tokens"),
            details.ValueKind == JsonValueKind.Object ? Int(details, "text_tokens") : null,
            details.ValueKind == JsonValueKind.Object ? Int(details, "image_tokens") : null);
    }

    private static int? Int(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    /// <summary>Giriş tokenları ayrılmadıysa hepsi görsel sayılır (pahalı olan); maliyet eksik yazılmasın.</summary>
    private decimal? CostOf(ImageUsage? usage)
    {
        if (usage is null || usage.OutputTokens is null)
            return null;

        var imageInput = usage.ImageTokens ?? (usage.TextTokens is null ? usage.InputTokens ?? 0 : 0);
        var textInput = usage.TextTokens ?? 0;
        var cost = textInput * _options.TextInputUsdPerMillion
            + imageInput * _options.ImageInputUsdPerMillion
            + usage.OutputTokens.Value * _options.OutputUsdPerMillion;
        return Math.Round(cost / TokensPerMillion, 6);
    }

    /// <summary>Log yazılamazsa görsel yine döner. Görseller loga yazılmaz, yalnız sayısı ve boyutu; cevaptan yalnız token sayıları.</summary>
    private async Task LogAsync(ImageGenerationRequest request, string url, LlmHttpResult? response, (GeneratedImage? Image, ImageUsage? Usage) result, string? error)
    {
        try
        {
            var isSuccess = result.Image is not null;
            var prompt = request.Prompt.Length > MaxLoggedPromptLength ? request.Prompt[..MaxLoggedPromptLength] : request.Prompt;
            await aiRequestLogService.CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: request.LogContext.CompanyId,
                UserId: request.LogContext.UserId,
                ConversationId: null,
                AssistantId: null,
                Endpoint: url,
                Model: _options.Model,
                RequestBody: JsonSerializer.Serialize(new
                {
                    prompt,
                    images = request.Images.Select(i => new { file = i.FileName, bytes = i.Data.Length }),
                    size = request.Size ?? _options.Size,
                    quality = _options.Quality,
                }),
                ResponseBody: isSuccess
                    ? JsonSerializer.Serialize(new { image_bytes = result.Image!.Data.Length, usage = result.Usage })
                    : response?.Body is { } body && !body.Contains("b64_json", StringComparison.Ordinal) ? body : null,
                StatusCode: response is { } r ? (int)r.StatusCode : null,
                IsSuccess: isSuccess,
                ErrorMessage: error ?? (response is { IsSuccess: true } && !isSuccess ? "Cevapta görsel yok." : null),
                InputTokens: result.Usage?.InputTokens,
                OutputTokens: result.Usage?.OutputTokens,
                TotalTokens: result.Usage?.TotalTokens,
                CostUsd: isSuccess ? CostOf(result.Usage) : null,
                DurationMs: response?.DurationMs,
                Source: request.LogContext.Source,
                SourceRecordId: request.LogContext.SourceRecordId));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI request log kaydedilemedi: {Error}", ex.Message);
        }
    }

    private sealed record ImageUsage(int? InputTokens, int? OutputTokens, int? TotalTokens, int? TextTokens, int? ImageTokens);
}
