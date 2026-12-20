using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// Prosedür dosyasının başlığındaki AI aracı tanımını okur. Başlık kurulum metnine girmez: açıklama değişince prosedür
/// müşterilerde yeniden kurulmaz.
/// <code>
/// --#tool ad                     modele verilen ad; yoksa prosedür AI'a sunulmaz
/// --#description metin           aracın ne işe yaradığı
/// --#param Ad [tip]: açıklama    tip yazılmazsa metin; Page ve PageSize yazılmaz (<see cref="PagingParameters"/>)
/// --#returns Kolon, Kolon:tip    dönen kolonlar; tip yalnız metin değilse
/// </code>
/// Parametrelerin adı, sırası ve zorunluluğu prosedürün imzasından gelir; başlıkla imza tutmazsa hata verir.
/// </summary>
internal static partial class NebimToolHeader
{
    private const string ToolMarker = "--#tool ";
    private const string DescriptionMarker = "--#description ";
    private const string ParameterMarker = "--#param ";
    private const string ReturnsMarker = "--#returns ";
    private const string BodyStart = "AS";

    /// <summary>Listeleyen bütün prosedürlerde aynı olan parametreler.</summary>
    private static readonly IReadOnlyDictionary<string, (string Type, string Description)> PagingParameters =
        new Dictionary<string, (string Type, string Description)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Page"] = ("int", "Sayfa no, 1'den başlar. Toplam kayıt TotalCount'tadır"),
            ["PageSize"] = ("int", "Sayfadaki satır sayısı; varsayılan 50, en çok 100")
        };

    /// <param name="headerLines">CREATE satırından önceki satırlar.</param>
    /// <param name="bodyLines">CREATE satırından başlayan satırlar.</param>
    /// <returns>Araç tanımı; prosedür AI'a sunulmuyorsa <c>null</c>.</returns>
    internal static NebimToolDefinition? Parse(string procedureName, IReadOnlyList<string> headerLines, IReadOnlyList<string> bodyLines)
    {
        if (ReadValues(headerLines, ToolMarker).SingleOrDefault() is not { } toolName)
            return null;

        var description = ReadValues(headerLines, DescriptionMarker).SingleOrDefault()
            ?? throw Invalid(procedureName, $"{DescriptionMarker.Trim()} yok");
        if (ReadValues(headerLines, ReturnsMarker).SingleOrDefault() is { } columns)
            description += $" | ResponseSchema: {columns}";

        return new NebimToolDefinition(toolName, procedureName, description, ReadParameters(procedureName, headerLines, bodyLines));
    }

    private static List<NebimToolParameter> ReadParameters(string procedureName, IReadOnlyList<string> headerLines, IReadOnlyList<string> bodyLines)
    {
        var described = new Dictionary<string, (string Type, string Description)>(PagingParameters, StringComparer.OrdinalIgnoreCase);
        var written = new List<string>();
        foreach (var line in ReadValues(headerLines, ParameterMarker))
        {
            var match = ParameterLinePattern().Match(line);
            var type = match.Groups["type"].Success ? match.Groups["type"].Value : NebimToolParameter.DefaultType;
            if (!match.Success || !NebimToolParameter.Types.ContainsKey(type))
                throw Invalid(procedureName, $"parametre satırı okunamadı: {line}");

            written.Add(match.Groups["name"].Value);
            described[match.Groups["name"].Value] = (type, match.Groups["description"].Value);
        }

        var signature = ReadSignature(procedureName, bodyLines);
        // Ad imzadakiyle harfi harfine aynı yazılır: Nebim Integrator parametreyi adıyla birebir arar
        if (written.FirstOrDefault(name => !signature.Exists(parameter => parameter.Name == name)) is { } unknown)
            throw Invalid(procedureName, $"imzada olmayan parametre: {unknown}");

        return signature
            .Select(parameter => described.TryGetValue(parameter.Name, out var info)
                ? new NebimToolParameter(parameter.Name, info.Type, info.Description, parameter.IsRequired)
                : throw Invalid(procedureName, $"açıklaması olmayan parametre: {parameter.Name}"))
            .ToList();
    }

    private static List<(string Name, bool IsRequired)> ReadSignature(string procedureName, IReadOnlyList<string> bodyLines)
    {
        var lines = bodyLines.TakeWhile(line => !line.Trim().Equals(BodyStart, StringComparison.OrdinalIgnoreCase)).ToList();
        if (lines.Count == bodyLines.Count)
            throw Invalid(procedureName, $"imzanın sonu ({BodyStart} satırı) bulunamadı");

        return SignatureParameterPattern()
            .Matches(string.Join('\n', lines))
            .Select(match => (match.Groups["name"].Value, !match.Groups["default"].Success))
            .ToList();
    }

    private static IEnumerable<string> ReadValues(IReadOnlyList<string> headerLines, string marker)
        => headerLines.Where(line => line.StartsWith(marker, StringComparison.Ordinal)).Select(line => line[marker.Length..].Trim());

    private static InvalidOperationException Invalid(string procedureName, string reason)
        => new($"Nebim araç başlığı hatalı ({procedureName}): {reason}");

    [GeneratedRegex(@"^(?<name>\w+)(?: (?<type>\w+))?: (?<description>.+)$")]
    private static partial Regex ParameterLinePattern();

    [GeneratedRegex(@"@(?<name>\w+)\s+\w+(?:\([^)]*\))?(?<default>\s*=)?")]
    private static partial Regex SignatureParameterPattern();
}
