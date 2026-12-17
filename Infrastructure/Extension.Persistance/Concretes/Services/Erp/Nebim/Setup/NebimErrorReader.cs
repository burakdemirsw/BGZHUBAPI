using System;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// Nebim'den gelen SQL hata metnini okur. Metin sunucunun dilindedir; hata numarası ve alan adları dilden bağımsızdır:
/// <c>Error No : 2812 … Procedure Name : ai_run_query … Error Desc : …</c> (Integrator'da satır sonları JSON kaçışlı gelir).
/// SQL Server yolu hatayı <see cref="Format"/> ile aynı biçimde yazar.
/// </summary>
internal static partial class NebimErrorReader
{
    /// <summary>SQL Server: saklı yordam bulunamadı.</summary>
    private const string MissingProcedureError = "2812";

    internal static bool IsMissingProcedure(string? error, string procedureName)
    {
        if (string.IsNullOrEmpty(error) || ErrorNumber().Match(error) is not { Success: true } number || number.Groups[1].Value != MissingProcedureError)
            return false;

        var name = ProcedureName().Match(error);
        return name.Success && name.Groups[1].Value.Equals(procedureName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Açıklamadaki tırnak, ters bölü ve satır sonu <see cref="Describe"/>'ın okuduğu yeri kesmesin diye değiştirilir.</summary>
    internal static string Format(int number, string procedureName, string description)
    {
        var text = string.Join(' ', description.Replace('"', '\'').Replace('\\', '/').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return $"Error No : {number} Procedure Name : {procedureName} Error Desc : {text}";
    }

    /// <summary>Hatanın yalnız açıklaması; bulunamazsa metnin başı.</summary>
    internal static string Describe(string error, int maxLength)
    {
        var description = ErrorDescription().Match(error);
        var text = (description.Success ? UnescapeJson(description.Groups[1].Value) : error).Trim();
        return text.Length > maxLength ? text[..maxLength].TrimEnd() + "…" : text;
    }

    /// <summary>HTTP hatasında gövde ham JSON olarak gelir (<c>\u0027</c>); kaçış yoksa metin olduğu gibi kalır.</summary>
    private static string UnescapeJson(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<string>($"\"{text}\"") ?? text;
        }
        catch (JsonException)
        {
            return text;
        }
    }

    [GeneratedRegex(@"Error No\s*:\s*(\d+)")]
    private static partial Regex ErrorNumber();

    [GeneratedRegex(@"Procedure Name\s*:\s*(?:dbo\.)?([A-Za-z0-9_]+)")]
    private static partial Regex ProcedureName();

    [GeneratedRegex(@"Error Desc\s*:\s*((?:(?!\\r|\\n|[\r\n""]).)+)")]
    private static partial Regex ErrorDescription();
}
