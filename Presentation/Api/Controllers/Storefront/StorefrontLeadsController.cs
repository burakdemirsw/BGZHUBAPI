using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Lead;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: ziyaretçilerin sohbetten bıraktığı talepler (Talepler ekranı). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur;
/// başka şirketin talebi bulunamadı sayılır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontLeadsController(IStorefrontLeadPanelService leadService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Talepler (en yeni önce) ve durum sayıları: yeni, görüşüldü, kazanıldı, kapatıldı.</summary>
    [AiAction("storefront.list_leads", AiAppActionKind.Read, "Ziyaretçilerin sohbetten bıraktığı teklif, demo ve görüşme talepleri.", MenuUrl = MenuUrls.StorefrontLeads)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontLeadListResponse>>> GetListAsync(
        [FromBody] StorefrontLeadListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await leadService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontLeadListResponse>.Success(data));
    }

    /// <summary>Talebin durumunu ve / ya da notunu değiştirir.</summary>
    [AiAction("storefront.update_lead", AiAppActionKind.Change, "Sohbetten bırakılan talebin durumunu ya da notunu değiştirir.", MenuUrl = MenuUrls.StorefrontLeads, CurrentValueAction = "storefront.list_leads")]
    [HttpPost("update")]
    public async Task<ActionResult<ApiResponse<StorefrontLeadResponse>>> UpdateAsync(
        [FromBody] UpdateStorefrontLeadRequest request,
        CancellationToken cancellationToken)
    {
        var data = await leadService.UpdateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontLeadResponse>.Success(data));
    }
}
