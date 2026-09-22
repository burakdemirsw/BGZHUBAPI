using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Sağlayıcının bazen bool, bazen metin ("true", "1") ya da sayı döndürdüğü mantıksal alanları okur.
/// Çiçeksepeti dokümanında <c>isOrderStatusActive</c> string, örnek yanıtta bool olarak geçer.
/// </summary>
public sealed class FlexibleBooleanJsonConverter : JsonConverter<bool?>
{
    public override bool HandleNull => true;

    public override bool? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.Null => null,
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            JsonTokenType.Number => reader.TryGetInt64(out var number) ? number != 0 : null,
            JsonTokenType.String => ParseText(reader.GetString()),
            _ => throw new JsonException($"Beklenmeyen JSON türü: {reader.TokenType}.")
        };
    }

    public override void Write(Utf8JsonWriter writer, bool? value, JsonSerializerOptions options)
    {
        if (value is null)
            writer.WriteNullValue();
        else
            writer.WriteBooleanValue(value.Value);
    }

    private static bool? ParseText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var trimmed = text.Trim();
        if (bool.TryParse(trimmed, out var parsed))
            return parsed;

        return trimmed switch
        {
            "1" => true,
            "0" => false,
            _ => null
        };
    }
}
