using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Extension.Application.DTOs.InvoiceIntegrator;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.InvoiceIntegrator;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TicimaxOrderService;

namespace Api.Controllers.Extension;

/// <summary>
/// Pazaryeri, e-ticaret sitesi, kargo ve Nebim entegrasyonlarına doğrudan HTTP erişimi.
/// Tüm endpoint'ler tek bir body modeli alır: <see cref="ExtensionRequest{TPayload}"/> (CompanyId + sağlayıcıya özel Payload).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AllowAnonymous]
[Route("api/[controller]")]
public class ExtensionController : ControllerBase
{
    private readonly IIkasService _ikasService;
    private readonly IShopifyService _shopifyService;
    private readonly ITicimaxService _ticimaxService;
    private readonly IIdeasoftService _ideasoftService;
    private readonly ITrendyolService _trendyolService;
    private readonly IHepsiburadaService _hepsiburadaService;
    private readonly IBoynerService _boynerService;
    private readonly IBeymenService _beymenService;
    private readonly IArasCargoService _arasCargoService;
    private readonly IYurticiCargoService _yurticiCargoService;
    private readonly IMngCargoService _mngCargoService;
    private readonly ISuratCargoService _suratCargoService;
    private readonly IHepsijetCargoService _hepsijetCargoService;
    private readonly INebimIntegratorService _nebimIntegratorService;
    private readonly ITrendyolEFaturamService _trendyolEFaturamService;

    public ExtensionController(
        IIkasService ikasService,
        IShopifyService shopifyService,
        ITicimaxService ticimaxService,
        IIdeasoftService ideasoftService,
        ITrendyolService trendyolService,
        IHepsiburadaService hepsiburadaService,
        IBoynerService boynerService,
        IBeymenService beymenService,
        IArasCargoService arasCargoService,
        IYurticiCargoService yurticiCargoService,
        IMngCargoService mngCargoService,
        ISuratCargoService suratCargoService,
        IHepsijetCargoService hepsijetCargoService,
        INebimIntegratorService nebimIntegratorService,
        ITrendyolEFaturamService trendyolEFaturamService)
    {
        _ikasService = ikasService;
        _shopifyService = shopifyService;
        _ticimaxService = ticimaxService;
        _ideasoftService = ideasoftService;
        _trendyolService = trendyolService;
        _hepsiburadaService = hepsiburadaService;
        _boynerService = boynerService;
        _beymenService = beymenService;
        _arasCargoService = arasCargoService;
        _yurticiCargoService = yurticiCargoService;
        _mngCargoService = mngCargoService;
        _suratCargoService = suratCargoService;
        _hepsijetCargoService = hepsijetCargoService;
        _nebimIntegratorService = nebimIntegratorService;
        _trendyolEFaturamService = trendyolEFaturamService;
    }

