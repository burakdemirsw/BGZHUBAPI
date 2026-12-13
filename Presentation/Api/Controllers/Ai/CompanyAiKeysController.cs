using Ai.Application.DTOs.CompanyAiKey;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Şirketin OpenAI projesi ve API anahtarı (şirket detayı → AI Anahtarı). Bütün uçlar yalnız Sistem Yöneticisi'ne
/// açıktır; anahtarın kendisi hiçbir yanıtta dönmez.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]/{companyId:guid}")]
public class CompanyAiKeysController(ICompanyAiKeyService service) : ControllerBase
{
    /// <summary>Anahtarın durumu.</summary>
    [HttpPost("get")]
    public async Task<ActionResult<ApiResponse<CompanyAiKeyResponse>>> GetAsync(Guid companyId, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyAiKeyResponse>.Success(await service.GetAsync(companyId, cancellationToken)));

    /// <summary>OpenAI'da proje ve anahtar açar, şirketin isteklerini bu anahtara geçirir.</summary>
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<CompanyAiKeyResponse>>> CreateAsync(Guid companyId, [FromBody] CreateCompanyAiKeyRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyAiKeyResponse>.Success(await service.CreateAsync(companyId, request, cancellationToken)));

    /// <summary>Yeni anahtar açar, eskisini geçersiz kılar.</summary>
    [HttpPost("renew")]
    public async Task<ActionResult<ApiResponse<CompanyAiKeyResponse>>> RenewAsync(Guid companyId, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyAiKeyResponse>.Success(await service.RenewAsync(companyId, cancellationToken)));

    /// <summary>Şirketin kendi anahtarını açar / kapatır (kapalıyken ortak anahtar kullanılır).</summary>
    [HttpPost("set-enabled")]
    public async Task<ActionResult<ApiResponse<CompanyAiKeyResponse>>> SetEnabledAsync(Guid companyId, [FromBody] SetCompanyAiKeyEnabledRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyAiKeyResponse>.Success(await service.SetEnabledAsync(companyId, request, cancellationToken)));

    /// <summary>Anahtarı OpenAI'da geçersiz kılar ve siler; proje harcama geçmişiyle kalır.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<CompanyAiKeyResponse>>> DeleteAsync(Guid companyId, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyAiKeyResponse>.Success(await service.DeleteAsync(companyId, cancellationToken)));

    /// <summary>Bu ayki harcama ve limit (OpenAI'dan okunur).</summary>
    [HttpPost("usage")]
    public async Task<ActionResult<ApiResponse<CompanyAiKeyUsageResponse>>> GetUsageAsync(Guid companyId, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyAiKeyUsageResponse>.Success(await service.GetUsageAsync(companyId, cancellationToken)));

    /// <summary>Aylık harcama limitini koyar; boş değer limiti kaldırır.</summary>
    [HttpPost("set-limit")]
    public async Task<ActionResult<ApiResponse<CompanyAiKeyUsageResponse>>> SetLimitAsync(Guid companyId, [FromBody] SetCompanyAiKeyLimitRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CompanyAiKeyUsageResponse>.Success(await service.SetLimitAsync(companyId, request, cancellationToken)));
}
