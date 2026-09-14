using System;
using System.Text.Json;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

internal static class LlmPlannerJsonExtractor
{
    public static string? ExtractSinglePlanJson(string? rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse))
            return null;

        var trimmed = StripCodeFences(rawResponse.Trim());

        if (TryExtractFromJsonDocument(trimmed, out var jsonFromDocument))
            return jsonFromDocument;

        // Metin içine gömülü her '{' için dengeli kapanışı bulup dener. Tek bir en dış
        // '{' ... '}' dilimi almak, açıklama metni veya birden fazla nesne varsa başarısız olur.
        for (var index = trimmed.IndexOf('{'); index >= 0; index = trimmed.IndexOf('{', index + 1))
        {
            var candidate = ReadBalancedObject(trimmed, index);
            if (candidate is null)
                continue;

            if (TryExtractFromJsonDocument(candidate, out var jsonFromCandidate))
                return jsonFromCandidate;
        }

        return null;
    }

    /// <summary>
    /// Modelin sardığı ```json ... ``` bloklarını temizler.
    /// </summary>
    private static string StripCodeFences(string value)
    {
        if (!value.Contains("```", StringComparison.Ordinal))
            return value;

        var start = value.IndexOf("```", StringComparison.Ordinal);
        var newLine = value.IndexOf('\n', start);
        if (newLine < 0)
            return value;

        var end = value.IndexOf("```", newLine, StringComparison.Ordinal);
        return end < 0
            ? value[(newLine + 1)..].Trim()
            : value[(newLine + 1)..end].Trim();
    }

    /// <summary>
    /// Verilen konumdaki '{' için string literalleri ve kaçış karakterlerini dikkate alarak
    /// dengeli kapanış parantezini bulur.
    /// </summary>
    private static string? ReadBalancedObject(string value, int start)
    {
        var depth = 0;
        var inString = false;
        var escaped = false;

        for (var i = start; i < value.Length; i++)
        {
            var current = value[i];

            if (inString)
            {
                if (escaped)
                    escaped = false;
                else if (current == '\\')
                    escaped = true;
                else if (current == '"')
                    inString = false;

                continue;
            }

            switch (current)
            {
                case '"':
                    inString = true;
                    break;
                case '{':
                    depth++;
                    break;
                case '}':
                    depth--;
                    if (depth == 0)
                        return value[start..(i + 1)];
                    break;
            }
        }

        return null;
    }

    private static bool TryExtractFromJsonDocument(string json, out string? planJson)
    {
        planJson = null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (TryFindPlanObject(document.RootElement, out var planElement))
            {
                planJson = planElement.GetRawText();
                return true;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static bool TryFindPlanObject(JsonElement element, out JsonElement planElement)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("table", out var table)
                && table.ValueKind == JsonValueKind.String)
            {
                planElement = element;
                return true;
            }

            foreach (var property in element.EnumerateObject())
            {
                if (TryFindPlanObject(property.Value, out planElement))
                    return true;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (TryFindPlanObject(item, out planElement))
                    return true;
            }
        }

        planElement = default;
        return false;
    }
}
