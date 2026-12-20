using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>Nebim prosedürünün AI'a sunulan tanımı; prosedür dosyasının başlığından okunur (<see cref="Setup.NebimToolHeader"/>).</summary>
/// <param name="Name">Aracın modele verilen adı.</param>
/// <param name="ProcedureName">Nebim'de çalıştırılan prosedür.</param>
/// <param name="Parameters">Prosedürün imzasındaki bütün parametreler, imzadaki sırayla.</param>
internal sealed record NebimToolDefinition(
    string Name, string ProcedureName, string Description, IReadOnlyList<NebimToolParameter> Parameters)
{
    internal OpenAiTool ToOpenAiTool() => new()
    {
        Type = "function",
        Name = Name,
        Description = Description,
        Parameters = new OpenAiFunctionParameters
        {
            Type = "object",
            Properties = Parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.ToProperty(), StringComparer.OrdinalIgnoreCase),
            Required = Parameters.Where(parameter => parameter.IsRequired).Select(parameter => parameter.Name).ToList()
        }
    };
}

/// <param name="Name">Prosedürdeki parametre adı (@ olmadan); modele de aynı adla verilir.</param>
/// <param name="Type">Başlıktaki tip (<see cref="Types"/>).</param>
/// <param name="IsRequired">İmzada varsayılan değeri yok.</param>
internal sealed record NebimToolParameter(string Name, string Type, string Description, bool IsRequired)
{
    internal const string DefaultType = "string";

    /// <summary>Başlıktaki tip → modele verilen JSON tipi ve biçimi. Nebim'e bütün değerler metin gider.</summary>
    internal static readonly IReadOnlyDictionary<string, (string Type, string? Format)> Types =
        new Dictionary<string, (string Type, string? Format)>(StringComparer.Ordinal)
        {
            [DefaultType] = ("string", null),
            ["int"] = ("integer", null),
            ["decimal"] = ("number", null),
            ["bool"] = ("boolean", null),
            ["date"] = ("string", "date")
        };

    internal OpenAiPropertyDefinition ToProperty()
    {
        var (type, format) = Types[Type];
        return new OpenAiPropertyDefinition { Type = type, Format = format, Description = Description };
    }
}
