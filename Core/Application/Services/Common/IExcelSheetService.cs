using System.IO;
using Application.DTOs.Excel;

namespace Application.Services;

/// <summary>
/// Ekranlardaki "Excel'den Aktar" için şablon hazırlama ve dosya okuma. Kolonların anlamını bilmez, hiçbir şey kaydetmez;
/// satırları ekran denetler ve kendi ekleme ucuyla kaydeder.
/// </summary>
public interface IExcelSheetService
{
    /// <summary>Başlıkları, seçim listeleri ve açıklama sayfasıyla boş şablon hazırlar.</summary>
    ExcelTemplateFile CreateTemplate(ExcelTemplateRequest request);

    /// <summary>Dosyanın (.xlsx) ilk görünen sayfasını okur; ilk dolu satır başlıktır, boş satırlar atlanır.</summary>
    ExcelSheetResponse Read(Stream file);
}
