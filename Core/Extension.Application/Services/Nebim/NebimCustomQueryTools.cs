using System;
using System.Collections.Generic;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// AI'ın hazır aracı olmayan Nebim sorusunda kendi sorgusunu yazdığı araçlar. Sorgu bir kez çalışır (<see cref="RunOnce"/>) ve
/// hiçbir yere kaydedilmez; kullanıcı isterse metni BgzHub'a kaydedilir (<see cref="Save"/>) ve sonra adıyla çalışır
/// (<see cref="Run"/>). Tanımları koddadır; NebimQueries'teki <see cref="Run"/> ve <see cref="Save"/> satırları yalnız aç / kapa
/// içindir (<see cref="Save"/> kapalıysa AI kendi sorgusunu yazamaz).
/// </summary>
public static class NebimCustomQueryTools
{
    public const string DescribeTables = "describe_tables";

    /// <summary>AI'ın yazdığı sorguyu bir kez çalıştırır; kaydetmez.</summary>
    public const string RunOnce = "run_query";

    /// <summary>Kayıtlı sorguyu adıyla çalıştırır.</summary>
    public const string Run = "run_custom_query";

    /// <summary>Sorguyu BgzHub'a kaydeden sohbet aracı; yalnız kullanıcı isteyince çağrılır.</summary>
    public const string Save = "save_custom_query";

    /// <summary>Sorgunun metnini modele veren sohbet aracı (kayıtlı ya da bu sohbette çalışmış sorgu).</summary>
    public const string Read = "get_custom_query";

    /// <summary>Sorguların müşterinin Nebim veritabanında durduğu dönemin aracı; sohbete sunulmaz.</summary>
    public const string LegacyList = "list_custom_queries";

    /// <summary>Eski kayıtlarda sorgu adının önüne yazılan ek; adla birlikte gelirse atılır.</summary>
    private const string LegacyNamePrefix = "ai_custom_";

    private static readonly HashSet<string> PreparationTools = new(StringComparer.OrdinalIgnoreCase) { DescribeTables, Save, Read, LegacyList };

    /// <summary>Hazırlık adımı mı: sonucu yalnız model içindir (tablo yapısı, kayıt sonucu), ekranda tablo olarak gösterilmez.</summary>
    public static bool IsPreparation(string toolName) => PreparationTools.Contains(toolName);

    public static bool IsCustomQueryTool(string toolName)
        => IsPreparation(toolName) || IsRunOnce(toolName) || IsRun(toolName);

    public static bool IsRunOnce(string toolName) => RunOnce.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    public static bool IsRun(string toolName) => Run.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    public static bool IsSave(string toolName) => Save.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Sorgunun kayıttaki adı: küçük harf, ön eksiz.</summary>
    public static string NormalizeName(string? name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLowerInvariant();
        return normalized.StartsWith(LegacyNamePrefix, StringComparison.Ordinal) ? normalized[LegacyNamePrefix.Length..] : normalized;
    }
}
