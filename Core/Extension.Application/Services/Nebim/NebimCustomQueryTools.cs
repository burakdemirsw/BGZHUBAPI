using System;
using System.Collections.Generic;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// AI'ın Nebim'de kendi sorgusunu yazıp çalıştırdığı araçlar (NebimQueries.ToolName; SP'leri client reposunda nebim-sql/ozel-sorgu).
/// </summary>
public static class NebimCustomQueryTools
{
    public const string DescribeTables = "describe_tables";
    public const string List = "list_custom_queries";
    public const string Save = "save_custom_query";
    public const string Run = "run_custom_query";

    /// <summary>Kaydedilen sorgunun Nebim'deki ad ön eki; araçlarda yazılsa da yazılmasa da aynı sorguyu gösterir.</summary>
    private const string ProcedurePrefix = "ai_custom_";

    private static readonly HashSet<string> PreparationTools = new(StringComparer.OrdinalIgnoreCase) { DescribeTables, List, Save };

    /// <summary>Sorguyu hazırlama adımı mı: sonucu yalnız model içindir (tablo yapısı, kayıt sonucu), ekranda tablo olarak gösterilmez.</summary>
    public static bool IsPreparation(string toolName) => PreparationTools.Contains(toolName);

    public static bool IsCustomQueryTool(string toolName)
        => IsPreparation(toolName) || IsRun(toolName);

    public static bool IsSave(string toolName) => Save.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    public static bool IsRun(string toolName) => Run.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Sorgunun kayıttaki adı: küçük harf, ön eksiz (Nebim'deki SP ile aynı kural).</summary>
    public static string NormalizeName(string? name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLowerInvariant();
        return normalized.StartsWith(ProcedurePrefix, StringComparison.Ordinal) ? normalized[ProcedurePrefix.Length..] : normalized;
    }
}
