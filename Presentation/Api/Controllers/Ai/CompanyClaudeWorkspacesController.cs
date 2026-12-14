using Ai.Application.DTOs.CompanyClaudeWorkspace;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Şirketin Claude çalışma alanı (şirket detayı → AI Anahtarı). Bütün uçlar yalnız Sistem Yöneticisi'ne açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]/{companyId:guid}")]
public class CompanyClaudeWorkspacesController(ICompanyClaudeWorkspaceService service) : ControllerBase
{
    /// <summary>Alanın durumu.</summary>
    [HttpPost("get")]
    public async Task<ActionResult<ApiResponse<CompanyClaudeWorkspaceResponse>>> GetAsync(Guid companyId, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyClaudeWorkspaceResponse>.Success(await service.GetAsync(companyId, cancellationToken)));

    /// <summary>Claude'da şirket adına alan açar, şirketin isteklerini oraya geçirir.</summary>
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<CompanyClaudeWorkspaceResponse>>> CreateAsync(Guid companyId, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyClaudeWorkspaceResponse>.Success(await service.CreateAsync(companyId, cancellationToken)));

    /// <summary>Şirketin kendi alanını açar / kapatır (kapalıyken ortak anahtar kullanılır).</summary>
    [HttpPost("set-enabled")]
    public async Task<ActionResult<ApiResponse<CompanyClaudeWorkspaceResponse>>> SetEnabledAsync(Guid companyId, [FromBody] SetCompanyClaudeWorkspaceEnabledRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyClaudeWorkspaceResponse>.Success(await service.SetEnabledAsync(companyId, request, cancellationToken)));

    /// <summary>Bu ayki harcama (Claude'dan okunur).</summary>
    [HttpPost("usage")]
    public async Task<ActionResult<ApiResponse<CompanyClaudeWorkspaceUsageResponse>>> GetUsageAsync(Guid companyId, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyClaudeWorkspaceUsageResponse>.Success(await service.GetUsageAsync(companyId, cancellationToken)));
}
