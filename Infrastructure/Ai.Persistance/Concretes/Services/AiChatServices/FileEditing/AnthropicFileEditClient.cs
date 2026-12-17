#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Anthropic;
using Anthropic.Core;
using Anthropic.Exceptions;
using Anthropic.Helpers;
using Anthropic.Models.Files;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;

/// <summary>Claude'a verilen ya da Claude'un hazırladığı dosya.</summary>
/// <param name="FileName">Yalnız İngilizce harf, rakam, tire, alt çizgi ve nokta içeren ad: istek başlığında bozulmaz.</param>
internal sealed record ClaudeFile(string FileName, string ContentType, byte[] Content);

/// <param name="WorkspaceId">Şirketin çalışma alanı; yalnız kuruluş anahtarıyla verilir.</param>
/// <param name="Instructions">Her işte aynı olan kurallar.</param>
/// <param name="Task">Yapılacak iş ve dosyaların listesi.</param>
/// <param name="OnNote">Claude'un ara cümleleri oldukça bildirilir.</param>
internal sealed record ClaudeFileEditRequest(
    string ApiKey,
    string? BaseUrl,
    string? WorkspaceId,
    string Model,
    string Instructions,
    string Task,
    IReadOnlyList<ClaudeFile> Files,
    Action<string>? OnNote = null);

/// <param name="Call">Çalışmanın sonucu, token'ları ve log metinleri; <see cref="AnthropicChatResult.Text"/> Claude'un özetidir.</param>
/// <param name="Files">Hazırlanan dosyalar.</param>
/// <param name="OversizedFileNames">Sınırı aştığı için alınmayan dosyalar.</param>
/// <param name="CostUsd">İşin maliyeti; modelin fiyatı tanımlı değilse null.</param>
internal sealed record ClaudeFileEditResult(
    AnthropicChatResult Call, IReadOnlyList<ClaudeFile> Files, IReadOnlyList<string> OversizedFileNames, decimal? CostUsd = null);

