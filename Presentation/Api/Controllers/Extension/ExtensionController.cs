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
    private readonly IArasCargoService _arasCargoService;
    private readonly IYurticiCargoService _yurticiCargoService;
    private readonly IMngCargoService _mngCargoService;
    private readonly ISuratCargoService _suratCargoService;
    private readonly IHepsijetCargoService _hepsijetCargoService;

    public ExtensionController(
        IIkasService ikasService,
        IShopifyService shopifyService,
        ITicimaxService ticimaxService,
        ITrendyolService trendyolService,
        IHepsiburadaService hepsiburadaService,
        IBoynerService boynerService,
        IArasCargoService arasCargoService,
        IYurticiCargoService yurticiCargoService,
        IMngCargoService mngCargoService,
        ISuratCargoService suratCargoService,
        IHepsijetCargoService hepsijetCargoService)
    {
        _ikasService = ikasService;
        _shopifyService = shopifyService;
        _ticimaxService = ticimaxService;
        _trendyolService = trendyolService;
        _hepsiburadaService = hepsiburadaService;
        _boynerService = boynerService;
        _arasCargoService = arasCargoService;
        _yurticiCargoService = yurticiCargoService;
        _mngCargoService = mngCargoService;
        _suratCargoService = suratCargoService;
        _hepsijetCargoService = hepsijetCargoService;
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

    /// <summary>
    /// Aras Kargo takip bilgisini trackingNumber veya integrationCode ile getirir.
    /// </summary>
    [HttpPost("aras/tracking")]
    public async Task<ActionResult<ApiResponse<ArasTrackingResponse>>> GetArasTrackingAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? trackingNumber,
        [FromQuery] string? integrationCode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<ArasTrackingResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(trackingNumber) && string.IsNullOrWhiteSpace(integrationCode))
            return BadRequest(ApiResponse<ArasTrackingResponse>.Fail("TrackingNumber veya IntegrationCode zorunludur.", 400));

        var result = await _arasCargoService.GetTrackingAsync(companyId, new ArasTrackingQuery(trackingNumber, integrationCode), cancellationToken);
        return Ok(ApiResponse<ArasTrackingResponse>.Success(result));
    }

    /// <summary>
    /// Yurtiçi Kargo gönderi takip bilgisini kargo barkodu ile getirir.
    /// </summary>
    [HttpPost("yurtici/tracking")]
    public async Task<ActionResult<ApiResponse<YurticiTrackingResponse>>> GetYurticiTrackingAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string cargoBarcode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<YurticiTrackingResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(cargoBarcode))
            return BadRequest(ApiResponse<YurticiTrackingResponse>.Fail("CargoBarcode zorunludur.", 400));

        var result = await _yurticiCargoService.GetTrackingAsync(companyId, new YurticiTrackingQuery(cargoBarcode), cancellationToken);
        return Ok(ApiResponse<YurticiTrackingResponse>.Success(result));
    }

    /// <summary>
    /// MNG gönderi durumunu shipmentId ile getirir.
    /// </summary>
    [HttpPost("mng/package-status")]
    public async Task<ActionResult<ApiResponse<MngPackageStatusResponse>>> GetMngPackageStatusAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string shipmentId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<MngPackageStatusResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(shipmentId))
            return BadRequest(ApiResponse<MngPackageStatusResponse>.Fail("ShipmentId zorunludur.", 400));

        var result = await _mngCargoService.GetPackageStatusAsync(companyId, new MngPackageStatusQuery(shipmentId), cancellationToken);
        return Ok(ApiResponse<MngPackageStatusResponse>.Success(result));
    }

    /// <summary>
    /// Sürat Kargo gönderi takip bilgisini referenceId ile getirir.
    /// </summary>
    [HttpPost("surat/tracking")]
    public async Task<ActionResult<ApiResponse<SuratTrackingResponse>>> GetSuratTrackingAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string referenceId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<SuratTrackingResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(referenceId))
            return BadRequest(ApiResponse<SuratTrackingResponse>.Fail("ReferenceId zorunludur.", 400));

        var result = await _suratCargoService.GetTrackingAsync(companyId, new SuratTrackingQuery(referenceId), cancellationToken);
        return Ok(ApiResponse<SuratTrackingResponse>.Success(result));
    }

    /// <summary>
    /// Hepsijet takip bilgisini barkod ile getirir.
    /// </summary>
    [HttpPost("hepsijet/tracking")]
    public async Task<ActionResult<ApiResponse<HepsijetTrackingResponse>>> GetHepsijetTrackingAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string barcode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsijetTrackingResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(barcode))
            return BadRequest(ApiResponse<HepsijetTrackingResponse>.Fail("Barcode zorunludur.", 400));

        var result = await _hepsijetCargoService.GetTrackingAsync(companyId, new HepsijetTrackingQuery(barcode), cancellationToken);
        return Ok(ApiResponse<HepsijetTrackingResponse>.Success(result));
    }
}