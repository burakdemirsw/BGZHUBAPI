using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// API'ye gömülü Nebim prosedürleri (nebim-sql/procedures) ve kurucu (nebim-sql/kurucu). Yeni .sql dosyası klasöre konunca
/// pakete kendiliğinden girer.
/// </summary>
public sealed class NebimProcedurePackage
{
    internal const string InstallerName = "ai_install_object";

    private const string ProcedureResourcePrefix = "NebimSql.Procedures/";
    private const string InstallerResource = "NebimSql.Installer.sql";

    private readonly Dictionary<string, NebimProcedureScript> _scriptsByName;

    public NebimProcedurePackage()
    {
        var assembly = typeof(NebimProcedurePackage).Assembly;
        InstallerScript = ReadResource(assembly, InstallerResource).TrimStart('﻿');

        // Prosedürler ortak fonksiyonları kullanır: önce fonksiyonlar
        Scripts = assembly.GetManifestResourceNames()
            .Where(resource => resource.StartsWith(ProcedureResourcePrefix, StringComparison.Ordinal))
            .Select(resource => NebimProcedureScript.Parse(resource[ProcedureResourcePrefix.Length..^".sql".Length], ReadResource(assembly, resource)))
            .OrderByDescending(script => script.IsFunction)
            .ThenBy(script => script.Name, StringComparer.Ordinal)
            .ToList();

        _scriptsByName = Scripts.ToDictionary(script => script.Name, StringComparer.OrdinalIgnoreCase);
        Tables = Scripts.SelectMany(script => script.RequiredTables.Concat(script.ConditionalTables)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();

        var allTables = Tables.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var noTables = new HashSet<string>();
        Version = NebimProcedureScript.ComputeHash(string.Join('\n', Scripts.Select(script => script.Name + script.Render(allTables).Hash + script.Render(noTables).Hash)));
    }

    /// <summary>Kurulum sırasıyla bütün nesneler.</summary>
    internal IReadOnlyList<NebimProcedureScript> Scripts { get; }

    /// <summary>Müşteride varlığına bakılan tablolar.</summary>
    internal IReadOnlyList<string> Tables { get; }

    /// <summary>Paketin özeti; herhangi bir prosedür değişince değişir.</summary>
    internal string Version { get; }

    /// <summary>Nebim sorumlusunun bir kez çalıştırdığı kurucu.</summary>
    internal string InstallerScript { get; }

    internal bool Contains(string name) => _scriptsByName.ContainsKey(name);

    /// <summary>
    /// Kurucu ve bütün prosedürler tek dosyada. Prosedürler kurucuyla basılır ki sürüm özetleri de yazılsın; tabloya bağlı
    /// metin, dosya çalışırken veritabanındaki tablolara göre seçilir.
    /// </summary>
    internal string BuildFullScript()
    {
        var text = new StringBuilder(InstallerScript.TrimEnd()).Append("\n\n");
        foreach (var script in Scripts)
        {
            AppendInstall(text, script);
            text.Append("GO\n\n");
        }

        return text.ToString();
    }

    private static void AppendInstall(StringBuilder text, NebimProcedureScript script)
    {
        if (script.RequiredTables.Count > 0)
            text.Append("IF ").AppendJoin(" AND ", script.RequiredTables.Select(table => $"OBJECT_ID(N'dbo.{table}') IS NOT NULL")).Append('\n');

        var required = script.RequiredTables.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var conditional = script.ConditionalTables.Where(table => !required.Contains(table)).ToList();
        switch (conditional.Count)
        {
            case 0:
                AppendExec(text, script, required);
                break;
            case 1:
                text.Append("BEGIN\n");
                text.Append("IF OBJECT_ID(N'dbo.").Append(conditional[0]).Append("') IS NOT NULL\n");
                AppendExec(text, script, required.Append(conditional[0]).ToHashSet(StringComparer.OrdinalIgnoreCase));
                text.Append("ELSE\n");
                AppendExec(text, script, required);
                text.Append("END\n");
                break;
            default:
                throw new InvalidOperationException($"Nebim kurulum metni birden çok tabloya göre değişemez: {script.Name}");
        }
    }

    private static void AppendExec(StringBuilder text, NebimProcedureScript script, IReadOnlySet<string> tables)
    {
        var rendered = script.Render(tables);
        text.Append("EXEC dbo.").Append(InstallerName)
            .Append(" @Name = N'").Append(script.Name)
            .Append("', @Hash = N'").Append(rendered.Hash)
            .Append("', @Script = N'").Append(rendered.Text.Replace("'", "''")).Append("';\n");
    }

    private static string ReadResource(Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"Gömülü Nebim dosyası bulunamadı: {name}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
