#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Ai.Application.Services;
using Anthropic.Models.Messages;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Claude'un yanıtından ara cümleleri ve internet aramalarını okur. Araç çağrısından ya da aramadan önceki metin ara cümledir;
/// en sonda kalan metin cevabın kendisidir, bildirilmez.
/// </summary>
internal sealed class AnthropicProgressReader(Action<AiModelProgress> onProgress)
{
    private const string FetchToolName = "web_fetch";

    private readonly StringBuilder _text = new();
    private readonly Dictionary<long, OpenBlock> _openBlocks = [];

    private sealed record OpenBlock(string Type, JsonElement Content, StringBuilder InputJson);

    /// <summary>Akıştan gelen olay.</summary>
    public void Read(RawMessageStreamEvent streamEvent)
    {
        ArgumentNullException.ThrowIfNull(streamEvent);

        if (streamEvent.TryPickContentBlockStart(out var start))
        {
            var content = start.ContentBlock.Json.Clone();
            var type = AnthropicMessageMapper.TypeOf(content) ?? string.Empty;
            _openBlocks[start.Index] = new OpenBlock(type, content, new StringBuilder());
            // Akışta metin bloğu boş başlar, sonuç blokları tam gelir
            if (type != "text")
                ReadStart(type, content);
        }
        else if (streamEvent.TryPickContentBlockDelta(out var delta))
        {
            var content = delta.Delta.Json;
            if (ReadText(content, "text") is { } text)
                _text.Append(text);
            else if (ReadText(content, "partial_json") is { } partialJson && _openBlocks.TryGetValue(delta.Index, out var open))
                open.InputJson.Append(partialJson);
        }
        else if (streamEvent.TryPickContentBlockStop(out var stop) && _openBlocks.Remove(stop.Index, out var closed)
            && closed.Type == AnthropicMessageMapper.ServerToolUseType)
        {
            ReportWebStart(closed.Content, TryParse(closed.InputJson.ToString()));
        }
    }

    /// <summary>Akışsız gelen yanıtın tamamı.</summary>
    public void Read(Message message)
    {
        ArgumentNullException.ThrowIfNull(message);

        foreach (var content in message.Content.Select(block => block.Json))
        {
            var type = AnthropicMessageMapper.TypeOf(content) ?? string.Empty;
            if (type == "text")
                _text.Append(ReadText(content, "text"));
            else
                ReadStart(type, content);

            if (type == AnthropicMessageMapper.ServerToolUseType)
                ReportWebStart(content, content.TryGetProperty("input", out var input) ? input : null);
        }
    }

    private void ReadStart(string type, JsonElement content)
    {
        if (type == "tool_use" || type == AnthropicMessageMapper.ServerToolUseType)
            FlushNote();
        else if (AnthropicMessageMapper.IsWebResult(type))
            ReportWebResult(content);
    }

    private void FlushNote()
    {
        var note = _text.ToString().Trim();
        _text.Clear();
        if (note.Length > 0)
            onProgress(new AiModelProgress.Note(note));
    }

    private void ReportWebStart(JsonElement block, JsonElement? input)
    {
        if (ReadText(block, "id") is not { } id)
            return;

        var isPage = ReadText(block, "name") == FetchToolName;
        onProgress(new AiModelProgress.WebStarted(id, isPage, input is { } value ? ReadText(value, isPage ? "url" : "query") : null));
    }

    /// <summary>Arama sonucunda sayfa listesi, sayfa açmada sayfanın kendisi gelir; hata alan çağrıda ikisi de yoktur.</summary>
    private void ReportWebResult(JsonElement block)
    {
        if (ReadText(block, "tool_use_id") is not { } id || !block.TryGetProperty("content", out var content))
            return;

        var isSuccess = content.ValueKind == JsonValueKind.Array || !(ReadText(content, "type") ?? string.Empty).EndsWith("_error", StringComparison.Ordinal);
        onProgress(new AiModelProgress.WebFinished(
            id,
            isSuccess,
            content.ValueKind == JsonValueKind.Array ? content.GetArrayLength() : null,
            content.ValueKind == JsonValueKind.Object && content.TryGetProperty("content", out var page) ? ReadText(page, "title") : null));
    }

    private static JsonElement? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadText(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
