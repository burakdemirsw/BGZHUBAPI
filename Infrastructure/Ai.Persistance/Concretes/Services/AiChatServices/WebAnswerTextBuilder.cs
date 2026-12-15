#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// İnternette arayan modelin parça parça gelen cevabını tek metne çevirir: dayanılan sayfalar sırayla numaralanır, metne
/// <c>[1]</c> işareti konur. Modelin aramadan önce yazdığı ara cümleler ("şimdi arıyorum") cevaba girmez.
/// </summary>
internal sealed class WebAnswerTextBuilder
{
    /// <summary>Bundan uzun ya da birkaç paragraflı metin ara cümle değil, cevabın parçasıdır.</summary>
    private const int MaxInterimLength = 300;

    private readonly List<AiAnswerSource> _sources = [];
    private readonly List<string> _sections = [];
    private readonly StringBuilder _current = new();
    private bool _isCurrentCited;
    private string? _lastDroppedSection;

    /// <summary>Aynı satırda art arda aynı işaret yazılmasın.</summary>
    private int? _markerOnLine;

    internal void AppendText(string text)
    {
        _current.Append(text);
        if (text.Contains('\n'))
            _markerOnLine = null;
    }

    /// <summary>Son yazılan metnin dayandığı sayfalar; işaret metnin sonundaki boşluktan önce durur.</summary>
    internal void AppendCitations(IEnumerable<(string Url, string? Title)> citations)
    {
        var cited = citations.Where(citation => IsWebUrl(citation.Url)).Select(citation => Register(citation.Url, citation.Title)).Distinct().ToList();
        if (cited.Count == 0)
            return;

        _isCurrentCited = true;
        var numbers = cited.Where(number => number != _markerOnLine).ToList();
        if (numbers.Count == 0)
            return;

        var end = _current.Length;
        while (end > 0 && char.IsWhiteSpace(_current[end - 1]))
            end--;

        _current.Insert(end, string.Concat(numbers.Select(number => $" [{number}]")));
        _markerOnLine = numbers[^1];
    }

    /// <summary>Model araya arama / sayfa açma koydu: buraya kadar yazılan kısa metin, bir sayfaya dayanmıyorsa ara cümledir.</summary>
    internal void BreakForSearch() => CloseSection(isLast: false);

    /// <summary>
    /// Metindeki <c>[ad](adres)</c> bağlantılarından kaynak olanları <c>[1]</c> işaretine çevirir (OpenAI kaynağı metnin içine
    /// yazar). Kaynaklar metne yazılmadıysa işaretler sona konur.
    /// </summary>
    internal void AppendLinkedText(string text, IReadOnlyList<(string Url, string? Title)> citations)
    {
        _current.Append(LinkedSource.Replace(text, match =>
        {
            var citation = citations.FirstOrDefault(item => string.Equals(item.Url, match.Groups["url"].Value, StringComparison.Ordinal));
            return citation.Url is null ? match.Value : $"[{Register(citation.Url, citation.Title)}]";
        }));
        if (_sources.Count == 0)
            AppendCitations(citations);
    }

    internal (string? Text, List<AiAnswerSource>? Sources) Build()
    {
        CloseSection(isLast: true);
        var text = _sections.Count > 0 ? string.Join("\n\n", _sections) : _lastDroppedSection;
        return (text, _sources.Count > 0 ? _sources : null);
    }

    private void CloseSection(bool isLast)
    {
        var section = _current.ToString().Trim();
        if (section.Length > 0)
        {
            if (isLast || _isCurrentCited || section.Length > MaxInterimLength || section.Contains('\n'))
                _sections.Add(section);
            else
                _lastDroppedSection = section;
        }

        _current.Clear();
        _isCurrentCited = false;
        _markerOnLine = null;
    }

    private int Register(string url, string? title)
    {
        if (_sources.Find(source => string.Equals(source.Url, url, StringComparison.Ordinal)) is { } known)
            return known.Number;

        var name = string.IsNullOrWhiteSpace(title) ? HostOf(url) : title.Trim();
        _sources.Add(new AiAnswerSource(_sources.Count + 1, name, url));
        return _sources.Count;
    }

    private static bool IsWebUrl(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    private static string HostOf(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : url;

    /// <summary>"([site.com](https://…))" ya da "[site.com](https://…)"; dıştaki parantez de işaretle değişir.</summary>
    private static readonly Regex LinkedSource = new(
        @"\(\[[^\]\n]*\]\((?<url>https?://[^\s)]+)\)\)|\[[^\]\n]*\]\((?<url>https?://[^\s)]+)\)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
}
