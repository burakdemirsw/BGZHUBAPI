using System.Collections.Generic;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>Hücrenin Excel biçimi.</summary>
internal enum ExportValueKind
{
    Text = 0,
    Number = 1,
    Money = 2,
    Date = 3
}

internal sealed record ExportSheetColumn(string Header, ExportValueKind Kind);

/// <summary>
/// Excel'e yazılacak tablo. Hücreler kolonun biçimindedir (string, decimal, DateTime) ya da boştur (null).
/// </summary>
/// <param name="RecordCount">Kaynak kayıt adedi; kayıt birden çok satıra açılabilir (siparişin ürünleri).</param>
internal sealed record ExportSheet(
    IReadOnlyList<ExportSheetColumn> Columns,
    IReadOnlyList<object?[]> Rows,
    int RecordCount);
