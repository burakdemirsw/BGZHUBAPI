using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Sağlayıcının sayı, metin ("20", "%20", "20,5") ya da boş döndürebildiği tutar / oran alanlarını okur.
/// Okunamayan değer hata vermez, boş (null) sayılır: tek ürünün tuhaf değeri bütün listeyi düşürmesin.
/// </summary>
public sealed class FlexibleDecimalJsonConverter : JsonConverter<decimal?>
{
    public override bool HandleNull => true;

    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.Number:
                return reader.TryGetDecimal(out var number) ? number : null;
            case JsonTokenType.String:
                return Parse(reader.GetString());
            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is null)
            writer.WriteNullValue();
        else
            writer.WriteNumberValue(value.Value);
    }

    private static decimal? Parse(string? text)
    {
        var value = text?.Trim().Trim('%').Trim();
        if (string.IsNullOrEmpty(value))
            return null;

        // Yalnız virgül varsa ondalık ayracıdır ("20,5"); ikisi birden varsa virgül binlik ayracıdır ("1,250.50").
        if (value.Contains(',') && !value.Contains('.'))
            value = value.Replace(',', '.');
        else
            value = value.Replace(",", string.Empty);

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var result) ? result : null;
    }
}
