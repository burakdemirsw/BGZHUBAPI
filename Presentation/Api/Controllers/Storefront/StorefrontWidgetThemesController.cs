using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Tasarım Ayarları: sitedeki sohbet penceresinin temaları (dbo.StorefrontWidgetThemes); bütün şirketlerde ortaktır, yalnız
/// Sistem Yöneticisi yönetir. Şirketin seçebileceği temalar StorefrontWidgets'ın sayfa cevabındadır (Themes), widget temayı
/// config'le okur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]")]
public class StorefrontWidgetThemesController(IStorefrontWidgetThemeService themeService) : ControllerBase
{
    /// <summary>Bütün temalar (pasifler dahil), CSS'leri ve kullanan şirket sayısıyla.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<StorefrontWidgetThemeResponse>>>> GetListAsync(CancellationToken cancellationToken)
    {
        var data = await themeService.GetListAsync(cancellationToken);
        return Ok(ApiResponse<List<StorefrontWidgetThemeResponse>>.Success(data, data.Count));
    }

    /// <summary>Tema ekler (Id boş) ya da düzeltir; kod yalnız eklerken verilir.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<StorefrontWidgetThemeResponse>>> SaveAsync(
        [FromBody] SaveStorefrontWidgetThemeRequest request,
        CancellationToken cancellationToken)
    {
        var data = await themeService.SaveAsync(request, cancellationToken);
        return Ok(ApiResponse<StorefrontWidgetThemeResponse>.Success(data));
    }

    /// <summary>Temayı siler; Klasik ve bir şirketin kullandığı tema silinmez.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(
        [FromBody] DeleteStorefrontWidgetThemeRequest request,
        CancellationToken cancellationToken)
    {
        await themeService.DeleteAsync(request.Id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Tema silindi."));
    }
}
