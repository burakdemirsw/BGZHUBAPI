using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Customer;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nın sohbetten kaydettiği müşteriler (Müşteriler ekranı, salt okunur). Şirket istekte
/// gelmez, oturumdaki kullanıcıdan okunur; başka şirketin müşterisi bulunamadı sayılır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontCustomersController(IStorefrontCustomerPanelService customerService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Müşteri listesi (en yeni önce): iletişim, şehir, sipariş sayısı ve tutarı.</summary>
    [AiAction("storefront.list_customers", AiAppActionKind.Read, "Asistanla konuşan müşteriler.", MenuUrl = MenuUrls.StorefrontCustomers)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontCustomerListResponse>>> GetListAsync(
        [FromBody] StorefrontCustomerListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await customerService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontCustomerListResponse>.Success(data));
    }

    /// <summary>Müşteri kartı: iletişim bilgileri, adresler, siparişler ve sohbetler.</summary>
    [AiAction("storefront.get_customer", AiAppActionKind.Read, "Tek müşterinin ayrıntısı: iletişim bilgileri, sohbetleri, siparişleri.", MenuUrl = MenuUrls.StorefrontCustomers)]
    [HttpPost("detail")]
    public async Task<ActionResult<ApiResponse<StorefrontCustomerDetailResponse>>> GetDetailAsync(
        [FromBody] StorefrontCustomerIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await customerService.GetDetailAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontCustomerDetailResponse>.Success(data));
    }
}
