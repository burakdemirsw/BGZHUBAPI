using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet → Nebim hazırlığı: sohbetin okuma prosedürlerinin şirketin Nebim'ine kurulması. Kullanıcı yalnız kendi
/// şirketininkini görür ve başlatır. Kart AI Sohbet → Ayarlar → Eklentiler'de ve Kurulum Sihirbazı'ndadır; uçlar bu iki menüden
/// biri olan role açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[MenuAccessRequired(MenuUrls.AiChatExtensions, MenuUrls.AiChatSetup)]
[ApiController]
[Route("api/[controller]")]
public class NebimProcedureSetupController(INebimProcedureSetupService setupService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Son kurulumun durumu.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<NebimProcedureSetupResponse>>> GetAsync(CancellationToken cancellationToken)
    {
        var data = await setupService.GetAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<NebimProcedureSetupResponse>.Success(data));
    }

    /// <summary>Kontrolü ve eksiklerin kurulumunu arka planda başlatır.</summary>
    [HttpPost("start")]
    public async Task<ActionResult<ApiResponse<NebimProcedureSetupResponse>>> StartAsync(CancellationToken cancellationToken)
    {
        var data = await setupService.StartAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<NebimProcedureSetupResponse>.Success(data));
    }

    /// <summary>Nebim sorumlusunun çalıştıracağı dosya; <c>full=true</c> bütün prosedürleri içerir.</summary>
    [HttpGet("script")]
    public ActionResult<ApiResponse<NebimProcedureScriptResponse>> GetScript([FromQuery] bool full)
        => Ok(ApiResponse<NebimProcedureScriptResponse>.Success(setupService.GetScript(full)));
}
