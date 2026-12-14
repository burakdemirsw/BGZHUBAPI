using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.Cargo;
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
/// Giriş ister; kullanıcı yalnız kendi şirketinin bağlantılarıyla işlem yapar (Sistem Yöneticisi her şirketinkiyle).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[CompanyAccessRequired]
[ApiController]
[Route("api/[controller]")]
public class ExtensionController : ControllerBase
{
    private readonly IIkasService _ikasService;
    private readonly IShopifyService _shopifyService;
    private readonly ITicimaxService _ticimaxService;
    private readonly IIdeasoftService _ideasoftService;
    private readonly ITrendyolService _trendyolService;
    private readonly IHepsiburadaService _hepsiburadaService;
    private readonly ICicekSepetiService _cicekSepetiService;
    private readonly IBoynerService _boynerService;
    private readonly IN11Service _n11Service;
    private readonly IBeymenService _beymenService;
    private readonly IModanisaService _modanisaService;
    private readonly IIdefixService _idefixService;
    private readonly IArasCargoService _arasCargoService;
    private readonly IYurticiCargoService _yurticiCargoService;
    private readonly IDhlCargoService _dhlCargoService;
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
        ICicekSepetiService cicekSepetiService,
        IBoynerService boynerService,
        IN11Service n11Service,
        IBeymenService beymenService,
        IModanisaService modanisaService,
        IIdefixService idefixService,
        IArasCargoService arasCargoService,
        IYurticiCargoService yurticiCargoService,
        IDhlCargoService dhlCargoService,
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
        _cicekSepetiService = cicekSepetiService;
        _boynerService = boynerService;
        _n11Service = n11Service;
        _beymenService = beymenService;
        _modanisaService = modanisaService;
        _idefixService = idefixService;
        _arasCargoService = arasCargoService;
        _yurticiCargoService = yurticiCargoService;
        _dhlCargoService = dhlCargoService;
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
    /// İkas ürünlerini ürün kodu (varyant SKU) listesine göre tüm varyantlarıyla getirir (en fazla 200 kod).
    /// </summary>
    [HttpPost("ikas/products/by-sku")]
    public async Task<ActionResult<ApiResponse<List<IkasProductDetailResponse>>>> GetIkasProductsBySkuAsync(
        [FromBody] ExtensionRequest<IkasProductsBySkuQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<IkasProductDetailResponse>>.Fail(error, 400));