/// <summary>
/// Dosyaları Claude'un kendi yöntemiyle düzenletir: dosya Claude'a yüklenir, Claude kendi kod ortamında (internete kapalı) hazır
/// Excel / Word / PDF becerileriyle kod yazıp çalıştırır, hazırladığı dosya indirilir. Yüklenen ve hazırlanan dosyalar iş bitince
/// Claude'dan silinir.
/// </summary>
internal sealed class AnthropicFileEditClient(
    IHttpClientFactory httpClientFactory,
    IAiChatConcurrencyLimiter concurrencyLimiter,
    ILogger<AnthropicFileEditClient> logger)
{
    internal const int MaxFileBytes = 15 * 1024 * 1024;

    private const string DefaultBaseUrl = "https://api.anthropic.com";
    private const string MessagesPath = "/v1/messages";
    private const int MaxOutputTokens = 32_000;
    private const int MaxRetries = 1;
    private const int MaxOutputFiles = 5;
    private const int MaxErrorLength = 500;

    // Claude uzun işi yarıda bırakıp yanıtını geri ister
    private const int MaxRequests = 8;

    // Dosya Claude'dan silinemezse bu süre sonunda kendiliğinden silinir (en az 1 saat verilebiliyor)
    private const int UploadLifetimeSeconds = 3600;

    private const string DeliveryReminder =
        "Teslim edilen dosya yok. Dosyayı hazırladıysan son hâlini \"$OUTPUT_DIR\" klasörüne kopyala, aynı komutta ls \"$OUTPUT_DIR\" çalıştır ve özetini "
        + "yeniden yaz. İstenen yapılamıyorsa nedenini yaz.";

    private static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(6);
    private static readonly TimeSpan CleanupDuration = TimeSpan.FromSeconds(15);
    private static readonly string[] SkillIds = ["xlsx", "docx", "pdf"];

    /// <summary>
    /// İşi yaptırır. Sağlayıcı hatasında, süre dolunca ve çağıranın iptalinde exception fırlatmaz, başarısız sonuç döner; yalnız
    /// sıra beklenirken gelen iptal fırlatılır.
    /// </summary>
    public async Task<ClaudeFileEditResult> EditAsync(ClaudeFileEditRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var baseUrl = string.IsNullOrWhiteSpace(request.BaseUrl) ? DefaultBaseUrl : request.BaseUrl.Trim().TrimEnd('/');
        using var slot = await concurrencyLimiter.AcquireLlmSlotAsync(cancellationToken);
        using var httpClient = httpClientFactory.CreateClient(LlmHttpTransport.HttpClientName);
        httpClient.Timeout = Timeout.InfiniteTimeSpan; // Süreyi aşağıdaki sınır yönetir
        // Adres ve kimlik açıkça verilir: sunucudaki ANTHROPIC_* ortam değişkenleri isteği başka yere yönlendirmesin
        var client = new AnthropicClient(new ClientOptions
        {
            ApiKey = request.ApiKey,
            AuthToken = null,
            BaseUrl = baseUrl,
            HttpClient = httpClient,
            MaxRetries = MaxRetries,
            Timeout = MaxDuration,
            ExtraHeaders = AnthropicAdminClient.CreateWorkspaceHeaders(request.WorkspaceId)
        });

        using var timeLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeLimit.CancelAfter(MaxDuration);

        var stopwatch = Stopwatch.StartNew();
        var reader = new ClaudeFileEditReader(request.OnNote);
        var uploadedFileIds = new List<string>();
        var messages = new List<Message>();
        var call = new AnthropicChatResult(false, null) { Model = request.Model, ApiUrl = baseUrl + MessagesPath };
        try
        {
            foreach (var file in request.Files)
                uploadedFileIds.Add(await UploadAsync(client, file, timeLimit.Token));

            var parameters = BuildParameters(request, uploadedFileIds);
            call = call with { RequestBody = JsonSerializer.Serialize(parameters.RawBodyData) };
            var summary = await RunAsync(client, parameters, reader, messages, timeLimit.Token);
            call = Complete(call, messages) with { StatusCode = 200, Text = summary };
            if (FindFailure(messages[^1], reader) is { } failure)
                return Finish(call with { Error = failure });

            var (files, oversized) = await DownloadAsync(client, reader.OutputFileIds, timeLimit.Token);
            return new ClaudeFileEditResult(call with { IsSuccess = true, DurationMs = stopwatch.ElapsedMilliseconds }, files, oversized);
        }
        catch (AnthropicApiException ex)
        {
            logger.LogWarning("Claude'a dosya düzenletilemedi. Model={Model}, StatusCode={StatusCode}", request.Model, (int)ex.StatusCode);
            return Finish(Complete(call, messages) with
            {
                Error = $"Claude API hatası: {(int)ex.StatusCode}",
                StatusCode = (int)ex.StatusCode,
                ResponseBody = ex.ResponseBody
            });
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            return Finish(Complete(call, messages) with { IsCanceled = true, Error = "Dosya düzenleme iptal edildi." });
        }
        catch (Exception) when (timeLimit.IsCancellationRequested)
        {
            logger.LogWarning("Dosya süresinde düzenlenemedi. Model={Model}", request.Model);
            return Finish(Complete(call, messages) with { Error = $"Dosya {MaxDuration.TotalMinutes:0} dakikada hazırlanamadı." });
        }
        catch (Exception ex) when (ex is AnthropicException or HttpRequestException or IOException or OperationCanceledException or TimeoutException)
        {
            logger.LogWarning(ex, "Dosya düzenlerken Claude'a ulaşılamadı. Model={Model}", request.Model);
            return Finish(Complete(call, messages) with { Error = Truncate($"Claude'a ulaşılamadı: {ex.Message}") });
        }
        finally
        {
            await DeleteAsync(client, [.. uploadedFileIds, .. reader.OutputFileIds]);
        }

        ClaudeFileEditResult Finish(AnthropicChatResult result) => new(result with { DurationMs = stopwatch.ElapsedMilliseconds }, [], []);
    }

    /// <summary>Claude işi bitirene kadar sürdürür.</summary>
    /// <param name="messages">Claude'un yanıtları sırayla eklenir; hata olsa da gelenlerin token'ı sayılır.</param>
    /// <returns>Claude'un özeti; yazmadıysa null.</returns>
    private static async Task<string?> RunAsync(
        AnthropicClient client, MessageCreateParams parameters, ClaudeFileEditReader reader, List<Message> messages, CancellationToken cancellationToken)
    {
        string? summary = null;
        var isReminded = false;
        while (true)
        {
            var aggregator = new MessageContentAggregator();
            await foreach (var streamEvent in client.Messages.CreateStreaming(parameters, cancellationToken).CollectAsync(aggregator).WithCancellation(cancellationToken))
                reader.Read(streamEvent);
            var message = aggregator.Message();
            messages.Add(message);

            var stopReason = message.StopReason?.Raw();
            var isPaused = stopReason == "pause_turn";
            if (!isPaused)
                summary = reader.TakeText() ?? summary;

            var needsReminder = stopReason == "end_turn" && reader.OutputFileIds.Count == 0 && !isReminded;
            if (messages.Count == MaxRequests || (!isPaused && !needsReminder))
                return summary;

            isReminded |= needsReminder;
            parameters = Continue(parameters, message, reader.ContainerId, needsReminder ? DeliveryReminder : null);
        }
    }

    private static async Task<string> UploadAsync(AnthropicClient client, ClaudeFile file, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(file.Content, writable: false);
        var uploaded = await client.Files.Upload(new FileUploadParams
        {
            File = new BinaryContent { Stream = stream, FileName = file.FileName, ContentType = new(file.ContentType) },
            ExpiresInSeconds = UploadLifetimeSeconds
        }, cancellationToken);
        return uploaded.ID;
    }

    private static MessageCreateParams BuildParameters(ClaudeFileEditRequest request, IReadOnlyList<string> fileIds)
    {
        var content = new List<ContentBlockParam> { new TextBlockParam { Text = request.Task } };
        content.AddRange(fileIds.Select(fileId => (ContentBlockParam)new ContainerUploadBlockParam { FileID = fileId }));

        return new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = MaxOutputTokens,
            System = new List<TextBlockParam> { new() { Text = request.Instructions } },
            Messages = [new UserMessageParam { Content = content }],
            Tools = [new CodeExecutionTool20260521()],
            Container = CreateContainer(null),
            CacheControl = new CacheControlEphemeral()
        };
    }

    /// <summary>Claude'un yanıtı aynen geri verilir ve aynı ortamda sürdürülür.</summary>
    private static MessageCreateParams Continue(MessageCreateParams parameters, Message message, string? containerId, string? userText)
    {
        var continuation = new List<MessageParam>();
        if (message.Content.Count > 0)
            continuation.Add(new AssistantMessageParam { Content = message.Content.Select(block => new ContentBlockParam(block.Json)).ToList() });
        if (userText is not null)
            continuation.Add(new UserMessageParam { Content = userText });

        return parameters with { Messages = [.. parameters.Messages, .. continuation], Container = CreateContainer(containerId) };
    }

    private static ContainerParams CreateContainer(string? id)
    {
        var skills = SkillIds.Select(skillId => new SkillParams { Type = SkillParamsType.Anthropic, SkillID = skillId, Version = "latest" }).ToList();
        return id is null ? new ContainerParams { Skills = skills } : new ContainerParams { ID = id, Skills = skills };
    }

    /// <summary>Çalışma bittiyse ve dosya teslim edildiyse null.</summary>
    private static string? FindFailure(Message message, ClaudeFileEditReader reader) => message.StopReason?.Raw() switch
    {
        "refusal" => Truncate($"Claude bu işi yapmayı reddetti: {message.StopDetails?.Category?.Raw() ?? "belirtilmedi"}"),
        "end_turn" when reader.OutputFileIds.Count > 0 => null,
        "end_turn" => "Claude dosya hazırlamadı.",
        _ => "İş çok uzun sürdü, dosya yarıda kaldı."
    };

    /// <summary>Her dosyanın son hâlini indirir; Claude denetlerken aynı dosyayı birkaç kez teslim edebilir.</summary>
    private static async Task<(List<ClaudeFile> Files, List<string> Oversized)> DownloadAsync(
        AnthropicClient client, IReadOnlyList<string> fileIds, CancellationToken cancellationToken)
    {
        var latest = new Dictionary<string, FileMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var fileId in fileIds)
        {
            var metadata = await client.Files.RetrieveMetadata(fileId, cancellationToken: cancellationToken);
            latest[metadata.Filename] = metadata;
        }

        var files = new List<ClaudeFile>();
        var oversized = new List<string>();
        foreach (var metadata in latest.Values.TakeLast(MaxOutputFiles))
        {
            if (metadata.SizeBytes > MaxFileBytes)
            {
                oversized.Add(metadata.Filename);
                continue;
            }

            using var response = await client.Files.Download(metadata.ID, cancellationToken: cancellationToken);
            await using var stream = await response.ReadAsStream(cancellationToken);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            files.Add(new ClaudeFile(metadata.Filename, metadata.MimeType, buffer.ToArray()));
        }
        return (files, oversized);
    }

    /// <summary>Müşterinin dosyası Claude'da kalmasın; silinemezse iş bozulmaz. İptal edilen işte de çalışır.</summary>
    private async Task DeleteAsync(AnthropicClient client, IReadOnlyList<string> fileIds)
    {
        if (fileIds.Count == 0)
            return;

        using var timeout = new CancellationTokenSource(CleanupDuration);
        await Task.WhenAll(fileIds.Distinct(StringComparer.Ordinal).Select(async fileId =>
        {
            try
            {
                await client.Files.Delete(fileId, cancellationToken: timeout.Token);
            }
            catch (Exception ex)
            {
                logger.LogWarning("Dosya Claude'dan silinemedi. FileId={FileId}, Error={Error}", fileId, ex.GetType().Name);
            }
        }));
    }

    /// <summary>Token'lar ve log metni. Düşünme blokları loga yazılmaz: okunamaz, yalnız yer tutar.</summary>
    private static AnthropicChatResult Complete(AnthropicChatResult call, IReadOnlyList<Message> messages)
    {
        if (messages.Count == 0)
            return call;

        var blocks = messages
            .SelectMany(message => message.Content)
            .Select(block => block.Json)
            .Where(block => AnthropicMessageMapper.TypeOf(block) is not ("thinking" or "redacted_thinking"))
            .ToList();
        return AnthropicUsage.AddTo(call, messages) with
        {
            Model = messages[^1].Model.Raw(),
            ResponseId = messages[^1].ID,
            ResponseBody = JsonSerializer.Serialize(blocks)
        };
    }

    private static string Truncate(string text) => text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];
}