    // ══════════════════════════════════════════════════════════════
    // İkas
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// İkas siparişini order number bazlı getirir.
    /// </summary>
    [HttpPost("ikas/order-by-order-number")]
    public async Task<ActionResult<ApiResponse<List<IkasOrder>>>> GetIkasOrderByOrderNumberAsync(
        [FromBody] ExtensionRequest<IkasOrderNumberQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<IkasOrder>>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.OrderNumber))
            return BadRequest(ApiResponse<List<IkasOrder>>.Fail("OrderNumber zorunludur.", 400));

        var result = await _ikasService.GetOrderByOrderNumberAsync(request.CompanyId, request.Payload.OrderNumber, cancellationToken);
        return Ok(ApiResponse<List<IkasOrder>>.Success(result));
    }

    /// <summary>
    /// İkas siparişlerini tarih aralığı, müşteri e-postası ve durum filtreleriyle sayfalı listeler.
    /// </summary>
    [HttpPost("ikas/orders")]
    public async Task<ActionResult<ApiResponse<IkasOrderPage>>> GetIkasOrdersAsync(
        [FromBody] ExtensionRequest<IkasOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IkasOrderPage>.Fail(error, 400));

        var result = await _ikasService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<IkasOrderPage>.Success(result));
    }

    /// <summary>
    /// İkas ürünlerini arama, SKU, barkod veya ürün ID ile getirir (varyant fiyat ve stoklarıyla).
    /// </summary>
    [HttpPost("ikas/products")]
    public async Task<ActionResult<ApiResponse<List<IkasProductDetailResponse>>>> GetIkasProductsAsync(
        [FromBody] ExtensionRequest<IkasProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<IkasProductDetailResponse>>.Fail(error, 400));

        var result = await _ikasService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<IkasProductDetailResponse>>.Success(result));
    }

    /// <summary>
    /// İkas varyant stoklarını barkod/ürün kodu listesiyle getirir. Kod verilmeyip MaxStockCount verilirse kritik stok taraması yapılır.
    /// </summary>
    [HttpPost("ikas/stocks")]
    public async Task<ActionResult<ApiResponse<List<IkasVariantStockResponse>>>> GetIkasStocksAsync(
        [FromBody] ExtensionRequest<IkasStockQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<IkasVariantStockResponse>>.Fail(error, 400));

        var result = await _ikasService.GetStocksAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<IkasVariantStockResponse>>.Success(result));
    }

    /// <summary>
    /// Tek bir barkod veya ürün kodu için İkas varyant stoğunu getirir.
    /// </summary>
    [HttpPost("ikas/stocks/by-code")]
    public async Task<ActionResult<ApiResponse<List<IkasVariantStockResponse>>>> GetIkasStocksByCodeAsync(
        [FromBody] ExtensionRequest<IkasStockByCodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<IkasVariantStockResponse>>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.Code))
            return BadRequest(ApiResponse<List<IkasVariantStockResponse>>.Fail("Barkod veya ürün kodu zorunludur.", 400));

        var query = new IkasStockQuery(Codes: [request.Payload.Code], StockLocationId: request.Payload.StockLocationId);
        var result = await _ikasService.GetStocksAsync(request.CompanyId, query, cancellationToken);
        return Ok(ApiResponse<List<IkasVariantStockResponse>>.Success(result));
    }

    /// <summary>
    /// İkas stok lokasyonlarını (depo/mağaza) getirir.
    /// </summary>
    [HttpPost("ikas/stock-locations")]
    public async Task<ActionResult<ApiResponse<List<IkasStockLocationResponse>>>> GetIkasStockLocationsAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<IkasStockLocationResponse>>.Fail(error, 400));

        var result = await _ikasService.GetStockLocationsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<IkasStockLocationResponse>>.Success(result));
    }

    /// <summary>
    /// İkas varyant/depo stok sayılarını mutlak değer olarak günceller.
    /// </summary>
    [HttpPost("ikas/update-stocks")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateIkasStocksAsync(
        [FromBody] ExtensionRequest<UpdateIkasStockRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<bool>.Fail(error, 400));

        var result = await _ikasService.UpdateStocksAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<bool>.Success(result));
    }

    /// <summary>
    /// İkas varyant fiyatlarını günceller.
    /// </summary>
    [HttpPost("ikas/update-variant-prices")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateIkasVariantPricesAsync(
        [FromBody] ExtensionRequest<UpdateIkasVariantPricesRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<bool>.Fail(error, 400));

        var result = await _ikasService.UpdateVariantPricesAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<bool>.Success(result));
    }

    /// <summary>
    /// İkas müşterilerini ID, e-posta, telefon veya serbest metin ile adresleriyle birlikte sayfalı listeler.
    /// </summary>
    [HttpPost("ikas/customers")]
    public async Task<ActionResult<ApiResponse<IkasCustomerPage>>> GetIkasCustomersAsync(
        [FromBody] ExtensionRequest<IkasCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IkasCustomerPage>.Fail(error, 400));

        var result = await _ikasService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<IkasCustomerPage>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Shopify
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Shopify siparişini orderId bazlı getirir.
    /// </summary>
    [HttpPost("shopify/order-by-order-id")]
    public async Task<ActionResult<ApiResponse<ShopifyOrder?>>> GetShopifyOrderByOrderIdAsync(
        [FromBody] ExtensionRequest<ShopifyOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<ShopifyOrder?>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.OrderId))
            return BadRequest(ApiResponse<ShopifyOrder?>.Fail("OrderId zorunludur.", 400));

        var result = await _shopifyService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<ShopifyOrder?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<ShopifyOrder?>.Success(result));
    }

    /// <summary>
    /// Shopify siparişlerini tarih/durum filtresi ve cursor sayfalama ile listeler.
    /// </summary>
    [HttpPost("shopify/orders")]
    public async Task<ActionResult<ApiResponse<ShopifyOrderPage?>>> GetShopifyOrdersAsync(
        [FromBody] ExtensionRequest<ShopifyOrderListQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<ShopifyOrderPage?>.Fail(error, 400));

        var result = await _shopifyService.GetOrderListAsync(request.CompanyId, request.Payload, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<ShopifyOrderPage?>.Fail("Shopify siparişleri alınamadı.", 502));

        return Ok(ApiResponse<ShopifyOrderPage?>.Success(result));
    }

    /// <summary>
    /// Shopify ürünlerini arama filtresi ve cursor sayfalama ile listeler.
    /// </summary>
    [HttpPost("shopify/products")]
    public async Task<ActionResult<ApiResponse<ShopifyProductPage?>>> GetShopifyProductsAsync(
        [FromBody] ExtensionRequest<ShopifyProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<ShopifyProductPage?>.Fail(error, 400));

        var result = await _shopifyService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<ShopifyProductPage?>.Fail("Shopify ürünleri alınamadı.", 502));

        return Ok(ApiResponse<ShopifyProductPage?>.Success(result));
    }

    /// <summary>
    /// Shopify varyantlarının lokasyon bazlı stok bilgisini barkod veya ürün kodu ile getirir.
    /// </summary>
    [HttpPost("shopify/stock")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ShopifyStockResponse>?>>> GetShopifyStockAsync(
        [FromBody] ExtensionRequest<ShopifyStockQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail(error, 400));

        if (!request.Payload.HasFilter)
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _shopifyService.GetStockAsync(request.CompanyId, request.Payload, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail("Shopify stok bilgisi alınamadı.", 502));

        if (result.Count == 0)
            return NotFound(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Success(result));
    }

    /// <summary>
    /// Shopify müşterilerini ID ile tekil veya e-posta/telefon/ad filtreleriyle cursor sayfalama ile listeler.
    /// </summary>
    [HttpPost("shopify/customers")]
    public async Task<ActionResult<ApiResponse<ShopifyCustomerPage?>>> GetShopifyCustomersAsync(
        [FromBody] ExtensionRequest<ShopifyCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<ShopifyCustomerPage?>.Fail(error, 400));

        var result = await _shopifyService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<ShopifyCustomerPage?>.Fail("Shopify müşterileri alınamadı.", 502));

        return Ok(ApiResponse<ShopifyCustomerPage?>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Ticimax
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ticimax siparişini orderId bazlı getirir.
    /// </summary>
    [HttpPost("ticimax/order-by-order-id")]
    public async Task<ActionResult<ApiResponse<WebSiparis?>>> GetTicimaxOrderByOrderIdAsync(
        [FromBody] ExtensionRequest<TicimaxOrderIdQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<WebSiparis?>.Fail(error, 400));

        if (request.Payload.OrderId <= 0)
            return BadRequest(ApiResponse<WebSiparis?>.Fail("OrderId 0'dan büyük olmalıdır.", 400));

        var result = await _ticimaxService.GetOrderByOrderIdAsync(request.CompanyId, request.Payload.OrderId, cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<WebSiparis?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<WebSiparis?>.Success(result));
    }

    /// <summary>
    /// Ticimax siparişini orderNumber bazlı getirir.
    /// </summary>
    [HttpPost("ticimax/order-by-order-number")]
    public async Task<ActionResult<ApiResponse<WebSiparis?>>> GetTicimaxOrderByOrderNumberAsync(
        [FromBody] ExtensionRequest<TicimaxOrderNumberQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<WebSiparis?>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.OrderNumber))
            return BadRequest(ApiResponse<WebSiparis?>.Fail("OrderNumber zorunludur.", 400));

        var result = await _ticimaxService.GetOrderByOrderNumberAsync(request.CompanyId, request.Payload.OrderNumber, cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<WebSiparis?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<WebSiparis?>.Success(result));
    }

    /// <summary>
    /// Ticimax siparişlerini tarih aralığı ve sayfalama ile listeler.
    /// </summary>
    [HttpPost("ticimax/orders")]
    public async Task<ActionResult<ApiResponse<List<WebSiparis>>>> GetTicimaxOrdersAsync(
        [FromBody] ExtensionRequest<TicimaxOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<WebSiparis>>.Fail(error, 400));

        var result = await _ticimaxService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<WebSiparis>>.Success(result));
    }

    /// <summary>
    /// Ticimax ürün kartlarını varyasyonları (stok, fiyat) ile birlikte getirir.
    /// </summary>
    [HttpPost("ticimax/products")]
    public async Task<ActionResult<ApiResponse<List<TicimaxProductResponse>>>> GetTicimaxProductsAsync(
        [FromBody] ExtensionRequest<TicimaxProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<TicimaxProductResponse>>.Fail(error, 400));

        var result = await _ticimaxService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<TicimaxProductResponse>>.Success(result));
    }

    /// <summary>
    /// Ticimax ürün stoğunu barkod veya ürün koduna göre getirir.
    /// </summary>
    [HttpPost("ticimax/stocks")]
    public async Task<ActionResult<ApiResponse<List<TicimaxProductStockResponse>>>> GetTicimaxStocksAsync(
        [FromBody] ExtensionRequest<TicimaxStockQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<TicimaxProductStockResponse>>.Fail(error, 400));

        if (!request.Payload.HasAnyFilter)
            return BadRequest(ApiResponse<List<TicimaxProductStockResponse>>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _ticimaxService.GetStocksAsync(request.CompanyId, request.Payload, cancellationToken);
        if (result.Count == 0)
            return NotFound(ApiResponse<List<TicimaxProductStockResponse>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<List<TicimaxProductStockResponse>>.Success(result));
    }

    /// <summary>
    /// Ticimax üyelerini ID, e-posta, telefon veya müşteri kodu ile listeler; IncludeAddresses ile adresler de yüklenir.
    /// </summary>
    [HttpPost("ticimax/customers")]
    public async Task<ActionResult<ApiResponse<List<TicimaxCustomerResponse>>>> GetTicimaxCustomersAsync(
        [FromBody] ExtensionRequest<TicimaxCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<TicimaxCustomerResponse>>.Fail(error, 400));

        var result = await _ticimaxService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<TicimaxCustomerResponse>>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Ideasoft
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ideasoft siparişlerini filtre parametreleriyle getirir (ham JSON).
    /// </summary>
    [HttpPost("ideasoft/orders")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdeasoftOrdersAsync(
        [FromBody] ExtensionRequest<IdeasoftOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _ideasoftService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Ideasoft müşterilerini ID ile tekil veya e-posta/telefon/arama filtreleriyle sayfalı getirir (ham JSON).
    /// </summary>
    [HttpPost("ideasoft/customers")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdeasoftCustomersAsync(
        [FromBody] ExtensionRequest<IdeasoftCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _ideasoftService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Trendyol
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Trendyol siparişlerini tarih aralığı, durum ve sayfalama ile listeler; orderNumber veya packageNumber verilirse tekil sorguya döner.
    /// </summary>
    [HttpPost("trendyol/orders")]
    public async Task<ActionResult<ApiResponse<TrendyolOrderResponse?>>> GetTrendyolOrdersAsync(
        [FromBody] ExtensionRequest<TrendyolOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolOrderResponse?>.Fail(error, 400));

        var result = await _trendyolService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolOrderResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol siparişini orderNumber bazlı getirir.
    /// </summary>
    [HttpPost("trendyol/order-by-order-number")]
    public async Task<ActionResult<ApiResponse<TrendyolOrderResponse?>>> GetTrendyolOrderByOrderNumberAsync(
        [FromBody] ExtensionRequest<TrendyolOrderNumberQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolOrderResponse?>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.OrderNumber))
            return BadRequest(ApiResponse<TrendyolOrderResponse?>.Fail("OrderNumber zorunludur.", 400));

        var result = await _trendyolService.GetOrderByOrderNumberAsync(request.CompanyId, request.Payload.OrderNumber, cancellationToken);
        return Ok(ApiResponse<TrendyolOrderResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol sipariş/paket bilgisini packageNumber bazlı getirir.
    /// </summary>
    [HttpPost("trendyol/order-by-package-number")]
    public async Task<ActionResult<ApiResponse<TrendyolOrderResponse?>>> GetTrendyolOrderByPackageNumberAsync(
        [FromBody] ExtensionRequest<TrendyolPackageNumberQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolOrderResponse?>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.PackageNumber))
            return BadRequest(ApiResponse<TrendyolOrderResponse?>.Fail("PackageNumber zorunludur.", 400));

        var result = await _trendyolService.GetOrderByPackageNumberAsync(request.CompanyId, request.Payload.PackageNumber, cancellationToken);
        return Ok(ApiResponse<TrendyolOrderResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol onaylı ürünlerini stok ve fiyat bilgisiyle listeler; filtre verilmezse tüm onaylı ürünler sayfalı döner.
    /// </summary>
    [HttpPost("trendyol/stocks")]
    public async Task<ActionResult<ApiResponse<TrendyolProductInventoryResponse?>>> GetTrendyolStocksAsync(
        [FromBody] ExtensionRequest<TrendyolProductInventoryQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolProductInventoryResponse?>.Fail(error, 400));

        var result = await _trendyolService.GetProductsInventoryAndPriceAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolProductInventoryResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol'da barkod bazlı stok ve fiyat günceller; sonuç için dönen batchRequestId ile batch-request-result çağrılır.
    /// </summary>
    [HttpPost("trendyol/price-and-inventory")]
    public async Task<ActionResult<ApiResponse<TrendyolBatchRequestResponse?>>> UpdateTrendyolPriceAndInventoryAsync(
        [FromBody] ExtensionRequest<TrendyolUpdatePriceAndInventoryRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolBatchRequestResponse?>.Fail(error, 400));

        var result = await _trendyolService.UpdatePriceAndInventoryAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolBatchRequestResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol toplu işleminin (stok/fiyat güncelleme vb.) kalem bazlı sonucunu getirir.
    /// </summary>
    [HttpPost("trendyol/batch-request-result")]
    public async Task<ActionResult<ApiResponse<TrendyolBatchRequestResult?>>> GetTrendyolBatchRequestResultAsync(
        [FromBody] ExtensionRequest<TrendyolBatchRequestQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolBatchRequestResult?>.Fail(error, 400));

        var result = await _trendyolService.GetBatchRequestResultAsync(request.CompanyId, request.Payload.BatchRequestId ?? string.Empty, cancellationToken);
        return Ok(ApiResponse<TrendyolBatchRequestResult?>.Success(result));
    }

    /// <summary>
    /// Trendyol ürün temel bilgisini barkod bazlı getirir.
    /// </summary>
    [HttpPost("trendyol/product-by-barcode")]
    public async Task<ActionResult<ApiResponse<TrendyolProductBaseResponse?>>> GetTrendyolProductByBarcodeAsync(
        [FromBody] ExtensionRequest<TrendyolProductBaseQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolProductBaseResponse?>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.Barcode))
            return BadRequest(ApiResponse<TrendyolProductBaseResponse?>.Fail("Barcode zorunludur.", 400));

        var result = await _trendyolService.GetProductBaseByBarcodeAsync(request.CompanyId, request.Payload.Barcode, cancellationToken);
        return Ok(ApiResponse<TrendyolProductBaseResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol müşteri sorularını durum, barkod ve tarih aralığı ile listeler.
    /// </summary>
    [HttpPost("trendyol/customer-questions")]
    public async Task<ActionResult<ApiResponse<TrendyolQuestionResponse?>>> GetTrendyolCustomerQuestionsAsync(
        [FromBody] ExtensionRequest<TrendyolQuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolQuestionResponse?>.Fail(error, 400));

        var result = await _trendyolService.GetCustomerQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolQuestionResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol'da cevap bekleyen bir müşteri sorusunu cevaplar.
    /// </summary>
    [HttpPost("trendyol/customer-questions/answer")]
    public async Task<ActionResult<ApiResponse<TrendyolAnswerQuestionResponse?>>> AnswerTrendyolCustomerQuestionAsync(
        [FromBody] ExtensionRequest<TrendyolAnswerQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolAnswerQuestionResponse?>.Fail(error, 400));

        var result = await _trendyolService.AnswerCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolAnswerQuestionResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol iade taleplerini durum, sipariş numarası ve tarih aralığı ile listeler.
    /// </summary>
    [HttpPost("trendyol/claims")]
    public async Task<ActionResult<ApiResponse<TrendyolClaimResponse?>>> GetTrendyolClaimsAsync(
        [FromBody] ExtensionRequest<TrendyolClaimQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolClaimResponse?>.Fail(error, 400));

        var result = await _trendyolService.GetClaimsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolClaimResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol'da WaitingInAction durumundaki iade kalemlerini onaylar.
    /// </summary>
    [HttpPost("trendyol/claims/approve")]
    public async Task<ActionResult<ApiResponse<object>>> ApproveTrendyolClaimItemsAsync(
        [FromBody] ExtensionRequest<TrendyolApproveClaimItemsRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<object>.Fail(error, 400));

        await _trendyolService.ApproveClaimItemsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("İade kalemleri onaylandı."));
    }

    /// <summary>
    /// Trendyol siparişlerini tarayıp müşteri ID, e-posta, ad veya telefon ile eşleşen müşteri profillerini döner.
    /// </summary>
    [HttpPost("trendyol/customers")]
    public async Task<ActionResult<ApiResponse<MarketplaceCustomerResponse>>> GetTrendyolCustomersAsync(
        [FromBody] ExtensionRequest<TrendyolCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceCustomerResponse>.Fail(error, 400));

        var result = await _trendyolService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceCustomerResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Hepsiburada
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Hepsiburada siparişlerini sipariş numarası veya paket numarası bazlı getirir.
    /// </summary>
    [HttpPost("hepsiburada/orders")]
    public async Task<ActionResult<ApiResponse<HepsiburadaOrderListResponse?>>> GetHepsiburadaOrdersAsync(
        [FromBody] ExtensionRequest<HepsiburadaOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaOrderListResponse?>.Fail(error, 400));

        var query = request.Payload;
        if (string.IsNullOrWhiteSpace(query.OrderNumber) && string.IsNullOrWhiteSpace(query.PackageNumber))
            return BadRequest(ApiResponse<HepsiburadaOrderListResponse?>.Fail("OrderNumber veya PackageNumber zorunludur.", 400));

        var result = await _hepsiburadaService.GetOrdersAsync(request.CompanyId, query, cancellationToken);
        if (result is null || result.Items.Count == 0)
            return NotFound(ApiResponse<HepsiburadaOrderListResponse?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<HepsiburadaOrderListResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada OMS siparişlerini tarih aralığı ve offset/limit ile listeler.
    /// </summary>
    [HttpPost("hepsiburada/orders/list")]
    public async Task<ActionResult<ApiResponse<HepsiburadaOrderPageResponse?>>> GetHepsiburadaOrderListAsync(
        [FromBody] ExtensionRequest<HepsiburadaOrderListQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaOrderPageResponse?>.Fail(error, 400));

        var result = await _hepsiburadaService.GetOrderListAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<HepsiburadaOrderPageResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada katalog ürünlerini barkod / satıcı SKU / Hepsiburada SKU filtresiyle listeler.
    /// </summary>
    [HttpPost("hepsiburada/products")]
    public async Task<ActionResult<ApiResponse<HepsiburadaCatalogProductResponse?>>> GetHepsiburadaProductsAsync(
        [FromBody] ExtensionRequest<HepsiburadaProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaCatalogProductResponse?>.Fail(error, 400));

        var result = await _hepsiburadaService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<HepsiburadaCatalogProductResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada listing'lerini (stok, fiyat, satış durumu) SKU listeleriyle getirir.
    /// </summary>
    [HttpPost("hepsiburada/listings")]
    public async Task<ActionResult<ApiResponse<HepsiburadaListingResponse?>>> GetHepsiburadaListingsAsync(
        [FromBody] ExtensionRequest<HepsiburadaListingQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaListingResponse?>.Fail(error, 400));

        var result = await _hepsiburadaService.GetListingsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<HepsiburadaListingResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada ürün stoğunu barkod veya ürün kodu (merchantSku / HB SKU) ile getirir.
    /// </summary>
    [HttpPost("hepsiburada/products/stock")]
    public async Task<ActionResult<ApiResponse<HepsiburadaProductStockResponse>>> GetHepsiburadaProductStockAsync(
        [FromBody] ExtensionRequest<HepsiburadaProductStockQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaProductStockResponse>.Fail(error, 400));

        var query = request.Payload;
        if (string.IsNullOrWhiteSpace(query.Barcode) && string.IsNullOrWhiteSpace(query.ProductCode))
            return BadRequest(ApiResponse<HepsiburadaProductStockResponse>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _hepsiburadaService.GetProductStockAsync(request.CompanyId, query, cancellationToken);
        if (result.Items.Count == 0)
            return NotFound(ApiResponse<HepsiburadaProductStockResponse>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<HepsiburadaProductStockResponse>.Success(result));
    }

    /// <summary>
    /// Hepsiburada'ya barkod veya merchantSku bazlı stok güncellemesi gönderir; dönen Id ile sonuç sorgulanır.
    /// </summary>
    [HttpPost("hepsiburada/products/stock-uploads")]
    public async Task<ActionResult<ApiResponse<HepsiburadaUploadResponse?>>> UpdateHepsiburadaStockAsync(
        [FromBody] ExtensionRequest<HepsiburadaStockUpdateRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaUploadResponse?>.Fail(error, 400));

        var result = await _hepsiburadaService.UpdateStockAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<HepsiburadaUploadResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada stok güncellemesinin işlenme sonucunu getirir.
    /// </summary>
    [HttpPost("hepsiburada/products/stock-uploads/result")]
    public async Task<ActionResult<ApiResponse<HepsiburadaUploadResultResponse?>>> GetHepsiburadaStockUploadResultAsync(
        [FromBody] ExtensionRequest<HepsiburadaUploadResultQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaUploadResultResponse?>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.UploadId))
            return BadRequest(ApiResponse<HepsiburadaUploadResultResponse?>.Fail("UploadId zorunludur.", 400));

        var result = await _hepsiburadaService.GetStockUploadResultAsync(request.CompanyId, request.Payload.UploadId, cancellationToken);
        return Ok(ApiResponse<HepsiburadaUploadResultResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada OMS siparişlerini 24 saatlik pencerelerle tarayıp eşleşen müşteri profillerini döner.
    /// </summary>
    [HttpPost("hepsiburada/customers")]
    public async Task<ActionResult<ApiResponse<MarketplaceCustomerResponse>>> GetHepsiburadaCustomersAsync(
        [FromBody] ExtensionRequest<HepsiburadaCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceCustomerResponse>.Fail(error, 400));

        var result = await _hepsiburadaService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceCustomerResponse>.Success(result));
    }

    /// <summary>
    /// Hepsiburada Satıcıya Sor müşteri sorularını durum, kaynak, tarih ve arama metni ile listeler.
    /// </summary>
    [HttpPost("hepsiburada/customer-questions")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetHepsiburadaCustomerQuestionsAsync(
        [FromBody] ExtensionRequest<HepsiburadaQuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _hepsiburadaService.GetCustomerQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Hepsiburada Satıcıya Sor'da cevap bekleyen bir müşteri sorusunu cevaplar; dosya ekleri Base64 olarak gönderilebilir.
    /// </summary>
    [HttpPost("hepsiburada/customer-questions/answer")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> AnswerHepsiburadaCustomerQuestionAsync(
        [FromBody] ExtensionRequest<HepsiburadaAnswerQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _hepsiburadaService.AnswerCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Hepsiburada Satıcıya Sor sorularının durum bazlı sayılarını getirir.
    /// </summary>
    [HttpPost("hepsiburada/customer-questions/count")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetHepsiburadaCustomerQuestionCountsAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _hepsiburadaService.GetCustomerQuestionCountsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Boyner
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Boyner siparişlerini filtre parametreleriyle getirir.
    /// </summary>
    [HttpPost("boyner/orders")]
    public async Task<ActionResult<ApiResponse<BoynerOrderResponse?>>> GetBoynerOrdersAsync(
        [FromBody] ExtensionRequest<BoynerOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BoynerOrderResponse?>.Fail(error, 400));

        var query = request.Payload;
        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate.Value > query.EndDate.Value)
            return BadRequest(ApiResponse<BoynerOrderResponse?>.Fail("StartDate, EndDate değerinden büyük olamaz.", 400));

        var result = await _boynerService.GetOrdersAsync(request.CompanyId, query, cancellationToken);
        if (result is null || result.Content.Count == 0)
            return NotFound(ApiResponse<BoynerOrderResponse?>.Fail("Sipariş bulunamadı.", 404));

        return Ok(ApiResponse<BoynerOrderResponse?>.Success(result));
    }

    /// <summary>
    /// Boyner ürünlerini stok ve fiyat bilgileriyle filtre parametreleriyle listeler.
    /// </summary>
    [HttpPost("boyner/products")]
    public async Task<ActionResult<ApiResponse<BoynerProductResponse?>>> GetBoynerProductsAsync(
        [FromBody] ExtensionRequest<BoynerProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BoynerProductResponse?>.Fail(error, 400));

        var result = await _boynerService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<BoynerProductResponse?>.Success(result));
    }

    /// <summary>
    /// Boyner ürün stoğunu barkod veya ürün kodu ile getirir.
    /// </summary>
    [HttpPost("boyner/products/stock")]
    public async Task<ActionResult<ApiResponse<BoynerProductStockResponse>>> GetBoynerProductStockAsync(
        [FromBody] ExtensionRequest<BoynerProductStockQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BoynerProductStockResponse>.Fail(error, 400));

        var query = request.Payload;
        if (string.IsNullOrWhiteSpace(query.Barcode) && string.IsNullOrWhiteSpace(query.ProductCode))
            return BadRequest(ApiResponse<BoynerProductStockResponse>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _boynerService.GetProductStockAsync(request.CompanyId, query, cancellationToken);
        if (result.Items.Count == 0)
            return NotFound(ApiResponse<BoynerProductStockResponse>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<BoynerProductStockResponse>.Success(result));
    }

    /// <summary>
    /// Boyner'e barkod bazlı stok/fiyat güncellemesi gönderir; dönen batchRequestId ile sonuç sorgulanır.
    /// </summary>
    [HttpPost("boyner/products/price-and-inventory")]
    public async Task<ActionResult<ApiResponse<BoynerBatchRequestResponse?>>> UpdateBoynerPriceAndInventoryAsync(
        [FromBody] ExtensionRequest<BoynerPriceAndInventoryRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BoynerBatchRequestResponse?>.Fail(error, 400));

        var result = await _boynerService.UpdatePriceAndInventoryAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<BoynerBatchRequestResponse?>.Success(result));
    }

    /// <summary>
    /// Boyner stok/fiyat güncellemesinin batch sonucunu getirir.
    /// </summary>
    [HttpPost("boyner/products/batch-requests")]
    public async Task<ActionResult<ApiResponse<BoynerBatchRequestResultResponse?>>> GetBoynerBatchRequestResultAsync(
        [FromBody] ExtensionRequest<BoynerBatchRequestQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BoynerBatchRequestResultResponse?>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.BatchRequestId))
            return BadRequest(ApiResponse<BoynerBatchRequestResultResponse?>.Fail("BatchRequestId zorunludur.", 400));

        var result = await _boynerService.GetBatchRequestResultAsync(request.CompanyId, request.Payload.BatchRequestId, cancellationToken);
        return Ok(ApiResponse<BoynerBatchRequestResultResponse?>.Success(result));
    }

    /// <summary>
    /// Boyner siparişlerini tarayıp müşteri ID, e-posta, ad veya telefon ile eşleşen müşteri profillerini döner.
    /// </summary>
    [HttpPost("boyner/customers")]
    public async Task<ActionResult<ApiResponse<MarketplaceCustomerResponse>>> GetBoynerCustomersAsync(
        [FromBody] ExtensionRequest<BoynerCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceCustomerResponse>.Fail(error, 400));

        var result = await _boynerService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceCustomerResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Beymen
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Beymen siparişlerini filtre parametreleriyle getirir (ham JSON).
    /// </summary>
    [HttpPost("beymen/orders")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetBeymenOrdersAsync(
        [FromBody] ExtensionRequest<BeymenOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _beymenService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Beymen siparişlerini tarayıp ad veya telefon ile eşleşen müşteri profillerini döner.
    /// </summary>
    [HttpPost("beymen/customers")]
    public async Task<ActionResult<ApiResponse<MarketplaceCustomerResponse>>> GetBeymenCustomersAsync(
        [FromBody] ExtensionRequest<BeymenCustomerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceCustomerResponse>.Fail(error, 400));

        var result = await _beymenService.GetCustomersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceCustomerResponse>.Success(result));
    }

    /// <summary>
    /// Beymen müşteri sorularını ürün, marka, durum ve tarih aralığı ile listeler.
    /// </summary>
    [HttpPost("beymen/customer-questions")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetBeymenCustomerQuestionsAsync(
        [FromBody] ExtensionRequest<BeymenQuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _beymenService.GetCustomerQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Beymen'de bir müşteri sorusunu yanıtlar.
    /// </summary>
    [HttpPost("beymen/customer-questions/answer")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> AnswerBeymenCustomerQuestionAsync(
        [FromBody] ExtensionRequest<BeymenAnswerQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _beymenService.AnswerCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Beymen'de bir müşteri sorusu için sorun bildirir.
    /// </summary>
    [HttpPost("beymen/customer-questions/report-issue")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> ReportBeymenQuestionIssueAsync(
        [FromBody] ExtensionRequest<BeymenReportQuestionIssueRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _beymenService.ReportQuestionIssueAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Trendyol E-Faturam (Invoice Integrator)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// VKN/TCKN'nin e-fatura mükellefi olup olmadığını ve etiketlerini (alias) getirir.
    /// </summary>
    [HttpPost("trendyolefaturam/taxpayers")]
    public async Task<ActionResult<ApiResponse<List<TrendyolEFaturamTaxPayer>>>> GetTrendyolEFaturamTaxPayersAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamTaxPayerQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<TrendyolEFaturamTaxPayer>>.Fail(error, 400));

        var result = await _trendyolEFaturamService.GetTaxPayersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<TrendyolEFaturamTaxPayer>>.Success(result));
    }

    /// <summary>
    /// JSON modelinden e-arşiv fatura oluşturur (tutarlar kuruş).
    /// </summary>
    [HttpPost("trendyolefaturam/earchive")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamInvoiceResponse>>> CreateTrendyolEFaturamEArchiveAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamEArchiveRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceResponse>.Fail(error, 400));

        var result = await _trendyolEFaturamService.CreateEArchiveAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamInvoiceResponse>.Success(result));
    }

    /// <summary>
    /// UBL XML dosyasından e-arşiv fatura oluşturur. additionalInformation: <see cref="TrendyolEFaturamFileInfo"/> JSON'u.
    /// </summary>
    [HttpPost("trendyolefaturam/earchive-by-file")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamInvoiceResponse>>> CreateTrendyolEFaturamEArchiveByFileAsync(
        [FromForm] Guid companyId,
        IFormFile? invoiceFile,
        [FromForm] string? additionalInformation,
        CancellationToken cancellationToken)
    {
        if (ValidateInvoiceFileForm(companyId, invoiceFile, additionalInformation, out var fileInfo) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceResponse>.Fail(error, 400));

        var result = await _trendyolEFaturamService.CreateEArchiveByFileAsync(companyId, await ReadInvoiceFileAsync(invoiceFile!, cancellationToken), fileInfo, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamInvoiceResponse>.Success(result));
    }

    /// <summary>
    /// E-arşiv faturayı iptal eder.
    /// </summary>
    [HttpPost("trendyolefaturam/earchive/cancel")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamOperationResult>>> CancelTrendyolEFaturamEArchiveAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamCancelEArchiveRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamOperationResult>.Fail(error, 400));

        var result = await _trendyolEFaturamService.CancelEArchiveAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamOperationResult>.Success(result));
    }

    /// <summary>
    /// E-arşiv faturanın durumunu ETTN ile getirir.
    /// </summary>
    [HttpPost("trendyolefaturam/earchive/status")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamInvoiceStatusResponse>>> GetTrendyolEFaturamEArchiveStatusAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamInvoiceQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceStatusResponse>.Fail(error, 400));

        if (request.Payload.InvoiceUuid is not { } invoiceUuid)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceStatusResponse>.Fail("InvoiceUuid zorunludur.", 400));

        var result = await _trendyolEFaturamService.GetEArchiveStatusAsync(request.CompanyId, invoiceUuid, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamInvoiceStatusResponse>.Success(result));
    }

    /// <summary>
    /// JSON modelinden giden e-fatura oluşturur (tutarlar kuruş).
    /// </summary>
    [HttpPost("trendyolefaturam/einvoice")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamInvoiceResponse>>> CreateTrendyolEFaturamEInvoiceAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamEInvoiceRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceResponse>.Fail(error, 400));

        var result = await _trendyolEFaturamService.CreateOutgoingEInvoiceAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamInvoiceResponse>.Success(result));
    }

    /// <summary>
    /// UBL XML dosyasından giden e-fatura oluşturur. additionalInformation: <see cref="TrendyolEFaturamFileInfo"/> JSON'u.
    /// </summary>
    [HttpPost("trendyolefaturam/einvoice-by-file")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamInvoiceResponse>>> CreateTrendyolEFaturamEInvoiceByFileAsync(
        [FromForm] Guid companyId,
        IFormFile? invoiceFile,
        [FromForm] string? additionalInformation,
        CancellationToken cancellationToken)
    {
        if (ValidateInvoiceFileForm(companyId, invoiceFile, additionalInformation, out var fileInfo) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceResponse>.Fail(error, 400));

        var result = await _trendyolEFaturamService.CreateOutgoingEInvoiceByFileAsync(companyId, await ReadInvoiceFileAsync(invoiceFile!, cancellationToken), fileInfo, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamInvoiceResponse>.Success(result));
    }

    /// <summary>
    /// Giden e-faturanın durumunu ETTN ile getirir.
    /// </summary>
    [HttpPost("trendyolefaturam/einvoice/status")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamInvoiceStatusResponse>>> GetTrendyolEFaturamEInvoiceStatusAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamInvoiceQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceStatusResponse>.Fail(error, 400));

        if (request.Payload.InvoiceUuid is not { } invoiceUuid)
            return BadRequest(ApiResponse<TrendyolEFaturamInvoiceStatusResponse>.Fail("InvoiceUuid zorunludur.", 400));

        var result = await _trendyolEFaturamService.GetOutgoingEInvoiceStatusAsync(request.CompanyId, invoiceUuid, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamInvoiceStatusResponse>.Success(result));
    }

    /// <summary>
    /// Giden e-faturaya alıcının verdiği yanıtı (kabul/red) getirir.
    /// </summary>
    [HttpPost("trendyolefaturam/einvoice/sent-reply")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamSentReply>>> GetTrendyolEFaturamSentReplyAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamInvoiceQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamSentReply>.Fail(error, 400));

        if (request.Payload.InvoiceUuid is not { } invoiceUuid)
            return BadRequest(ApiResponse<TrendyolEFaturamSentReply>.Fail("InvoiceUuid zorunludur.", 400));

        var result = await _trendyolEFaturamService.GetSentReplyAsync(request.CompanyId, invoiceUuid, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamSentReply>.Success(result));
    }

    /// <summary>
    /// Giden e-faturayı (gerekirse yeni alıcı etiketiyle) yeniden gönderir.
    /// </summary>
    [HttpPost("trendyolefaturam/einvoice/resend")]
    public async Task<ActionResult<ApiResponse<TrendyolEFaturamOperationResult>>> ReSendTrendyolEFaturamEInvoiceAsync(
        [FromBody] ExtensionRequest<TrendyolEFaturamReSendEInvoiceRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolEFaturamOperationResult>.Fail(error, 400));

        var result = await _trendyolEFaturamService.ReSendOutgoingEInvoiceAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolEFaturamOperationResult>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Kargo
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Aras Kargo takip bilgisini trackingNumber veya integrationCode ile getirir.
    /// </summary>
    [HttpPost("aras/tracking")]
    public async Task<ActionResult<ApiResponse<ArasTrackingResponse>>> GetArasTrackingAsync(
        [FromBody] ExtensionRequest<ArasTrackingQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<ArasTrackingResponse>.Fail(error, 400));

        var query = request.Payload;
        if (string.IsNullOrWhiteSpace(query.TrackingNumber) && string.IsNullOrWhiteSpace(query.IntegrationCode))
            return BadRequest(ApiResponse<ArasTrackingResponse>.Fail("TrackingNumber veya IntegrationCode zorunludur.", 400));

        var result = await _arasCargoService.GetTrackingAsync(request.CompanyId, query, cancellationToken);
        return Ok(ApiResponse<ArasTrackingResponse>.Success(result));
    }

    /// <summary>
    /// Yurtiçi Kargo gönderi takip bilgisini kargo barkodu ile getirir.
    /// </summary>
    [HttpPost("yurtici/tracking")]
    public async Task<ActionResult<ApiResponse<YurticiTrackingResponse>>> GetYurticiTrackingAsync(
        [FromBody] ExtensionRequest<YurticiTrackingQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<YurticiTrackingResponse>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.CargoBarcode))
            return BadRequest(ApiResponse<YurticiTrackingResponse>.Fail("CargoBarcode zorunludur.", 400));

        var result = await _yurticiCargoService.GetTrackingAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<YurticiTrackingResponse>.Success(result));
    }

    /// <summary>
    /// MNG gönderi durumunu shipmentId ile getirir.
    /// </summary>
    [HttpPost("mng/package-status")]
    public async Task<ActionResult<ApiResponse<MngPackageStatusResponse>>> GetMngPackageStatusAsync(
        [FromBody] ExtensionRequest<MngPackageStatusQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MngPackageStatusResponse>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.ShipmentId))
            return BadRequest(ApiResponse<MngPackageStatusResponse>.Fail("ShipmentId zorunludur.", 400));

        var result = await _mngCargoService.GetPackageStatusAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MngPackageStatusResponse>.Success(result));
    }

    /// <summary>
    /// Sürat Kargo gönderi takip bilgisini referenceId ile getirir.
    /// </summary>
    [HttpPost("surat/tracking")]
    public async Task<ActionResult<ApiResponse<SuratTrackingResponse>>> GetSuratTrackingAsync(
        [FromBody] ExtensionRequest<SuratTrackingQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<SuratTrackingResponse>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.ReferenceId))
            return BadRequest(ApiResponse<SuratTrackingResponse>.Fail("ReferenceId zorunludur.", 400));

        var result = await _suratCargoService.GetTrackingAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<SuratTrackingResponse>.Success(result));
    }

    /// <summary>
    /// Hepsijet takip bilgisini barkod ile getirir.
    /// </summary>
    [HttpPost("hepsijet/tracking")]
    public async Task<ActionResult<ApiResponse<HepsijetTrackingData>>> GetHepsijetTrackingAsync(
        [FromBody] ExtensionRequest<HepsijetTrackingQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsijetTrackingData>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.Barcode))
            return BadRequest(ApiResponse<HepsijetTrackingData>.Fail("Barcode zorunludur.", 400));

        var result = await _hepsijetCargoService.GetTrackingAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<HepsijetTrackingData>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Nebim Integrator
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Nebim Integrator üzerinden tanımlı sorguyu (RunProc) parametreleriyle çalıştırır.
    /// </summary>
    [HttpPost("nebim/run-proc")]
    public async Task<ActionResult<ApiResponse<JsonElement>>> RunNebimProcAsync(
        [FromBody] ExtensionRequest<NebimRunProcRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<JsonElement>.Fail(error, 400));

        var result = await _nebimIntegratorService.RunProcAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<JsonElement>.Success(ParseNebimResult(result)));
    }

    /// <summary>
    /// Nebim Integrator post komutuna JSON modeli gönderir (sipariş, fatura vb.).
    /// </summary>
    [HttpPost("nebim/post")]
    public async Task<ActionResult<ApiResponse<JsonElement>>> PostNebimAsync(
        [FromBody] ExtensionRequest<NebimPostRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<JsonElement>.Fail(error, 400));

        var payload = request.Payload;
        if (string.IsNullOrWhiteSpace(payload.OperationName))
            return BadRequest(ApiResponse<JsonElement>.Fail("OperationName zorunludur.", 400));

        var result = await _nebimIntegratorService.PostAsync(request.CompanyId, payload.Content.GetRawText(), payload.OperationName, cancellationToken);
        return Ok(ApiResponse<JsonElement>.Success(ParseNebimResult(result)));
    }

    // ══════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Yalnızca CompanyId taşıyan istek zarfını doğrular; hata mesajı döner, geçerliyse null.
    /// </summary>
    private static string? Validate(ExtensionRequest? request)
    {
        return request is null || request.CompanyId == Guid.Empty
            ? "CompanyId zorunludur."
            : null;
    }

    /// <summary>
    /// CompanyId + Payload taşıyan istek zarfını doğrular; hata mesajı döner, geçerliyse null.
    /// </summary>
    private static string? Validate<TPayload>(ExtensionRequest<TPayload>? request)
    {
        if (request is null || request.CompanyId == Guid.Empty)
            return "CompanyId zorunludur.";

        return request.Payload is null
            ? "Payload zorunludur."
            : null;
    }

    /// <summary>
    /// Multipart fatura dosyası formunu doğrular ve additionalInformation JSON'unu çözer; hata mesajı döner, geçerliyse null.
    /// </summary>
    private static string? ValidateInvoiceFileForm(Guid companyId, IFormFile? invoiceFile, string? additionalInformation, out TrendyolEFaturamFileInfo fileInfo)
    {
        fileInfo = new TrendyolEFaturamFileInfo();

        if (companyId == Guid.Empty)
            return "CompanyId zorunludur.";

        if (invoiceFile is null || invoiceFile.Length == 0)
            return "invoiceFile (XML) zorunludur.";

        if (string.IsNullOrWhiteSpace(additionalInformation))
            return null;

        try
        {
            fileInfo = JsonSerializer.Deserialize<TrendyolEFaturamFileInfo>(additionalInformation, JsonSerializerOptions.Web) ?? fileInfo;
            return null;
        }
        catch (JsonException)
        {
            return "additionalInformation geçerli bir JSON olmalıdır.";
        }
    }

    private static async Task<TrendyolEFaturamInvoiceFile> ReadInvoiceFileAsync(IFormFile invoiceFile, CancellationToken cancellationToken)
    {
        using var stream = new System.IO.MemoryStream();
        await invoiceFile.CopyToAsync(stream, cancellationToken);
        return new TrendyolEFaturamInvoiceFile(invoiceFile.FileName, stream.ToArray());
    }

    // Nebim ham JSON döner; string olarak sarılırsa yanıtta çift escape'li görünür.
    private static JsonElement ParseNebimResult(string result)
    {
        try
        {
            using var document = JsonDocument.Parse(result);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(result);
        }
    }
}
