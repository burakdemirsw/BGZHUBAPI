#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.ServerSentEvents;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Enums;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// OpenAI'ın yanıtından ara cümleleri ve internet aramalarını okur. Araç çağrısından ya da aramadan önceki mesaj ara cümledir;
/// en sonda kalan mesaj cevabın kendisidir, bildirilmez.
/// </summary>
internal sealed class OpenAiProgressReader(Action<AiModelProgress> onProgress)
{
    private const string SearchAction = "search";
    private string? _message;

    /// <summary>Akışsız gelen yanıtın gövdesi.</summary>
    public void Read(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (!document.RootElement.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
                return;

            foreach (var item in output.EnumerateArray())
                ReadDoneItem(item);
        }
        catch (JsonException)
        {
            // Çözümlenemeyen yanıtı çağıran ayrıca ele alır
        }
    }

    /// <summary>Akışı sonuna kadar okur; akışsız istekle aynı yanıt gövdesini döner.</summary>
    public async Task<LlmStreamResult> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        await foreach (var serverEvent in SseParser.Create(stream).EnumerateAsync(cancellationToken))
        {
            if (!serverEvent.Data.StartsWith('{'))
                continue;

            using var document = JsonDocument.Parse(serverEvent.Data);
            var root = document.RootElement;
            switch (ReadText(root, "type"))
            {
                case "response.output_item.added" when root.TryGetProperty("item", out var added) && ReadText(added, "type") == OpenAiInputItem.WebSearchCallType:
                    FlushNote();
                    ReportWebStart(added);
                    break;

                case "response.output_item.done" when root.TryGetProperty("item", out var done):
                    ReadDoneItem(done);
                    break;

                case "response.completed" or "response.incomplete" when root.TryGetProperty("response", out var response):
                    return new LlmStreamResult(true, response.GetRawText());

                case "response.failed" or "error":
                    return new LlmStreamResult(false, serverEvent.Data);
            }
        }

        throw new HttpRequestException("AI yanıtı yarıda kesildi.");
    }

    private void ReadDoneItem(JsonElement item)
    {
        switch (ReadText(item, "type"))
        {
            case "message":
                _message = item.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array
                    ? string.Concat(content.EnumerateArray().Select(part => ReadText(part, "text")))
                    : null;
                break;

            case nameof(AiMessageSource.function_call):
                FlushNote();
                break;

            case OpenAiInputItem.WebSearchCallType when ReadText(item, "id") is { } id:
                FlushNote();
                ReportWebStart(item);
                onProgress(new AiModelProgress.WebFinished(id, ReadText(item, "status") != "failed"));
                break;
        }
    }

    private void FlushNote()
    {
        var note = _message?.Trim();
        _message = null;
        if (!string.IsNullOrEmpty(note))
            onProgress(new AiModelProgress.Note(note));
    }

    /// <summary>Arama başladığında ne arandığı bilinmeyebilir; bitince aynı kimlikle yeniden bildirilir.</summary>
    private void ReportWebStart(JsonElement item)
    {
        if (ReadText(item, "id") is not { } id)
            return;

        JsonElement? action = item.TryGetProperty("action", out var value) && value.ValueKind == JsonValueKind.Object ? value : null;
        var isPage = action is { } known && ReadText(known, "type") is { } type && type != SearchAction;
        onProgress(new AiModelProgress.WebStarted(id, isPage, action is { } details ? ReadText(details, isPage ? "url" : "query") : null));
    }

    private static string? ReadText(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
