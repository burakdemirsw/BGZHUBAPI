using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// Bir Nebim prosedürünün / fonksiyonunun kurulum metni (API reposunda nebim-sql/procedures). Müşteride olmayabilecek tabloya
/// bağlı satırlar işaretlidir; metin müşterideki tablolara göre çözülür:
/// <code>
/// --#requires Tablo    tablo yoksa nesne kurulmaz (başlıkta)
/// --#if Tablo          tablo varsa kullanılan satırlar
/// --#else              tablo yoksa kullanılan satırlar; "--@ " ile yazılır ki dosya elle de çalışsın
/// --#end
/// </code>
/// AI'a sunulan prosedürün araç tanımı da başlıktadır (<see cref="NebimToolHeader"/>).
/// </summary>
internal sealed class NebimProcedureScript
{
    private const string CreateStatement = "CREATE OR ALTER ";
    private const string RequiresMarker = "--#requires ";
    private const string IfMarker = "--#if ";
    private const string ElseMarker = "--#else";
    private const string EndMarker = "--#end";
    private const string AlternativePrefix = "--@ ";
    private const string BatchSeparator = "GO";

    private readonly string[] _bodyLines;

    /// <summary>Çözülmüş metin ve özeti.</summary>
    internal sealed record Rendered(string Text, string Hash);

    private NebimProcedureScript(string name, bool isFunction, string[] requiredTables, string[] conditionalTables, string[] bodyLines, NebimToolDefinition? tool)
    {
        Name = name;
        IsFunction = isFunction;
        RequiredTables = requiredTables;
        ConditionalTables = conditionalTables;
        _bodyLines = bodyLines;
        Tool = tool;
    }

    internal string Name { get; }

    internal bool IsFunction { get; }

    /// <summary>Olmadan nesnenin kurulamadığı tablolar.</summary>
    internal IReadOnlyList<string> RequiredTables { get; }

    /// <summary>Varlığına göre metnin değiştiği tablolar.</summary>
    internal IReadOnlyList<string> ConditionalTables { get; }

    /// <summary>Prosedürün AI aracı; sunulmuyorsa <c>null</c>.</summary>
    internal NebimToolDefinition? Tool { get; }

    internal static NebimProcedureScript Parse(string name, string content)
    {
        // Özet satır sonu biçiminden (git, Windows) etkilenmesin
        var lines = content.TrimStart('﻿').Replace("\r\n", "\n").Split('\n').Select(line => line.TrimEnd()).ToArray();
        var start = Array.FindIndex(lines, line => line.StartsWith(CreateStatement, StringComparison.Ordinal));
        if (start < 0)
            throw new InvalidOperationException($"Nebim kurulum metninde CREATE OR ALTER yok: {name}");

        var isFunction = lines[start].StartsWith($"{CreateStatement}FUNCTION [dbo].[{name}]", StringComparison.Ordinal);
        if (!isFunction && !lines[start].StartsWith($"{CreateStatement}PROCEDURE [dbo].[{name}]", StringComparison.Ordinal))
            throw new InvalidOperationException($"Nebim kurulum metnindeki nesne adı dosya adıyla aynı değil: {name}");

        var end = Array.FindLastIndex(lines, line => line.Equals(BatchSeparator, StringComparison.OrdinalIgnoreCase));
        var body = lines[start..(end > start ? end : lines.Length)];

        return new NebimProcedureScript(
            name,
            isFunction,
            lines[..start].Where(line => line.StartsWith(RequiresMarker, StringComparison.Ordinal)).Select(line => line[RequiresMarker.Length..].Trim()).ToArray(),
            body.Where(line => line.StartsWith(IfMarker, StringComparison.Ordinal)).Select(line => line[IfMarker.Length..].Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            body,
            NebimToolHeader.Parse(name, lines[..start], body));
    }

    /// <param name="existingTables">Müşterinin Nebim veritabanında bulunan tablolar; harf büyüklüğü ayrılmaz.</param>
    internal Rendered Render(IReadOnlySet<string> existingTables)
    {
        var text = new StringBuilder();
        // null: koşul dışında; true / false: koşulun tuttuğu / tutmadığı bölüm
        bool? isTableFound = null;
        var isElse = false;

        foreach (var line in _bodyLines)
        {
            if (line.StartsWith(IfMarker, StringComparison.Ordinal))
            {
                if (isTableFound is not null)
                    throw new InvalidOperationException($"Nebim kurulum metninde iç içe koşul kullanılamaz: {Name}");
                isTableFound = existingTables.Contains(line[IfMarker.Length..].Trim());
            }
            else if (line == ElseMarker)
            {
                isElse = true;
            }
            else if (line == EndMarker)
            {
                (isTableFound, isElse) = (null, false);
            }
            else if (isTableFound is null || (isTableFound.Value && !isElse))
            {
                text.Append(line).Append('\n');
            }
            else if (!isTableFound.Value && isElse)
            {
                text.Append(line.StartsWith(AlternativePrefix, StringComparison.Ordinal) ? line[AlternativePrefix.Length..] : line).Append('\n');
            }
        }

        if (isTableFound is not null)
            throw new InvalidOperationException($"Nebim kurulum metninde koşul kapatılmamış: {Name}");

        var rendered = text.ToString().Trim();
        return new Rendered(rendered, ComputeHash(rendered));
    }

    internal static string ComputeHash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
