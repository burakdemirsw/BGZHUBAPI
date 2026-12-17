using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Apps;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Panel: uygulama kurulum sihirbazları. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.</summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AppSetupController(IAppSetupService appSetupService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Sihirbaz bitince çağrılır; şirketin yöneticilerine uygulama başına bir kez "kurulum tamamlandı" maili gider.</summary>
    [HttpPost("completed")]
    public async Task<ActionResult<ApiResponse<object>>> ReportCompletedAsync(
        [FromBody] AppSetupCompletedRequest request, CancellationToken cancellationToken)
    {
        await appSetupService.ReportCompletedAsync(CurrentUserId, request.AppCode, cancellationToken);
        return Ok(ApiResponse<object>.NoContent(""));
    }
}
