#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ai.Application.Services;
using Anthropic.Models.Messages;
using Domain.Enums;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Claude'a gidecek mesajlar ve bu mesajlarda çağrısı geçen araçların adları.</summary>
internal sealed record AnthropicConversation(List<MessageParam> Messages, IReadOnlyCollection<string> CalledToolNames);

/// <summary>
/// Sohbetin ortak biçimini (<see cref="OpenAiInputItem"/>, <see cref="OpenAiTool"/>) Claude Messages API biçimine çevirir.
/// Claude'un kuralları: ilk mesaj kullanıcınındır, her araç çağrısının sonucu hemen sonraki kullanıcı mesajındadır ve aynı
/// yanıttaki çağrıların sonuçları tek mesajda toplanır.
/// </summary>
internal static class AnthropicMessageMapper
{
    private const string ConversationStart = "(Önceki konuşmanın devamı)";
    private const string UnreadableImage = "[Görsel okunamadı]";
    private const string DataUriPrefix = "data:";
    private const string Base64Marker = ";base64,";

    private static readonly JsonSerializerOptions SchemaOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly Dictionary<string, MediaType> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = MediaType.ImageJpeg,
        ["image/jpg"] = MediaType.ImageJpeg,
        ["image/png"] = MediaType.ImagePng,
        ["image/gif"] = MediaType.ImageGif,
        ["image/webp"] = MediaType.ImageWebP
    };

    /// <param name="input">Sohbetin kayıtları.</param>
    /// <param name="isThinkingIncluded">Claude'un önceki yanıtları düşünme bloklarıyla aynen geri verilsin mi; değilse yalnız araç çağrıları yazılır.</param>
    internal static AnthropicConversation MapConversation(IReadOnlyList<OpenAiInputItem> input, bool isThinkingIncluded)
    {
        var answeredCallIds = input
            .Where(item => item.Type == nameof(AiMessageSource.function_call_output) && item.CallId is not null)
            .Select(item => item.CallId!)
            .ToHashSet(StringComparer.Ordinal);
        var echoedCallIds = new HashSet<string>(StringComparer.Ordinal);
        var calledTools = new HashSet<string>(StringComparer.Ordinal);
        var turns = new List<Turn>();

        foreach (var item in input)
        {
            switch (item.Type)
            {
                case OpenAiInputItem.ReasoningType:
                    // Başka sağlayıcının düşünme kaydında ham içerik yoktur, atlanır
                    if (isThinkingIncluded && ReadEchoBlocks(item.ProviderContentJson, answeredCallIds) is { } echo)
                    {
                        echoedCallIds.UnionWith(echo.CallIds);
                        foreach (var block in echo.Blocks)
                            Append(turns, isAssistant: true, block);
                    }
                    break;

                case nameof(AiMessageSource.function_call):
                    if (item.CallId is null || item.Name is null || !answeredCallIds.Contains(item.CallId))
                        break;

                    calledTools.Add(item.Name);
                    if (!echoedCallIds.Contains(item.CallId))
                        Append(turns, isAssistant: true, new ToolUseBlockParam { ID = ToCallId(item.CallId), Name = item.Name, Input = ParseArguments(item.Arguments) });
                    break;

                case nameof(AiMessageSource.function_call_output):
                    if (item.CallId is not null)
                        Append(turns, isAssistant: false, new ToolResultBlockParam { ToolUseID = ToCallId(item.CallId), Content = item.Output ?? string.Empty });
                    break;

                default:
                    var isAssistant = item.Role == nameof(AiMessageSource.assistant);
                    foreach (var block in MapContent(item.Content))
                        Append(turns, isAssistant, block);
                    break;
            }
        }

        if (turns.Count > 0 && turns[0].IsAssistant)
            turns.Insert(0, new Turn(false, [new TextBlockParam { Text = ConversationStart }]));

        var messages = turns
            .Select(turn => turn.IsAssistant
                ? (MessageParam)new AssistantMessageParam { Content = turn.Blocks }
                : new UserMessageParam { Content = turn.Blocks })
            .ToList();
        return new AnthropicConversation(messages, calledTools);
    }

    internal static List<ToolUnion> MapTools(IEnumerable<OpenAiTool> tools)
        => tools
            .DistinctBy(tool => tool.Name, StringComparer.Ordinal)
            .Select(tool => (ToolUnion)new Tool
            {
                Name = tool.Name,
                Description = tool.Description ?? string.Empty,
                InputSchema = new InputSchema
                {
                    Properties = (tool.Parameters?.Properties ?? [])
                        .ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value, SchemaOptions)),
                    Required = tool.Parameters?.Required ?? []
                }
            })
            .ToList();

    // Claude kimlikte yalnız harf, rakam, "_" ve "-" kabul eder; başka sağlayıcıdan kalan kimliklerde başka karakter olabilir.
    private static string ToCallId(string callId)
        => string.Concat(callId.Select(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' ? c : '_'));

    private sealed record Turn(bool IsAssistant, List<ContentBlockParam> Blocks);

    private static void Append(List<Turn> turns, bool isAssistant, ContentBlockParam block)
    {
        if (turns.Count == 0 || turns[^1].IsAssistant != isAssistant)
            turns.Add(new Turn(isAssistant, []));

        turns[^1].Blocks.Add(block);
    }

    /// <summary>
    /// Claude'un önceki yanıtının blokları. Yanıttaki çağrılardan birinin sonucu yoksa null: eksik sonuçlu yanıt isteğin
    /// tamamını geçersiz yapar.
    /// </summary>
    private static (List<ContentBlockParam> Blocks, List<string> CallIds)? ReadEchoBlocks(string? contentJson, IReadOnlySet<string> answeredCallIds)
    {
        if (string.IsNullOrWhiteSpace(contentJson))
            return null;

        using var document = JsonDocument.Parse(contentJson);
        var blocks = document.RootElement.EnumerateArray().Select(block => block.Clone()).ToList();
        var callIds = blocks
            .Where(block => block.GetProperty("type").GetString() == "tool_use")
            .Select(block => block.GetProperty("id").GetString()!)
            .ToList();

        return callIds.TrueForAll(answeredCallIds.Contains)
            ? (blocks.ConvertAll(block => new ContentBlockParam(block)), callIds)
            : null;
    }

    // Boş metin bloğu reddedilir; boş içerik mesaj üretmez.
    private static IEnumerable<ContentBlockParam> MapContent(object? content)
    {
        switch (content)
        {
            case string text when !string.IsNullOrWhiteSpace(text):
                yield return new TextBlockParam { Text = text };
                break;

            case IEnumerable<OpenAiContentPart> parts:
                foreach (var part in parts)
                {
                    if (!string.IsNullOrWhiteSpace(part.ImageUrl))
                        yield return MapImage(part.ImageUrl);
                    else if (!string.IsNullOrWhiteSpace(part.Text))
                        yield return new TextBlockParam { Text = part.Text };
                }
                break;
        }
    }

    private static ContentBlockParam MapImage(string imageUrl)
    {
        if (!imageUrl.StartsWith(DataUriPrefix, StringComparison.OrdinalIgnoreCase))
            return new ImageBlockParam { Source = new UrlImageSource { Url = imageUrl } };

        var markerIndex = imageUrl.IndexOf(Base64Marker, StringComparison.OrdinalIgnoreCase);
        return markerIndex > 0 && ImageTypes.TryGetValue(imageUrl[DataUriPrefix.Length..markerIndex], out var mediaType)
            ? new ImageBlockParam { Source = new Base64ImageSource { Data = imageUrl[(markerIndex + Base64Marker.Length)..], MediaType = mediaType } }
            : new TextBlockParam { Text = UnreadableImage };
    }

    private static Dictionary<string, JsonElement> ParseArguments(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
            return [];

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(arguments) ?? [];
        }
        catch (JsonException)
        {
            return new Dictionary<string, JsonElement> { ["raw"] = JsonSerializer.SerializeToElement(arguments) };
        }
    }
}
