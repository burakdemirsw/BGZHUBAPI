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

    private static readonly HashSet<string> PreparationTools = new(StringComparer.OrdinalIgnoreCase) { DescribeTables, List, Save };

    /// <summary>Sorguyu hazırlama adımı mı: sonucu yalnız model içindir (tablo yapısı, kayıt sonucu), ekranda tablo olarak gösterilmez.</summary>
    public static bool IsPreparation(string toolName) => PreparationTools.Contains(toolName);

    public static bool IsCustomQueryTool(string toolName)
        => IsPreparation(toolName) || Run.Equals(toolName, StringComparison.OrdinalIgnoreCase);
}
