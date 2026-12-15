#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Claude'un yanıt bloklarından cevabın metnini ve dayandığı internet sayfalarını çıkarır.</summary>
internal static class AnthropicAnswerReader
{
    private const string TextType = "text";
    private const string SearchCitationType = "web_search_result_location";

    private sealed record FetchedPage(string Url, string? Title);

    /// <param name="blocks">Yanıtın blokları, sırayla.</param>
    /// <param name="input">İstekte verilen konuşma: cevap, sorunun önceki adımlarında açılan sayfalara da dayanabilir.</param>
    internal static (string? Text, List<AiAnswerSource>? Sources) Read(IReadOnlyList<JsonElement> blocks, IReadOnlyList<OpenAiInputItem> input)
    {
        var builder = new WebAnswerTextBuilder();
        List<FetchedPage>? pages = null;

        foreach (var block in blocks)
        {
            var type = AnthropicMessageMapper.TypeOf(block);
            if (AnthropicMessageMapper.IsServerToolBlock(type))
            {
                builder.BreakForSearch();
                continue;
            }

            if (type != TextType)
                continue;

            builder.AppendText(block.GetProperty(TextType).GetString() ?? string.Empty);
            if (block.TryGetProperty("citations", out var citations) && citations.ValueKind == JsonValueKind.Array && citations.GetArrayLength() > 0)
            {
                pages ??= ReadEarlierBlocks(input).Concat(blocks).Select(ReadPage).OfType<FetchedPage>().ToList();
                builder.AppendCitations(citations.EnumerateArray().Select(citation => ReadCitation(citation, pages)).OfType<(string, string?)>());
            }
        }

        return builder.Build();
    }

    private static IEnumerable<JsonElement> ReadEarlierBlocks(IReadOnlyList<OpenAiInputItem> input)
    {
        foreach (var item in input.Where(item => !string.IsNullOrWhiteSpace(item.ProviderContentJson)))
        {
            using var document = JsonDocument.Parse(item.ProviderContentJson!);
            foreach (var block in document.RootElement.EnumerateArray())
                yield return block.Clone();
        }
    }

    private static FetchedPage? ReadPage(JsonElement block)
        => block.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.Object
            && content.TryGetProperty("url", out var url)
            && content.TryGetProperty("content", out var page)
                ? new FetchedPage(url.GetString() ?? string.Empty, ReadText(page, "title"))
                : null;

    /// <summary>Arama sonucuna dayanan alıntı adresi taşır; açılan sayfaya dayanan alıntı yalnız sayfanın adını ve sırasını.</summary>
    private static (string Url, string? Title)? ReadCitation(JsonElement citation, List<FetchedPage> pages)
    {
        if (ReadText(citation, "type") == SearchCitationType)
            return ReadText(citation, "url") is { } url ? (url, ReadText(citation, "title")) : null;

        var title = ReadText(citation, "document_title");
        var page = (title is null ? null : pages.Find(item => item.Title == title))
            ?? (citation.TryGetProperty("document_index", out var index) && index.TryGetInt32(out var position) ? pages.ElementAtOrDefault(position) : null);
        return page is null ? null : (page.Url, page.Title);
    }

    private static string? ReadText(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
