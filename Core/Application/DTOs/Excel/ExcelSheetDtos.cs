using System.Collections.Generic;

namespace Application.DTOs.Excel;

/// <summary>Excel'den aktarım şablonu isteği: ekranın beklediği kolonlar (sırasıyla).</summary>
/// <param name="SheetName">Doldurulacak sayfanın adı.</param>
public sealed record ExcelTemplateRequest(string? SheetName, List<ExcelTemplateColumn>? Columns);

/// <param name="Header">Kolon başlığı; dosya okunurken kolon bu adla bulunur.</param>
/// <param name="IsRequired">Boş bırakılamaz (açıklama sayfasında yazar).</param>
/// <param name="Description">Kolona ne yazılacağı.</param>
/// <param name="Sample">Örnek değer; yalnız açıklama sayfasına yazılır ki örnek satır kayıt olarak aktarılmasın.</param>
/// <param name="Options">Doluysa hücrede bu değerlerden seçim listesi açılır.</param>
/// <param name="Width">Kolon genişliği (karakter); boşsa başlığa göre.</param>
public sealed record ExcelTemplateColumn(
    string Header,
    bool IsRequired,
    string? Description,
    string? Sample,
    List<string>? Options,
    int? Width);

/// <summary>Hazırlanan şablon dosyası; sunucuda saklanmaz.</summary>
/// <param name="Content">Dosyanın içeriği (JSON'da base64).</param>
public sealed record ExcelTemplateFile(string ContentType, byte[] Content);

/// <summary>Yüklenen dosyanın ilk görünen sayfası: başlıklar ve dolu satırlar (bütün değerler metin).</summary>
public sealed record ExcelSheetResponse(IReadOnlyList<string> Headers, IReadOnlyList<ExcelSheetRow> Rows);

/// <param name="RowNumber">Satırın Excel'deki numarası; kullanıcı hatalı satırı dosyada bulsun diye döner.</param>
/// <param name="Cells">Başlıklarla aynı sırada hücre metinleri; boş hücre boş metindir.</param>
public sealed record ExcelSheetRow(int RowNumber, IReadOnlyList<string> Cells);
