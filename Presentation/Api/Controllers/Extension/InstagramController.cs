using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.Company;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Services.Instagram;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Extension;

/// <summary>
/// Panel: "Instagram ile bağlan" (Eklenti Ayarları). Şirket istekte gelmez, oturumdaki kullanıcının şirketidir; uçlar Eklenti
/// Ayarları menüsü atanmış rollere açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[MenuAccessRequired(MenuUrls.ExtensionSettings)]
[ApiController]
[Route("api/[controller]")]
public class InstagramController(IInstagramLoginService loginService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Meta'nın bağlantı penceresinin adresi; panel tarayıcıyı oraya gönderir, pencere Eklenti Ayarları'na kodla döner.</summary>
    [HttpPost("login/start")]
    public async Task<ActionResult<ApiResponse<InstagramLoginStartResponse>>> StartLoginAsync(CancellationToken cancellationToken)
    {
        var data = await loginService.StartAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<InstagramLoginStartResponse>.Success(data));
    }

    /// <summary>
    /// Pencereden dönen kodu anahtara çevirip kaydeder ve bağlantıyı test eder. Bağlanılamaması da 200 döner (IsPassed false),
    /// süresi geçen ya da tanınmayan dönüş 400 (INSTAGRAM_007).
    /// </summary>
    [HttpPost("login/complete")]
    public async Task<ActionResult<ApiResponse<CompanyExtensionConnectionTestResponse>>> CompleteLoginAsync(
        [FromBody] CompleteInstagramLoginRequest request,
        CancellationToken cancellationToken)
    {
        var data = await loginService.CompleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<CompanyExtensionConnectionTestResponse>.Success(data));
    }
}