        var result = await _ikasService.GetProductsBySkusAsync(request.CompanyId, request.Payload.Skus ?? [], cancellationToken);
        return Ok(ApiResponse<List<IkasProductDetailResponse>>.Success(result, result.Count));
    }

    /// <summary>
    /// İkas ürünlerini barkod listesine göre tüm varyantlarıyla getirir (en fazla 200 barkod).
    /// </summary>
    [HttpPost("ikas/products/by-barcode")]
    public async Task<ActionResult<ApiResponse<List<IkasProductDetailResponse>>>> GetIkasProductsByBarcodeAsync(
        [FromBody] ExtensionRequest<IkasProductsByBarcodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<IkasProductDetailResponse>>.Fail(error, 400));

        var result = await _ikasService.GetProductsByBarcodesAsync(request.CompanyId, request.Payload.Barcodes ?? [], cancellationToken);
        return Ok(ApiResponse<List<IkasProductDetailResponse>>.Success(result, result.Count));
    }

    /// <summary>
    /// İkas ürünlerini son güncellenme tarihi aralığına göre sayfalı getirir.
    /// </summary>
    [HttpPost("ikas/products/by-date-range")]
    public async Task<ActionResult<ApiResponse<IkasProductPage>>> GetIkasProductsByDateRangeAsync(
        [FromBody] ExtensionRequest<IkasProductsByDateQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IkasProductPage>.Fail(error, 400));

        var result = await _ikasService.GetProductsByDateRangeAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<IkasProductPage>.Success(result, result.Products.Count));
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

    /// <summary>
    /// Ham GraphQL sorgusunu İkas Admin API'sinde çalıştırır; yanıtın <c>data</c> bölümü döner.
    /// Mutation yalnızca <c>AllowMutation=true</c> ile çalışır.
    /// </summary>
    [HttpPost("ikas/graphql")]
    public async Task<ActionResult<ApiResponse<JsonElement?>>> ExecuteIkasGraphQlAsync(
        [FromBody] ExtensionRequest<GraphQlQueryRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<JsonElement?>.Fail(error, 400));

        var result = await _ikasService.ExecuteGraphQlAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<JsonElement?>.Success(result));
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
    /// Shopify ürün kartlarını ürün koduna (varyant SKU) göre tüm varyantlarıyla getirir.
    /// Tam eşleşme yoksa kod model kodu kabul edilip SKU öneki ile aranır.
    /// </summary>
    [HttpPost("shopify/products/by-product-code")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ShopifyProduct>>>> GetShopifyProductsByProductCodeAsync(
        [FromBody] ExtensionRequest<ShopifyProductCodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.ProductCode))
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail("ProductCode zorunludur.", 400));

        var result = await _shopifyService.GetProductsByProductCodeAsync(request.CompanyId, request.Payload.ProductCode, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail("Shopify ürünleri alınamadı.", 502));

        if (result.Count == 0)
            return NotFound(ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<IReadOnlyList<ShopifyProduct>>.Success(result));
    }

    /// <summary>
    /// Shopify ürün kartını barkoda göre tüm varyantlarıyla getirir.
    /// </summary>
    [HttpPost("shopify/products/by-barcode")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ShopifyProduct>>>> GetShopifyProductsByBarcodeAsync(
        [FromBody] ExtensionRequest<ShopifyProductBarcodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.Barcode))
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail("Barcode zorunludur.", 400));

        var result = await _shopifyService.GetProductsByBarcodeAsync(request.CompanyId, request.Payload.Barcode, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail("Shopify ürünleri alınamadı.", 502));

        if (result.Count == 0)
            return NotFound(ApiResponse<IReadOnlyList<ShopifyProduct>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<IReadOnlyList<ShopifyProduct>>.Success(result));
    }

    /// <summary>
    /// Shopify ürün kartlarını güncellenme / oluşturulma tarih aralığına göre tüm varyantlarıyla, cursor sayfalama ile getirir.
    /// </summary>
    [HttpPost("shopify/products/by-date-range")]
    public async Task<ActionResult<ApiResponse<ShopifyProductPage?>>> GetShopifyProductsByDateRangeAsync(
        [FromBody] ExtensionRequest<ShopifyProductDateRangeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<ShopifyProductPage?>.Fail(error, 400));

        var result = await _shopifyService.GetProductsByDateRangeAsync(request.CompanyId, request.Payload, cancellationToken);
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

    /// <summary>
    /// Ham GraphQL sorgusunu Shopify Admin API'sinde çalıştırır; yanıtın <c>data</c> bölümü döner.
    /// Mutation yalnızca <c>AllowMutation=true</c> ile çalışır.
    /// </summary>
    [HttpPost("shopify/graphql")]
    public async Task<ActionResult<ApiResponse<JsonElement?>>> ExecuteShopifyGraphQlAsync(
        [FromBody] ExtensionRequest<GraphQlQueryRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<JsonElement?>.Fail(error, 400));

        var result = await _shopifyService.ExecuteGraphQlAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<JsonElement?>.Success(result));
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
    /// Ticimax ürün kartlarını ürün (varyasyon stok) koduna göre getirir.
    /// </summary>
    [HttpPost("ticimax/products/by-product-code")]
    public async Task<ActionResult<ApiResponse<List<TicimaxProductResponse>>>> GetTicimaxProductsByProductCodeAsync(
        [FromBody] ExtensionRequest<TicimaxProductCodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<TicimaxProductResponse>>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.ProductCode))
            return BadRequest(ApiResponse<List<TicimaxProductResponse>>.Fail("ProductCode zorunludur.", 400));

        var result = await _ticimaxService.GetProductsByProductCodeAsync(request.CompanyId, request.Payload.ProductCode, cancellationToken);
        if (result.Count == 0)
            return NotFound(ApiResponse<List<TicimaxProductResponse>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<List<TicimaxProductResponse>>.Success(result));
    }

    /// <summary>
    /// Ticimax ürün kartını barkoda göre getirir.
    /// </summary>
    [HttpPost("ticimax/products/by-barcode")]
    public async Task<ActionResult<ApiResponse<List<TicimaxProductResponse>>>> GetTicimaxProductsByBarcodeAsync(
        [FromBody] ExtensionRequest<TicimaxProductBarcodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<TicimaxProductResponse>>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.Barcode))
            return BadRequest(ApiResponse<List<TicimaxProductResponse>>.Fail("Barcode zorunludur.", 400));

        var result = await _ticimaxService.GetProductsByBarcodeAsync(request.CompanyId, request.Payload.Barcode, cancellationToken);
        if (result.Count == 0)
            return NotFound(ApiResponse<List<TicimaxProductResponse>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<List<TicimaxProductResponse>>.Success(result));
    }

    /// <summary>
    /// Ticimax ürün kartlarını düzenlenme / eklenme / stok güncelleme tarih aralığına göre sayfalı getirir.
    /// </summary>
    [HttpPost("ticimax/products/by-date-range")]
    public async Task<ActionResult<ApiResponse<List<TicimaxProductResponse>>>> GetTicimaxProductsByDateRangeAsync(
        [FromBody] ExtensionRequest<TicimaxProductDateRangeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<TicimaxProductResponse>>.Fail(error, 400));

        var result = await _ticimaxService.GetProductsByDateRangeAsync(request.CompanyId, request.Payload, cancellationToken);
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
    /// Trendyol onaylı ürünlerini içerik bilgisiyle (başlık, marka, kategori, görsel, özellik, varyant) listeler.
    /// Barkod, ürün kodu, stok kodu, tarih ve durum filtreleri birlikte verilebilir; filtre yoksa tüm onaylı ürünler sayfalı döner.
    /// </summary>
    [HttpPost("trendyol/products")]
    public async Task<ActionResult<ApiResponse<TrendyolApprovedProductResponse?>>> GetTrendyolProductsAsync(
        [FromBody] ExtensionRequest<TrendyolApprovedProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolApprovedProductResponse?>.Fail(error, 400));

        var result = await _trendyolService.GetApprovedProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<TrendyolApprovedProductResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol onaylı ürününü ürün (model) koduna — productMainId — göre tüm renk ve varyantlarıyla getirir.
    /// </summary>
    [HttpPost("trendyol/products-by-code")]
    public async Task<ActionResult<ApiResponse<TrendyolApprovedProductResponse?>>> GetTrendyolProductsByCodeAsync(
        [FromBody] ExtensionRequest<TrendyolApprovedProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolApprovedProductResponse?>.Fail(error, 400));

        var payload = request.Payload;
        var result = await _trendyolService.GetApprovedProductsByProductCodeAsync(request.CompanyId, payload.ProductCode ?? string.Empty, payload.Page, payload.Size, cancellationToken);
        return Ok(ApiResponse<TrendyolApprovedProductResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol onaylı ürününü barkoda göre içerik ve tüm varyantlarıyla getirir.
    /// </summary>
    [HttpPost("trendyol/products-by-barcode")]
    public async Task<ActionResult<ApiResponse<TrendyolApprovedProductResponse?>>> GetTrendyolProductsByBarcodeAsync(
        [FromBody] ExtensionRequest<TrendyolApprovedProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolApprovedProductResponse?>.Fail(error, 400));

        var result = await _trendyolService.GetApprovedProductsByBarcodeAsync(request.CompanyId, request.Payload.Barcode ?? string.Empty, cancellationToken);
        return Ok(ApiResponse<TrendyolApprovedProductResponse?>.Success(result));
    }

    /// <summary>
    /// Trendyol'da tarih aralığında açılan / değişen onaylı ürünleri getirir.
    /// DateQueryType: VARIANT_CREATED_DATE, VARIANT_MODIFIED_DATE, CONTENT_MODIFIED_DATE. EndDate verilmezse bugündür.
    /// </summary>
    [HttpPost("trendyol/products-by-date")]
    public async Task<ActionResult<ApiResponse<TrendyolApprovedProductResponse?>>> GetTrendyolProductsByDateAsync(
        [FromBody] ExtensionRequest<TrendyolApprovedProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<TrendyolApprovedProductResponse?>.Fail(error, 400));

        var payload = request.Payload;
        if (payload.StartDate is not { } startDate)
            return BadRequest(ApiResponse<TrendyolApprovedProductResponse?>.Fail("StartDate zorunludur.", 400));

        var result = await _trendyolService.GetApprovedProductsByDateRangeAsync(
            request.CompanyId, startDate, payload.EndDate ?? DateTime.UtcNow, payload.DateQueryType, payload.Page, payload.Size, cancellationToken);
        return Ok(ApiResponse<TrendyolApprovedProductResponse?>.Success(result));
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
    /// Hepsiburada katalog ürün bilgisini barkodla getirir.
    /// </summary>
    [HttpPost("hepsiburada/products/by-barcode")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<HepsiburadaCatalogProduct>>>> GetHepsiburadaProductsByBarcodeAsync(
        [FromBody] ExtensionRequest<HepsiburadaProductStockQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IReadOnlyList<HepsiburadaCatalogProduct>>.Fail(error, 400));

        var result = await _hepsiburadaService.GetProductsByBarcodeAsync(request.CompanyId, request.Payload.Barcode ?? string.Empty, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<HepsiburadaCatalogProduct>>.Success(result, result.Count));
    }

    /// <summary>
    /// Hepsiburada katalog ürün bilgisini ürün koduyla (satıcı SKU veya "HB" ile başlayan Hepsiburada SKU) getirir.
    /// </summary>
    [HttpPost("hepsiburada/products/by-product-code")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<HepsiburadaCatalogProduct>>>> GetHepsiburadaProductsByProductCodeAsync(
        [FromBody] ExtensionRequest<HepsiburadaProductCodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<IReadOnlyList<HepsiburadaCatalogProduct>>.Fail(error, 400));

        var result = await _hepsiburadaService.GetProductsByProductCodeAsync(request.CompanyId, request.Payload.ProductCode ?? string.Empty, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<HepsiburadaCatalogProduct>>.Success(result, result.Count));
    }

    /// <summary>
    /// Tarih aralığında sipariş alan Hepsiburada ürünlerinin katalog bilgisini sayfalı getirir (en fazla 31 gün).
    /// </summary>
    [HttpPost("hepsiburada/products/by-date-range")]
    public async Task<ActionResult<ApiResponse<HepsiburadaProductDateRangeResponse>>> GetHepsiburadaProductsByDateRangeAsync(
        [FromBody] ExtensionRequest<HepsiburadaProductDateRangeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<HepsiburadaProductDateRangeResponse>.Fail(error, 400));

        var result = await _hepsiburadaService.GetProductsByDateRangeAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<HepsiburadaProductDateRangeResponse>.Success(result, result.TotalCount));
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
    /// Boyner ürün bilgilerini barkod, ürün kodu (model/stok kodu) veya tarih aralığı ile tüm sayfalarıyla getirir.
    /// </summary>
    [HttpPost("boyner/products/info")]
    public async Task<ActionResult<ApiResponse<BoynerProductInfoResponse>>> GetBoynerProductInfoAsync(
        [FromBody] ExtensionRequest<BoynerProductInfoQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BoynerProductInfoResponse>.Fail(error, 400));

        var result = await _boynerService.GetProductInfoAsync(request.CompanyId, request.Payload, cancellationToken);
        if (result.Products.Count == 0)
            return NotFound(ApiResponse<BoynerProductInfoResponse>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<BoynerProductInfoResponse>.Success(result, result.Products.Count));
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
    // Modanisa
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Modanisa siparişlerini tarih aralığı (en fazla 7 gün) ve filtrelerle getirir (ham JSON).
    /// </summary>
    [HttpPost("modanisa/orders")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetModanisaOrdersAsync(
        [FromBody] ExtensionRequest<ModanisaOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _modanisaService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Modanisa'ya gönderilen ürünleri ürün kodu, barkod, takip kodu, onay durumu ve tarihe göre getirir (ham JSON).
    /// </summary>
    [HttpPost("modanisa/products")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetModanisaProductsAsync(
        [FromBody] ExtensionRequest<ModanisaProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _modanisaService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Modanisa'da varyant kodu veya barkod bazlı fiyat günceller; yanıtta batchId döner.
    /// </summary>
    [HttpPost("modanisa/products/price")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> UpdateModanisaPriceAsync(
        [FromBody] ExtensionRequest<ModanisaUpdatePriceRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _modanisaService.UpdatePriceAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Modanisa'da varyant kodu veya barkod bazlı stok günceller; yanıtta batchId döner.
    /// </summary>
    [HttpPost("modanisa/products/stock")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> UpdateModanisaStockAsync(
        [FromBody] ExtensionRequest<ModanisaUpdateStockRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _modanisaService.UpdateStockAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // İdefix
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// İdefix ürün havuzundaki ürünleri barkod ve durum filtresiyle listeler (ham JSON).
    /// </summary>
    [HttpPost("idefix/products")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixProductsAsync(
        [FromBody] ExtensionRequest<IdefixProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix'e barkod bazlı stok ve fiyat gönderir; yanıtta batchRequestId döner.
    /// </summary>
    [HttpPost("idefix/products/inventory")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> UploadIdefixInventoryAsync(
        [FromBody] ExtensionRequest<IdefixInventoryUploadRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.UploadInventoryAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix stok ve fiyat gönderiminin sonucunu batchRequestId ile sorgular (ham JSON).
    /// </summary>
    [HttpPost("idefix/products/inventory-result")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixInventoryResultAsync(
        [FromBody] ExtensionRequest<IdefixInventoryResultQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetInventoryResultAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix sevkiyatlarını (satıcı bazlı siparişleri) filtreyle listeler (ham JSON).
    /// </summary>
    [HttpPost("idefix/orders")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixOrdersAsync(
        [FromBody] ExtensionRequest<IdefixOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Satıcının kestiği e-Arşiv / e-Fatura linkini İdefix sevkiyatına iletir.
    /// </summary>
    [HttpPost("idefix/orders/invoice-link")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> SendIdefixInvoiceLinkAsync(
        [FromBody] ExtensionRequest<IdefixInvoiceLinkRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.SendInvoiceLinkAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix iade taleplerini listeler (ham JSON).
    /// </summary>
    [HttpPost("idefix/claims")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixClaimsAsync(
        [FromBody] ExtensionRequest<IdefixClaimQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetClaimsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix ürün sorularını barkod ve tarih aralığıyla listeler (ham JSON).
    /// </summary>
    [HttpPost("idefix/questions")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixCustomerQuestionsAsync(
        [FromBody] ExtensionRequest<IdefixQuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetCustomerQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Tek bir İdefix ürün sorusunu id ile getirir (ham JSON).
    /// </summary>
    [HttpPost("idefix/questions/by-id")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixCustomerQuestionAsync(
        [FromBody] ExtensionRequest<IdefixQuestionIdQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix ürün sorusunu yanıtlar; yanıt müşteriye yayınlanır.
    /// </summary>
    [HttpPost("idefix/questions/answer")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> AnswerIdefixCustomerQuestionAsync(
        [FromBody] ExtensionRequest<IdefixAnswerQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.AnswerCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix sipariş sorularını sipariş, sevkiyat, durum ve tarih aralığıyla listeler (ham JSON).
    /// </summary>
    [HttpPost("idefix/order-questions")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixOrderQuestionsAsync(
        [FromBody] ExtensionRequest<IdefixOrderQuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetOrderQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Tek bir İdefix sipariş sorusunu id ile getirir (ham JSON).
    /// </summary>
    [HttpPost("idefix/order-questions/by-id")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetIdefixOrderQuestionAsync(
        [FromBody] ExtensionRequest<IdefixQuestionIdQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.GetOrderQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// İdefix sipariş sorusunu yanıtlar; yanıt müşteriye iletilir.
    /// </summary>
    [HttpPost("idefix/order-questions/answer")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> AnswerIdefixOrderQuestionAsync(
        [FromBody] ExtensionRequest<IdefixAnswerOrderQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail(error, 400));

        var result = await _idefixService.AnswerOrderQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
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
    /// Beymen ürünlerini barkod, model kodu, stok kodu ve durum filtresiyle sayfalı listeler.
    /// </summary>
    [HttpPost("beymen/products")]
    public async Task<ActionResult<ApiResponse<BeymenProductListResponse>>> GetBeymenProductsAsync(
        [FromBody] ExtensionRequest<BeymenProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BeymenProductListResponse>.Fail(error, 400));

        var result = await _beymenService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<BeymenProductListResponse>.Success(result));
    }

    /// <summary>
    /// Beymen ürünlerini ürün koduna göre getirir; kod önce model kodu (tüm varyantlar), sonra stok kodu olarak aranır.
    /// </summary>
    [HttpPost("beymen/products/by-product-code")]
    public async Task<ActionResult<ApiResponse<List<BeymenCatalogProduct>>>> GetBeymenProductsByProductCodeAsync(
        [FromBody] ExtensionRequest<BeymenProductCodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<BeymenCatalogProduct>>.Fail(error, 400));

        var result = await _beymenService.GetProductsByProductCodeAsync(request.CompanyId, request.Payload.ProductCode, cancellationToken);
        if (result.Count == 0)
            return NotFound(ApiResponse<List<BeymenCatalogProduct>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<List<BeymenCatalogProduct>>.Success(result));
    }

    /// <summary>
    /// Beymen ürününü barkoda göre getirir.
    /// </summary>
    [HttpPost("beymen/products/by-barcode")]
    public async Task<ActionResult<ApiResponse<List<BeymenCatalogProduct>>>> GetBeymenProductsByBarcodeAsync(
        [FromBody] ExtensionRequest<BeymenProductBarcodeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<BeymenCatalogProduct>>.Fail(error, 400));

        var result = await _beymenService.GetProductsByBarcodeAsync(request.CompanyId, request.Payload.Barcode, cancellationToken);
        if (result.Count == 0)
            return NotFound(ApiResponse<List<BeymenCatalogProduct>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<List<BeymenCatalogProduct>>.Success(result));
    }

    /// <summary>
    /// Tarih aralığındaki Beymen siparişlerinde geçen modellerin ürün kartlarını getirir (Beymen ürün API'sinde tarih filtresi yoktur).
    /// Yanıtta HasMore dönerse aynı aralık NextPage ile tekrar sorgulanır.
    /// </summary>
    [HttpPost("beymen/products/by-date-range")]
    public async Task<ActionResult<ApiResponse<BeymenProductDateRangeResponse>>> GetBeymenProductsByDateRangeAsync(
        [FromBody] ExtensionRequest<BeymenProductDateRangeQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<BeymenProductDateRangeResponse>.Fail(error, 400));

        var result = await _beymenService.GetProductsByDateRangeAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<BeymenProductDateRangeResponse>.Success(result));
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
    // Çiçeksepeti
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Çiçeksepeti ürünlerini durum, stok kodu ve varyant adı filtresiyle sayfalı listeler.
    /// </summary>
    [HttpPost("ciceksepeti/products")]
    public async Task<ActionResult<ApiResponse<CicekSepetiProductListResponse>>> GetCicekSepetiProductsAsync(
        [FromBody] ExtensionRequest<CicekSepetiProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiProductListResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiProductListResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti stok ve fiyatlarını tedarikçi varyant koduyla günceller (en fazla 200 kalem); dönen batchId ile sonuç izlenir.
    /// </summary>
    [HttpPost("ciceksepeti/products/price-and-stock")]
    public async Task<ActionResult<ApiResponse<CicekSepetiBatchResponse>>> UpdateCicekSepetiPriceAndStockAsync(
        [FromBody] ExtensionRequest<CicekSepetiUpdatePriceAndStockRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiBatchResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.UpdatePriceAndStockAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiBatchResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti ürün / stok-fiyat işleminin kalem bazlı sonucunu batchId ile getirir.
    /// </summary>
    [HttpPost("ciceksepeti/products/batch-status")]
    public async Task<ActionResult<ApiResponse<CicekSepetiBatchStatusResponse>>> GetCicekSepetiBatchStatusAsync(
        [FromBody] ExtensionRequest<CicekSepetiBatchStatusQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiBatchStatusResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.GetBatchStatusAsync(request.CompanyId, request.Payload.BatchId ?? string.Empty, cancellationToken);
        return Ok(ApiResponse<CicekSepetiBatchStatusResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti siparişlerini alt sipariş bazında tarih aralığı, durum veya sipariş numarasına göre listeler.
    /// </summary>
    [HttpPost("ciceksepeti/orders")]
    public async Task<ActionResult<ApiResponse<CicekSepetiOrderResponse>>> GetCicekSepetiOrdersAsync(
        [FromBody] ExtensionRequest<CicekSepetiOrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiOrderResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiOrderResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti alt siparişlerine fatura (base64 PDF veya PDF linki) gönderir; müşteriye mail atılır.
    /// </summary>
    [HttpPost("ciceksepeti/orders/invoice")]
    public async Task<ActionResult<ApiResponse<CicekSepetiRawResponse>>> SendCicekSepetiInvoiceAsync(
        [FromBody] ExtensionRequest<CicekSepetiSendInvoiceRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiRawResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.SendInvoiceAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiRawResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti iade / değişim talebi gelmiş siparişleri listeler.
    /// </summary>
    [HttpPost("ciceksepeti/claims")]
    public async Task<ActionResult<ApiResponse<CicekSepetiClaimResponse>>> GetCicekSepetiClaimsAsync(
        [FromBody] ExtensionRequest<CicekSepetiClaimQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiClaimResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.GetClaimsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiClaimResponse>.Success(result));
    }

    /// <summary>
    /// Entegrasyon dışı kargoyla gelen iadenin teslim alındığını bildirir ("İade Tedarikçide").
    /// </summary>
    [HttpPost("ciceksepeti/claims/refund-received")]
    public async Task<ActionResult<ApiResponse<CicekSepetiRefundReceivedResponse>>> MarkCicekSepetiRefundReceivedAsync(
        [FromBody] ExtensionRequest<CicekSepetiRefundReceivedRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiRefundReceivedResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.MarkRefundReceivedAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiRefundReceivedResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti ürün sorularını tarih aralığı, ürün kodu, cevap ve yayın durumuna göre listeler.
    /// </summary>
    [HttpPost("ciceksepeti/customer-questions")]
    public async Task<ActionResult<ApiResponse<CicekSepetiQuestionResponse>>> GetCicekSepetiCustomerQuestionsAsync(
        [FromBody] ExtensionRequest<CicekSepetiQuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiQuestionResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.GetCustomerQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiQuestionResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti ürün sorusuna işlem uygular (cevapla ve yayınla, yalnızca müşteriye cevapla, uygunsuz içerik, başka satıcıya ait).
    /// </summary>
    [HttpPost("ciceksepeti/customer-questions/answer")]
    public async Task<ActionResult<ApiResponse<CicekSepetiRawResponse>>> AnswerCicekSepetiCustomerQuestionAsync(
        [FromBody] ExtensionRequest<CicekSepetiAnswerQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiRawResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.AnswerCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CicekSepetiRawResponse>.Success(result));
    }

    /// <summary>
    /// Çiçeksepeti soru cevaplama işlem türlerini (BranchActionId) ve alt türlerini (BranchActionDetailId) getirir.
    /// </summary>
    [HttpPost("ciceksepeti/customer-questions/actions")]
    public async Task<ActionResult<ApiResponse<CicekSepetiRawResponse>>> GetCicekSepetiQuestionActionsAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CicekSepetiRawResponse>.Fail(error, 400));

        var result = await _cicekSepetiService.GetQuestionActionsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<CicekSepetiRawResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // n11 — Sipariş
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sipariş paketlerini tarih, durum, sipariş/paket numarası filtreleriyle listeler.
    /// </summary>
    [HttpPost("n11/orders")]
    public async Task<ActionResult<ApiResponse<N11OrderPage>>> GetN11OrdersAsync(
        [FromBody] ExtensionRequest<N11OrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OrderPage>.Fail(error, 400));

        var result = await _n11Service.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OrderPage>.Success(result));
    }

    /// <summary>
    /// Siparişe fatura linki kaydeder (önceki link yenisiyle değişir).
    /// </summary>
    [HttpPost("n11/orders/invoice-link")]
    public async Task<ActionResult<ApiResponse<N11InvoiceLinkResponse>>> SaveN11InvoiceLinkAsync(
        [FromBody] ExtensionRequest<N11InvoiceLinkRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11InvoiceLinkResponse>.Fail(error, 400));

        var result = await _n11Service.SaveInvoiceLinkAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11InvoiceLinkResponse>.Success(result));
    }

    /// <summary>
    /// n11faturam faturasının görüntüleme linkini üretip siparişe kaydeder.
    /// </summary>
    [HttpPost("n11/orders/n11faturam-invoice-link")]
    public async Task<ActionResult<ApiResponse<N11InvoiceLinkResponse>>> SaveN11FaturamInvoiceLinkAsync(
        [FromBody] ExtensionRequest<N11FaturamInvoiceLinkRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11InvoiceLinkResponse>.Fail(error, 400));

        var result = await _n11Service.SaveN11FaturamInvoiceLinkAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11InvoiceLinkResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // n11 — Ürün
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Satıcı ürünlerini filtrelerle listeler.
    /// </summary>
    [HttpPost("n11/products")]
    public async Task<ActionResult<ApiResponse<N11ProductPage>>> GetN11ProductsAsync(
        [FromBody] ExtensionRequest<N11ProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11ProductPage>.Fail(error, 400));

        var result = await _n11Service.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11ProductPage>.Success(result));
    }

    /// <summary>
    /// Stok kodu bazında fiyat/stok günceller; task id döner.
    /// </summary>
    [HttpPost("n11/products/price-stock")]
    public async Task<ActionResult<ApiResponse<N11ProductTaskResponse>>> UpdateN11PriceAndStockAsync(
        [FromBody] ExtensionRequest<N11PriceStockUpdateRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11ProductTaskResponse>.Fail(error, 400));

        var result = await _n11Service.UpdatePriceAndStockAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11ProductTaskResponse>.Success(result));
    }

    /// <summary>
    /// Ürün task'ının SKU bazlı sonucunu getirir.
    /// </summary>
    [HttpPost("n11/products/task-detail")]
    public async Task<ActionResult<ApiResponse<N11TaskDetailResponse>>> GetN11TaskDetailAsync(
        [FromBody] ExtensionRequest<N11TaskDetailQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11TaskDetailResponse>.Fail(error, 400));

        var result = await _n11Service.GetTaskDetailAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11TaskDetailResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // n11 — Kategori
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// n11 kategori ağacının tamamını getirir.
    /// </summary>
    [HttpPost("n11/categories")]
    public async Task<ActionResult<ApiResponse<N11CategoryTree>>> GetN11CategoriesAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11CategoryTree>.Fail(error, 400));

        var result = await _n11Service.GetCategoriesAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<N11CategoryTree>.Success(result));
    }

    /// <summary>
    /// Kategori ağacında ada göre arar.
    /// </summary>
    [HttpPost("n11/categories/search")]
    public async Task<ActionResult<ApiResponse<List<N11CategoryMatch>>>> SearchN11CategoriesAsync(
        [FromBody] ExtensionRequest<N11CategorySearchQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<N11CategoryMatch>>.Fail(error, 400));

        var result = await _n11Service.SearchCategoriesAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<N11CategoryMatch>>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // n11 — Müşteri soruları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Müşteri sorularını listeler.
    /// </summary>
    [HttpPost("n11/customer-questions")]
    public async Task<ActionResult<ApiResponse<N11QuestionListResponse>>> GetN11CustomerQuestionsAsync(
        [FromBody] ExtensionRequest<N11QuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11QuestionListResponse>.Fail(error, 400));

        var result = await _n11Service.GetCustomerQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11QuestionListResponse>.Success(result));
    }

    /// <summary>
    /// Müşteri sorusunun detayını getirir.
    /// </summary>
    [HttpPost("n11/customer-questions/detail")]
    public async Task<ActionResult<ApiResponse<N11QuestionDetail>>> GetN11CustomerQuestionDetailAsync(
        [FromBody] ExtensionRequest<N11QuestionDetailQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11QuestionDetail>.Fail(error, 400));

        var result = await _n11Service.GetCustomerQuestionDetailAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11QuestionDetail>.Success(result));
    }

    /// <summary>
    /// Müşteri sorusunu yanıtlar.
    /// </summary>
    [HttpPost("n11/customer-questions/answer")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> AnswerN11CustomerQuestionAsync(
        [FromBody] ExtensionRequest<N11AnswerQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.AnswerCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // n11 — İade
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// İade taleplerini listeler.
    /// </summary>
    [HttpPost("n11/claims")]
    public async Task<ActionResult<ApiResponse<N11ClaimListResponse>>> GetN11ClaimsAsync(
        [FromBody] ExtensionRequest<N11ClaimQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11ClaimListResponse>.Fail(error, 400));

        var result = await _n11Service.GetClaimsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11ClaimListResponse>.Success(result));
    }

    /// <summary>
    /// İade ret nedenlerini getirir.
    /// </summary>
    [HttpPost("n11/claims/deny-reasons")]
    public async Task<ActionResult<ApiResponse<List<N11ReasonType>>>> GetN11ClaimDenyReasonsAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<N11ReasonType>>.Fail(error, 400));

        var result = await _n11Service.GetClaimDenyReasonsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<N11ReasonType>>.Success(result));
    }

    /// <summary>
    /// İade erteleme nedenlerini getirir.
    /// </summary>
    [HttpPost("n11/claims/pending-reasons")]
    public async Task<ActionResult<ApiResponse<List<N11ReasonType>>>> GetN11ClaimPendingReasonsAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<N11ReasonType>>.Fail(error, 400));

        var result = await _n11Service.GetClaimPendingReasonsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<N11ReasonType>>.Success(result));
    }

    /// <summary>
    /// İade talebini onaylar.
    /// </summary>
    [HttpPost("n11/claims/approve")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> ApproveN11ClaimAsync(
        [FromBody] ExtensionRequest<N11ApproveClaimRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.ApproveClaimAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
    }

    /// <summary>
    /// İade talebini reddeder.
    /// </summary>
    [HttpPost("n11/claims/deny")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> DenyN11ClaimAsync(
        [FromBody] ExtensionRequest<N11DenyClaimRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.DenyClaimAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
    }

    /// <summary>
    /// İade talebini erteler.
    /// </summary>
    [HttpPost("n11/claims/pend")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> PendN11ClaimAsync(
        [FromBody] ExtensionRequest<N11PendClaimRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.PendClaimAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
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
    /// DHL gönderi durumunu gönderi (takip) numarası ya da referans numarasıyla getirir.
    /// </summary>
    [HttpPost("dhl/package-status")]
    public async Task<ActionResult<ApiResponse<DhlPackageStatusResponse>>> GetDhlPackageStatusAsync(
        [FromBody] ExtensionRequest<DhlPackageStatusQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<DhlPackageStatusResponse>.Fail(error, 400));

        if (string.IsNullOrWhiteSpace(request.Payload.ShipmentId))
            return BadRequest(ApiResponse<DhlPackageStatusResponse>.Fail("ShipmentId zorunludur.", 400));

        var result = await _dhlCargoService.GetPackageStatusAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<DhlPackageStatusResponse>.Success(result));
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

    // ── Kargo oluşturma (tüm firmalar aynı CreateCargoRequest'i alır; açılan gönderiler CargoShipments'a yazılır) ──

    /// <summary>
    /// DHL Kargo'da gönderi oluşturur (createOrder).
    /// </summary>
    [HttpPost("dhl/create-cargo")]
    public async Task<ActionResult<ApiResponse<CreateCargoResponse>>> CreateDhlCargoAsync(
        [FromBody] ExtensionRequest<CreateCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CreateCargoResponse>.Fail(error, 400));

        var result = await _dhlCargoService.CreateCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CreateCargoResponse>.Success(result));
    }

    /// <summary>
    /// DHL Kargo'da iade gönderisi oluşturur (createReturnOrder); yanıtta müşteriye gönderilecek
    /// iade etiketi adresi döner.
    /// </summary>
    [HttpPost("dhl/create-return-cargo")]
    public async Task<ActionResult<ApiResponse<CreateReturnCargoResponse>>> CreateDhlReturnCargoAsync(
        [FromBody] ExtensionRequest<CreateReturnCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CreateReturnCargoResponse>.Fail(error, 400));

        var result = await _dhlCargoService.CreateReturnCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CreateReturnCargoResponse>.Success(result));
    }

    /// <summary>
    /// Aras Kargo'da gönderi oluşturur (SetOrder).
    /// </summary>
    [HttpPost("aras/create-cargo")]
    public async Task<ActionResult<ApiResponse<CreateCargoResponse>>> CreateArasCargoAsync(
        [FromBody] ExtensionRequest<CreateCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CreateCargoResponse>.Fail(error, 400));

        var result = await _arasCargoService.CreateCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CreateCargoResponse>.Success(result));
    }

    /// <summary>
    /// Yurtiçi Kargo'da gönderi oluşturur (createShipment).
    /// </summary>
    [HttpPost("yurtici/create-cargo")]
    public async Task<ActionResult<ApiResponse<CreateCargoResponse>>> CreateYurticiCargoAsync(
        [FromBody] ExtensionRequest<CreateCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CreateCargoResponse>.Fail(error, 400));

        var result = await _yurticiCargoService.CreateCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CreateCargoResponse>.Success(result));
    }

    /// <summary>
    /// Sürat Kargo'da gönderi ve barkod oluşturur (OrtakBarkodOlustur).
    /// </summary>
    [HttpPost("surat/create-cargo")]
    public async Task<ActionResult<ApiResponse<CreateCargoResponse>>> CreateSuratCargoAsync(
        [FromBody] ExtensionRequest<CreateCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CreateCargoResponse>.Fail(error, 400));

        var result = await _suratCargoService.CreateCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CreateCargoResponse>.Success(result));
    }

    /// <summary>
    /// Hepsijet'te gönderi oluşturur (sendDeliveryOrderEnhanced) ve ZPL barkodları döner.
    /// </summary>
    [HttpPost("hepsijet/create-cargo")]
    public async Task<ActionResult<ApiResponse<CreateCargoResponse>>> CreateHepsijetCargoAsync(
        [FromBody] ExtensionRequest<CreateCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CreateCargoResponse>.Fail(error, 400));

        var result = await _hepsijetCargoService.CreateCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CreateCargoResponse>.Success(result));
    }

    // ── Kargo iptal / silme (tüm firmalar aynı CancelCargoRequest'i alır; açılan gönderiler CargoShipments'a yazılır) ──

    /// <summary>
    /// DHL Kargo gönderisini iptal eder (cancelshipment).
    /// </summary>
    [HttpPost("dhl/cancel-cargo")]
    public async Task<ActionResult<ApiResponse<CancelCargoResponse>>> CancelDhlCargoAsync(
        [FromBody] ExtensionRequest<CancelCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CancelCargoResponse>.Fail(error, 400));

        var result = await _dhlCargoService.CancelCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CancelCargoResponse>.Success(result));
    }

    /// <summary>
    /// Aras Kargo gönderisini iptal eder (CancelDispatch).
    /// </summary>
    [HttpPost("aras/cancel-cargo")]
    public async Task<ActionResult<ApiResponse<CancelCargoResponse>>> CancelArasCargoAsync(
        [FromBody] ExtensionRequest<CancelCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CancelCargoResponse>.Fail(error, 400));

        var result = await _arasCargoService.CancelCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CancelCargoResponse>.Success(result));
    }

    /// <summary>
    /// Yurtiçi Kargo gönderisini iptal eder (cancelShipment).
    /// </summary>
    [HttpPost("yurtici/cancel-cargo")]
    public async Task<ActionResult<ApiResponse<CancelCargoResponse>>> CancelYurticiCargoAsync(
        [FromBody] ExtensionRequest<CancelCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CancelCargoResponse>.Fail(error, 400));

        var result = await _yurticiCargoService.CancelCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CancelCargoResponse>.Success(result));
    }

    /// <summary>
    /// Sürat Kargo gönderisini siler (GonderiSil).
    /// </summary>
    [HttpPost("surat/cancel-cargo")]
    public async Task<ActionResult<ApiResponse<CancelCargoResponse>>> CancelSuratCargoAsync(
        [FromBody] ExtensionRequest<CancelCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CancelCargoResponse>.Fail(error, 400));

        var result = await _suratCargoService.CancelCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CancelCargoResponse>.Success(result));
    }

    /// <summary>
    /// Hepsijet gönderisini siler (deleteDeliveryOrder).
    /// </summary>
    [HttpPost("hepsijet/cancel-cargo")]
    public async Task<ActionResult<ApiResponse<CancelCargoResponse>>> CancelHepsijetCargoAsync(
        [FromBody] ExtensionRequest<CancelCargoRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<CancelCargoResponse>.Fail(error, 400));

        var result = await _hepsijetCargoService.CancelCargoAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<CancelCargoResponse>.Success(result));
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
