using Api.Common.Models;
using Application.DTOs.Excel;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Ekranlardaki "Excel'den Aktar" penceresinin ortak uçları: şablon hazırlar ve yüklenen dosyayı satırlara çevirir. Dosya
/// saklanmaz, kayıt eklenmez; kaydı ekran kendi ekleme ucuyla yapar (yetki ve doğrulama oradadır).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ExcelSheetsController(IExcelSheetService excelSheetService) : ControllerBase
{
    private const int MaxFileSize = 5 * 1024 * 1024;
    // Form alanlarının başlıkları da isteğe dahildir; sınırdaki dosya anlaşılır mesaj alsın diye istek sınırı biraz büyüktür.
    private const int MaxRequestSize = MaxFileSize + 1024 * 1024;

    /// <summary>Ekranın kolonlarıyla boş Excel şablonu.</summary>
    [HttpPost("template")]
    public ActionResult<ApiResponse<ExcelTemplateFile>> CreateTemplate([FromBody] ExcelTemplateRequest request)
        => Ok(ApiResponse<ExcelTemplateFile>.Success(excelSheetService.CreateTemplate(request)));

    /// <summary>Yüklenen .xlsx dosyasının ilk görünen sayfasındaki başlıklar ve satırlar (en fazla 5 MB, 500 satır).</summary>
    [HttpPost("read")]
    [RequestSizeLimit(MaxRequestSize)]
    public ActionResult<ApiResponse<ExcelSheetResponse>> Read([FromForm] ReadExcelSheetFormRequest request)
    {
        if (request.File is not { Length: > 0 } file)
            throw AppErrors.ExcelInvalidRequest("Excel dosyası seçin.");
        if (file.Length > MaxFileSize)
            throw AppErrors.ExcelInvalidRequest($"Dosya en fazla {MaxFileSize / (1024 * 1024)} MB olabilir.");

        using var stream = file.OpenReadStream();
        return Ok(ApiResponse<ExcelSheetResponse>.Success(excelSheetService.Read(stream)));
    }
}

/// <summary>Okunacak Excel dosyası.</summary>
public class ReadExcelSheetFormRequest
{
    /// <summary>.xlsx dosyası.</summary>
    public IFormFile? File { get; set; }
}
