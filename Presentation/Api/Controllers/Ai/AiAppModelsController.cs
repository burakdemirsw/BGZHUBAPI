using System.Security.Claims;
using Ai.Application.DTOs.AiAppModel;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI uygulamalarının modeli (her uygulamanın AI Ayarları ekranı): genel varsayılan ve şirkete özel seçim. Görüntüleme
/// herkese açık (şirket token'daki kullanıcının şirketi); modeli yalnız Sistem Yöneticisi değiştirir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiAppModelsController : ControllerBase
{
    private readonly IAiAppModelService _appModelService;

    public AiAppModelsController(IAiAppModelService appModelService)
    {
        _appModelService = appModelService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Uygulamanın genel / şirkete özel seçimi ve kullanılan model; Sistem Yöneticisi'ne seçenekler de döner.</summary>
    [HttpPost("get")]
    public async Task<ActionResult<ApiResponse<AiAppModelSettingsResponse>>> GetAsync([FromBody] AiAppModelRequest request, CancellationToken cancellationToken)
    {
        var data = await _appModelService.GetAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<AiAppModelSettingsResponse>.Success(data));
    }

    /// <summary>Uygulamanın modelini kaydeder; sağlayıcı boşsa seçim silinir.</summary>
    [SystemAdminRequired]
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<AiAppModelSettingsResponse>>> SaveAsync([FromBody] SaveAiAppModelRequest request, CancellationToken cancellationToken)
    {
        var data = await _appModelService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<AiAppModelSettingsResponse>.Success(data));
    }
}
