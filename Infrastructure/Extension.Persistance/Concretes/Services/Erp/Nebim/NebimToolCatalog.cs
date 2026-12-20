using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;
using Extension.Application.Services.ConnectionTest;
using Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// API'deki bütün Nebim araçları: prosedür dosyalarının başlıklarında tanımlı olanlar ve AI'ın yazdığı sorguyu çalıştıranlar.
/// Şirkete göre değişmez; şirkete sunulanları <see cref="NebimCustomQueryToolRouter"/> seçer.
/// </summary>
public sealed class NebimToolCatalog
{
    private readonly Dictionary<string, NebimToolDefinition> _proceduresByTool;

    public NebimToolCatalog(NebimProcedurePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        _proceduresByTool = package.Scripts
            .Select(script => script.Tool)
            .OfType<NebimToolDefinition>()
            .OrderBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(tool => tool.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Prosedür araçları, ada göre sıralı.</summary>
    internal IReadOnlyCollection<NebimToolDefinition> Procedures => _proceduresByTool.Values;

    internal NebimToolDefinition? FindProcedure(string toolName) => _proceduresByTool.GetValueOrDefault(toolName);

    /// <summary>Eklentinin koddaki araçları (Araç İzinleri kaydı için); eklenti Nebim değilse boş.</summary>
    internal IReadOnlyList<OpenAiTool> GetTools(string extensionCode)
        => ExtensionConnectionTestCodes.Nebim.Equals(extensionCode, StringComparison.OrdinalIgnoreCase)
            ? [.. Procedures.Select(tool => tool.ToOpenAiTool()), .. QueryTools()]
            : [];

    internal bool Contains(string toolName)
        => _proceduresByTool.ContainsKey(toolName) || QueryTools().Any(tool => tool.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase));

    /// <summary>AI'ın yazdığı sorguyu çalıştıran araçlar.</summary>
    internal static IReadOnlyList<OpenAiTool> QueryTools() => [NebimCustomQueryToolDefinitions.Run(), NebimCustomQueryToolDefinitions.RunOnce()];
}
