#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using Anthropic.Models.Messages;

namespace Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;

/// <summary>
/// Claude'un kod ortamındaki çalışmasının akışını okur: ortamın kimliği, teslim edilen dosyalar ve ara cümleler. Dosyalar akıştan
/// toplanır: çalışma yarıda kesilse de Claude'da kalan dosyalar bilinir ve silinir.
/// </summary>
internal sealed class ClaudeFileEditReader(Action<string>? onNote)
{
    private readonly StringBuilder _text = new();
    private readonly List<string> _outputFileIds = [];

    /// <summary>Sonraki istekte geri verilir; dosyalar o ortamda durur.</summary>
    public string? ContainerId { get; private set; }

    /// <summary>Claude'un teslim ettiği dosyalar, teslim sırasıyla (aynı dosyanın önceki hâlleri dahil).</summary>
    public IReadOnlyList<string> OutputFileIds => _outputFileIds;

    public void Read(RawMessageStreamEvent streamEvent)
    {
        ArgumentNullException.ThrowIfNull(streamEvent);

        var root = streamEvent.Json;
        switch (ReadText(root, "type"))
        {
            case "message_start" when root.TryGetProperty("message", out var message):
                ReadContainer(message);
                break;
            case "message_delta" when root.TryGetProperty("delta", out var messageDelta):
                ReadContainer(messageDelta);
                break;
            case "content_block_start" when root.TryGetProperty("content_block", out var block):
                ReadBlock(block);
                break;
            case "content_block_delta" when root.TryGetProperty("delta", out var delta):
                _text.Append(ReadText(delta, "text"));
                break;
        }
    }

    /// <summary>Son araçtan sonra yazılan metin (Claude'un özeti); yoksa null. Okununca sıfırlanır.</summary>
    public string? TakeText()
    {
        var text = _text.ToString().Trim();
        _text.Clear();
        return text.Length == 0 ? null : text;
    }

    private void ReadBlock(JsonElement block)
    {
        var type = ReadText(block, "type");
        if (type == AnthropicMessageMapper.ServerToolUseType)
        {
            // Araçtan önceki metin ara cümledir
            if (TakeText() is { } note)
                onNote?.Invoke(note);
        }
        else if (type == "text")
        {
            _text.Append(ReadText(block, "text"));
        }
        else if (type == "bash_code_execution_tool_result")
        {
            ReadOutputFiles(block);
        }
    }

    private void ReadOutputFiles(JsonElement block)
    {
        if (!block.TryGetProperty("content", out var result) || result.ValueKind != JsonValueKind.Object
            || !result.TryGetProperty("content", out var outputs) || outputs.ValueKind != JsonValueKind.Array)
            return;

        foreach (var output in outputs.EnumerateArray())
        {
            if (ReadText(output, "file_id") is { } fileId)
                _outputFileIds.Add(fileId);
        }
    }

    private void ReadContainer(JsonElement owner)
    {
        if (owner.TryGetProperty("container", out var container) && ReadText(container, "id") is { } id)
            ContainerId = id;
    }

    private static string? ReadText(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
