using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Connection;

/// <summary>
/// Prosedürün sonuç satırlarını Integrator'ın RunProc yanıtıyla aynı biçimde JSON dizisine çevirir: her satır kolon adlarıyla
/// bir nesne; tarih ve saatler <see cref="NebimResponseNormalizer"/>'ın yazdığı metin biçimindedir.
/// </summary>
internal static class NebimSqlRowReader
{
    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>İlk sonuç kümesini okur; kolon döndürmeyen komutlar atlanır. Sonuç kümesi yoksa boş dizi döner.</summary>
    internal static async Task<string> ReadAsync(SqlDataReader reader, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream();
        await using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartArray();

            while (reader.FieldCount == 0 && await reader.NextResultAsync(cancellationToken))
            {
            }

            var names = ReadColumnNames(reader);
            while (names.Count > 0 && await reader.ReadAsync(cancellationToken))
            {
                writer.WriteStartObject();
                for (var i = 0; i < names.Count; i++)
                {
                    writer.WritePropertyName(names[i]);
                    WriteValue(writer, reader.GetValue(i));
                }
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        // Prosedür satırlardan sonra hata verdiyse hata ancak kalan sonuçlar okununca gelir
        while (await reader.NextResultAsync(cancellationToken))
        {
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>JSON nesnesinde ad tekrar edemez: adsız ya da aynı adlı kolona sıra numarası eklenir.</summary>
    private static List<string> ReadColumnNames(SqlDataReader reader)
    {
        var names = new List<string>(reader.FieldCount);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < reader.FieldCount; i++)
        {
            var baseName = reader.GetName(i) is { Length: > 0 } columnName ? columnName : "Column";
            var name = baseName;
            for (var number = 1; !used.Add(name); number++)
                name = baseName + number.ToString(CultureInfo.InvariantCulture);

            names.Add(name);
        }

        return names;
    }

    private static void WriteValue(Utf8JsonWriter writer, object value)
    {
        switch (value)
        {
            case DBNull:
                writer.WriteNullValue();
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case byte or short or int or long:
                writer.WriteNumberValue(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            case decimal number:
                writer.WriteNumberValue(number);
                break;
            case double number:
                writer.WriteNumberValue(number);
                break;
            case float number:
                writer.WriteNumberValue(number);
                break;
            case DateTime date:
                writer.WriteStringValue(NebimResponseNormalizer.FormatDate(date));
                break;
            case DateTimeOffset date:
                writer.WriteStringValue(NebimResponseNormalizer.FormatDate(date.DateTime));
                break;
            case TimeSpan time:
                writer.WriteStringValue(NebimResponseNormalizer.FormatTime(time));
                break;
            case byte[] bytes:
                writer.WriteBase64StringValue(bytes);
                break;
            default:
                writer.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
        }
    }
}
