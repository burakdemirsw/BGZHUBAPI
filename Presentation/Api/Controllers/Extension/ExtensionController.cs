using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicimaxOrderService;

namespace Api.Controllers.Extension;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AllowAnonymous]
[Route("api/[controller]")]
public class ExtensionController : ControllerBase
{
    private readonly IIkasService _ikasService;
    private readonly IShopifyService _shopifyService;
    private readonly ITicimaxService _ticimaxService;
    private readonly ITrendyolService _trendyolService;
    private readonly IHepsiburadaService _hepsiburadaService;
    private readonly IBoynerService _boynerService;

    public ExtensionController(
        IIkasService ikasService,
        IShopifyService shopifyService,
        ITicimaxService ticimaxService,
        ITrendyolService trendyolService,
        IHepsiburadaService hepsiburadaService,
        IBoynerService boynerService)
    {
        _ikasService = ikasService;
        _shopifyService = shopifyService;
        _ticimaxService = ticimaxService;
        _trendyolService = trendyolService;
        _hepsiburadaService = hepsiburadaService;
        _boynerService = boynerService;
    }

    /// <summary>
    /// İkas siparişini order number bazlı getirir.
    /// </summary>
    
    [HttpPost("ikas/order-by-order-number")]
    public async Task<ActionResult<ApiResponse<List<IkasOrder>>>> GetIkasOrderByOrderNumberAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string orderNumber,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<IkasOrder>>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(orderNumber))
            return BadRequest(ApiResponse<List<IkasOrder>>.Fail("OrderNumber zorunludur.", 400));

        var result = await _ikasService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);
        return Ok(ApiResponse<List<IkasOrder>>.Success(result));
    }

    /// <summary>
    /// Shopify siparişini orderId bazlı getirir.
    /// </summary>
    [HttpPost("shopify/order-by-order-id")]
    public async Task<ActionResult<ApiResponse<ShopifyOrder?>>> GetShopifyOrderByOrderIdAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string orderId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<ShopifyOrder?>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(orderId))
            return BadRequest(ApiResponse<ShopifyOrder?>.Fail("OrderId zorunludur.", 400));

        var result = await _shopifyService.GetOrdersAsync(companyId, new ShopifyOrderQuery(orderId), cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<ShopifyOrder?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<ShopifyOrder?>.Success(result));
    }

    /// <summary>
    /// Ticimax siparişini orderId bazlı getirir.
    /// </summary>
    [HttpPost("ticimax/order-by-order-id")]
    public async Task<ActionResult<ApiResponse<WebSiparis?>>> GetTicimaxOrderByOrderIdAsync(
        [FromQuery] Guid companyId,
        [FromQuery] int orderId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<WebSiparis?>.Fail("CompanyId zorunludur.", 400));

        if (orderId <= 0)
            return BadRequest(ApiResponse<WebSiparis?>.Fail("OrderId 0'dan büyük olmalıdır.", 400));

        var result = await _ticimaxService.GetOrderByOrderIdAsync(companyId, orderId, cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<WebSiparis?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<WebSiparis?>.Success(result));
    }

    /// <summary>
    /// Ticimax siparişini orderNumber bazlı getirir.
    /// </summary>
    [HttpPost("ticimax/order-by-order-number")]
    public async Task<ActionResult<ApiResponse<WebSiparis?>>> GetTicimaxOrderByOrderNumberAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string orderNumber,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<WebSiparis?>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(orderNumber))
            return BadRequest(ApiResponse<WebSiparis?>.Fail("OrderNumber zorunludur.", 400));

        var result = await _ticimaxService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<WebSiparis?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<WebSiparis?>.Success(result));
    }

    /// <summary>
    /// Trendyol siparişini orderNumber bazlı getirir.
    /// </summary>
    [HttpPost("trendyol/order-by-order-number")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetTrendyolOrderByOrderNumberAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string orderNumber,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(orderNumber))
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("OrderNumber zorunludur.", 400));

        var result = await _trendyolService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Trendyol sipariş/paket bilgisini packageNumber bazlı getirir.
    /// </summary>
    [HttpPost("trendyol/order-by-package-number")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetTrendyolOrderByPackageNumberAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string packageNumber,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(packageNumber))
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("PackageNumber zorunludur.", 400));

        var result = await _trendyolService.GetOrderByPackageNumberAsync(companyId, packageNumber, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Hepsiburada siparişlerini sipariş numarası veya paket numarası bazlı getirir.
    /// </summary>
    [HttpPost("hepsiburada/orders")]
    public async Task<ActionResult<ApiResponse<HepsiburadaOrderListResponse?>>> GetHepsiburadaOrdersAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? orderNumber,
        [FromQuery] string? packageNumber,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsiburadaOrderListResponse?>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(orderNumber) && string.IsNullOrWhiteSpace(packageNumber))
            return BadRequest(ApiResponse<HepsiburadaOrderListResponse?>.Fail("OrderNumber veya PackageNumber zorunludur.", 400));

        var result = await _hepsiburadaService.GetOrdersAsync(
            companyId,
            new HepsiburadaOrderQuery(orderNumber, packageNumber),
            cancellationToken);

        if (result is null || result.Items.Count == 0)
            return NotFound(ApiResponse<HepsiburadaOrderListResponse?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<HepsiburadaOrderListResponse?>.Success(result));
    }

    /// <summary>
    /// Boyner siparişlerini filtre parametreleriyle getirir.
    /// </summary>
    [HttpPost("boyner/orders")]
    public async Task<ActionResult<ApiResponse<BoynerOrderResponse?>>> GetBoynerOrdersAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? orderNumber,
        [FromQuery] string? status,
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int page = 0,
        [FromQuery] int size = 50,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<BoynerOrderResponse?>.Fail("CompanyId zorunludur.", 400));

        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
            return BadRequest(ApiResponse<BoynerOrderResponse?>.Fail("StartDate, EndDate değerinden büyük olamaz.", 400));

        var result = await _boynerService.GetOrdersAsync(
            companyId,
            new BoynerOrderQuery(orderNumber, status, startDate, endDate, page, size),
            cancellationToken);

        if (result is null || result.Content.Count == 0)
            return NotFound(ApiResponse<BoynerOrderResponse?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<BoynerOrderResponse?>.Success(result));
    }
}