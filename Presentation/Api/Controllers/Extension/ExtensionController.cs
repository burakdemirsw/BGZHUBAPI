using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Marketplace;
using Application.DTOs.Nebim;
using Application.Services.Marketplace;
using Application.Services.Nebim;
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
    private readonly INebimIntegratorService _nebimIntegratorService;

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
        IHepsijetCargoService hepsijetCargoService,
        INebimIntegratorService nebimIntegratorService)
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
        _nebimIntegratorService = nebimIntegratorService;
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
    /// İkas siparişlerini tarih aralığı, müşteri e-postası ve durum filtreleriyle sayfalı listeler.
    /// </summary>
    [HttpPost("ikas/orders")]
    public async Task<ActionResult<ApiResponse<IkasOrderPage>>> GetIkasOrdersAsync(
        [FromQuery] Guid companyId,
        [FromBody] IkasOrderQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<IkasOrderPage>.Fail("CompanyId zorunludur.", 400));

        var result = await _ikasService.GetOrdersAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<IkasOrderPage>.Success(result));
    }

    /// <summary>
    /// İkas ürünlerini arama, SKU, barkod veya ürün ID ile getirir (varyant fiyat ve stoklarıyla).
    /// </summary>
    [HttpPost("ikas/products")]
    public async Task<ActionResult<ApiResponse<List<IkasProductDetailResponse>>>> GetIkasProductsAsync(
        [FromQuery] Guid companyId,
        [FromBody] IkasProductQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<IkasProductDetailResponse>>.Fail("CompanyId zorunludur.", 400));

        var result = await _ikasService.GetProductsAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<List<IkasProductDetailResponse>>.Success(result));
    }

    /// <summary>
    /// İkas varyant stoklarını barkod/ürün kodu listesiyle getirir. Kod verilmeyip MaxStockCount verilirse kritik stok taraması yapılır.
    /// </summary>
    [HttpPost("ikas/stocks")]
    public async Task<ActionResult<ApiResponse<List<IkasVariantStockResponse>>>> GetIkasStocksAsync(
        [FromQuery] Guid companyId,
        [FromBody] IkasStockQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<IkasVariantStockResponse>>.Fail("CompanyId zorunludur.", 400));

        var result = await _ikasService.GetStocksAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<List<IkasVariantStockResponse>>.Success(result));
    }

    /// <summary>
    /// Tek bir barkod veya ürün kodu için İkas varyant stoğunu getirir.
    /// </summary>
    [HttpGet("ikas/stocks/by-code")]
    public async Task<ActionResult<ApiResponse<List<IkasVariantStockResponse>>>> GetIkasStocksByCodeAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string code,
        [FromQuery] string? stockLocationId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<IkasVariantStockResponse>>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(code))
            return BadRequest(ApiResponse<List<IkasVariantStockResponse>>.Fail("Barkod veya ürün kodu zorunludur.", 400));

        var result = await _ikasService.GetStocksAsync(companyId, new IkasStockQuery(Codes: [code], StockLocationId: stockLocationId), cancellationToken);
        return Ok(ApiResponse<List<IkasVariantStockResponse>>.Success(result));
    }

    /// <summary>
    /// İkas stok lokasyonlarını (depo/mağaza) getirir.
    /// </summary>
    [HttpGet("ikas/stock-locations")]
    public async Task<ActionResult<ApiResponse<List<IkasStockLocationResponse>>>> GetIkasStockLocationsAsync(
        [FromQuery] Guid companyId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<IkasStockLocationResponse>>.Fail("CompanyId zorunludur.", 400));

        var result = await _ikasService.GetStockLocationsAsync(companyId, cancellationToken);
        return Ok(ApiResponse<List<IkasStockLocationResponse>>.Success(result));
    }

    /// <summary>
    /// İkas varyant/depo stok sayılarını mutlak değer olarak günceller.
    /// </summary>
    [HttpPost("ikas/update-stocks")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateIkasStocksAsync(
        [FromQuery] Guid companyId,
        [FromBody] UpdateIkasStockRequest request,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<bool>.Fail("CompanyId zorunludur.", 400));

        var result = await _ikasService.UpdateStocksAsync(companyId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(result));
    }

    /// <summary>
    /// İkas varyant fiyatlarını günceller.
    /// </summary>
    [HttpPost("ikas/update-variant-prices")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateIkasVariantPricesAsync(
        [FromQuery] Guid companyId,
        [FromBody] UpdateIkasVariantPricesRequest request,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<bool>.Fail("CompanyId zorunludur.", 400));

        var result = await _ikasService.UpdateVariantPricesAsync(companyId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(result));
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
    /// Shopify siparişlerini tarih/durum filtresi ve cursor sayfalama ile listeler.
    /// </summary>
    [HttpPost("shopify/orders")]
    public async Task<ActionResult<ApiResponse<ShopifyOrderPage?>>> GetShopifyOrdersAsync(
        [FromQuery] Guid companyId,
        [FromBody] ShopifyOrderListQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<ShopifyOrderPage?>.Fail("CompanyId zorunludur.", 400));

        var result = await _shopifyService.GetOrderListAsync(companyId, query, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<ShopifyOrderPage?>.Fail("Shopify siparişleri alınamadı.", 502));

        return Ok(ApiResponse<ShopifyOrderPage?>.Success(result));
    }

    /// <summary>
    /// Shopify ürünlerini arama filtresi ve cursor sayfalama ile listeler.
    /// </summary>
    [HttpPost("shopify/products")]
    public async Task<ActionResult<ApiResponse<ShopifyProductPage?>>> GetShopifyProductsAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? search,
        [FromQuery] int limit = 10,
        [FromQuery] string? after = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<ShopifyProductPage?>.Fail("CompanyId zorunludur.", 400));

        var result = await _shopifyService.GetProductsAsync(companyId, new ShopifyProductQuery(search, limit, after), cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<ShopifyProductPage?>.Fail("Shopify ürünleri alınamadı.", 502));

        return Ok(ApiResponse<ShopifyProductPage?>.Success(result));
    }

    /// <summary>
    /// Shopify varyantlarının lokasyon bazlı stok bilgisini barkod veya ürün kodu ile getirir.
    /// </summary>
    [HttpPost("shopify/stock")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ShopifyStockResponse>?>>> GetShopifyStockAsync(
        [FromQuery] Guid companyId,
        [FromBody] ShopifyStockQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail("CompanyId zorunludur.", 400));

        if (!query.HasFilter)
            return BadRequest(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _shopifyService.GetStockAsync(companyId, query, cancellationToken);
        if (result is null)
            return StatusCode(502, ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail("Shopify stok bilgisi alınamadı.", 502));

        if (result.Count == 0)
            return NotFound(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<IReadOnlyList<ShopifyStockResponse>?>.Success(result));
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
    /// Ticimax siparişlerini tarih aralığı ve sayfalama ile listeler.
    /// </summary>
    [HttpPost("ticimax/orders")]
    public async Task<ActionResult<ApiResponse<List<WebSiparis>>>> GetTicimaxOrdersAsync(
        [FromQuery] Guid companyId,
        [FromBody] TicimaxOrderQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<WebSiparis>>.Fail("CompanyId zorunludur.", 400));

        var result = await _ticimaxService.GetOrdersAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<List<WebSiparis>>.Success(result));
    }

    /// <summary>
    /// Ticimax ürün kartlarını varyasyonları (stok, fiyat) ile birlikte getirir.
    /// </summary>
    [HttpPost("ticimax/products")]
    public async Task<ActionResult<ApiResponse<List<TicimaxProductResponse>>>> GetTicimaxProductsAsync(
        [FromQuery] Guid companyId,
        [FromBody] TicimaxProductQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<TicimaxProductResponse>>.Fail("CompanyId zorunludur.", 400));

        var result = await _ticimaxService.GetProductsAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<List<TicimaxProductResponse>>.Success(result));
    }

    /// <summary>
    /// Ticimax ürün stoğunu barkod veya ürün koduna göre getirir.
    /// </summary>
    [HttpPost("ticimax/stocks")]
    public async Task<ActionResult<ApiResponse<List<TicimaxProductStockResponse>>>> GetTicimaxStocksAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? barcode,
        [FromQuery] string? productCode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<List<TicimaxProductStockResponse>>.Fail("CompanyId zorunludur.", 400));

        var query = new TicimaxStockQuery(barcode, productCode);
        if (!query.HasAnyFilter)
            return BadRequest(ApiResponse<List<TicimaxProductStockResponse>>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _ticimaxService.GetStocksAsync(companyId, query, cancellationToken);
        if (result.Count == 0)
            return NotFound(ApiResponse<List<TicimaxProductStockResponse>>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<List<TicimaxProductStockResponse>>.Success(result));
    }

    /// <summary>
    /// Trendyol siparişlerini tarih aralığı, durum ve sayfalama ile listeler; orderNumber veya packageNumber verilirse tekil sorguya döner.
    /// </summary>
    [HttpPost("trendyol/orders")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetTrendyolOrdersAsync(
        [FromQuery] Guid companyId,
        [FromBody] TrendyolOrderQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("CompanyId zorunludur.", 400));

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate.Value > query.EndDate.Value)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("StartDate, EndDate değerinden büyük olamaz.", 400));

        var result = await _trendyolService.GetOrdersAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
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
    /// Trendyol ürün stok ve fiyat bilgisini barkod veya ürün kodu bazlı getirir.
    /// </summary>
    [HttpPost("trendyol/stocks")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetTrendyolStocksAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? barcode,
        [FromQuery] string? productCode,
        [FromQuery] int page = 0,
        [FromQuery] int size = 50,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(productCode))
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _trendyolService.GetProductsInventoryAndPriceAsync(
            companyId,
            new TrendyolProductInventoryQuery(barcode, productCode, page, size),
            cancellationToken);
        return Ok(ApiResponse<MarketplaceToolResult>.Success(result));
    }

    /// <summary>
    /// Trendyol ürün temel bilgisini barkod bazlı getirir.
    /// </summary>
    [HttpPost("trendyol/product-by-barcode")]
    public async Task<ActionResult<ApiResponse<MarketplaceToolResult>>> GetTrendyolProductByBarcodeAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string barcode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(barcode))
            return BadRequest(ApiResponse<MarketplaceToolResult>.Fail("Barcode zorunludur.", 400));

        var result = await _trendyolService.GetProductBaseByBarcodeAsync(companyId, barcode, cancellationToken);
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
    /// Hepsiburada OMS siparişlerini tarih aralığı ve offset/limit ile listeler.
    /// </summary>
    [HttpPost("hepsiburada/orders/list")]
    public async Task<ActionResult<ApiResponse<HepsiburadaOrderPageResponse?>>> GetHepsiburadaOrderListAsync(
        [FromQuery] Guid companyId,
        [FromBody] HepsiburadaOrderListQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsiburadaOrderPageResponse?>.Fail("CompanyId zorunludur.", 400));

        var result = await _hepsiburadaService.GetOrderListAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<HepsiburadaOrderPageResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada katalog ürünlerini barkod / satıcı SKU / Hepsiburada SKU filtresiyle listeler.
    /// </summary>
    [HttpPost("hepsiburada/products")]
    public async Task<ActionResult<ApiResponse<HepsiburadaCatalogProductResponse?>>> GetHepsiburadaProductsAsync(
        [FromQuery] Guid companyId,
        [FromBody] HepsiburadaProductQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsiburadaCatalogProductResponse?>.Fail("CompanyId zorunludur.", 400));

        var result = await _hepsiburadaService.GetProductsAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<HepsiburadaCatalogProductResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada listing'lerini (stok, fiyat, satış durumu) SKU listeleriyle getirir.
    /// </summary>
    [HttpPost("hepsiburada/listings")]
    public async Task<ActionResult<ApiResponse<HepsiburadaListingResponse?>>> GetHepsiburadaListingsAsync(
        [FromQuery] Guid companyId,
        [FromBody] HepsiburadaListingQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsiburadaListingResponse?>.Fail("CompanyId zorunludur.", 400));

        var result = await _hepsiburadaService.GetListingsAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<HepsiburadaListingResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada ürün stoğunu barkod veya ürün kodu (merchantSku / HB SKU) ile getirir.
    /// </summary>
    [HttpPost("hepsiburada/products/stock")]
    public async Task<ActionResult<ApiResponse<HepsiburadaProductStockResponse>>> GetHepsiburadaProductStockAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? barcode,
        [FromQuery] string? productCode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsiburadaProductStockResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(productCode))
            return BadRequest(ApiResponse<HepsiburadaProductStockResponse>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _hepsiburadaService.GetProductStockAsync(
            companyId,
            new HepsiburadaProductStockQuery(barcode, productCode),
            cancellationToken);

        if (result.Items.Count == 0)
            return NotFound(ApiResponse<HepsiburadaProductStockResponse>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<HepsiburadaProductStockResponse>.Success(result));
    }

    /// <summary>
    /// Hepsiburada'ya barkod veya merchantSku bazlı stok güncellemesi gönderir; dönen Id ile sonuç sorgulanır.
    /// </summary>
    [HttpPost("hepsiburada/products/stock-uploads")]
    public async Task<ActionResult<ApiResponse<HepsiburadaUploadResponse?>>> UpdateHepsiburadaStockAsync(
        [FromQuery] Guid companyId,
        [FromBody] HepsiburadaStockUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsiburadaUploadResponse?>.Fail("CompanyId zorunludur.", 400));

        var result = await _hepsiburadaService.UpdateStockAsync(companyId, request, cancellationToken);
        return Ok(ApiResponse<HepsiburadaUploadResponse?>.Success(result));
    }

    /// <summary>
    /// Hepsiburada stok güncellemesinin işlenme sonucunu getirir.
    /// </summary>
    [HttpPost("hepsiburada/products/stock-uploads/result")]
    public async Task<ActionResult<ApiResponse<HepsiburadaUploadResultResponse?>>> GetHepsiburadaStockUploadResultAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string uploadId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsiburadaUploadResultResponse?>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(uploadId))
            return BadRequest(ApiResponse<HepsiburadaUploadResultResponse?>.Fail("UploadId zorunludur.", 400));

        var result = await _hepsiburadaService.GetStockUploadResultAsync(companyId, uploadId, cancellationToken);
        return Ok(ApiResponse<HepsiburadaUploadResultResponse?>.Success(result));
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
    /// Boyner ürünlerini stok ve fiyat bilgileriyle filtre parametreleriyle listeler.
    /// </summary>
    [HttpPost("boyner/products")]
    public async Task<ActionResult<ApiResponse<BoynerProductResponse?>>> GetBoynerProductsAsync(
        [FromQuery] Guid companyId,
        [FromBody] BoynerProductQuery query,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<BoynerProductResponse?>.Fail("CompanyId zorunludur.", 400));

        var result = await _boynerService.GetProductsAsync(companyId, query, cancellationToken);
        return Ok(ApiResponse<BoynerProductResponse?>.Success(result));
    }

    /// <summary>
    /// Boyner ürün stoğunu barkod veya ürün kodu ile getirir.
    /// </summary>
    [HttpPost("boyner/products/stock")]
    public async Task<ActionResult<ApiResponse<BoynerProductStockResponse>>> GetBoynerProductStockAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string? barcode,
        [FromQuery] string? productCode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<BoynerProductStockResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(productCode))
            return BadRequest(ApiResponse<BoynerProductStockResponse>.Fail("Barcode veya ProductCode zorunludur.", 400));

        var result = await _boynerService.GetProductStockAsync(
            companyId,
            new BoynerProductStockQuery(barcode, productCode),
            cancellationToken);

        if (result.Items.Count == 0)
            return NotFound(ApiResponse<BoynerProductStockResponse>.Fail("Ürün bulunamadı.", 404));

        return Ok(ApiResponse<BoynerProductStockResponse>.Success(result));
    }

    /// <summary>
    /// Boyner'e barkod bazlı stok/fiyat güncellemesi gönderir; dönen batchRequestId ile sonuç sorgulanır.
    /// </summary>
    [HttpPost("boyner/products/price-and-inventory")]
    public async Task<ActionResult<ApiResponse<BoynerBatchRequestResponse?>>> UpdateBoynerPriceAndInventoryAsync(
        [FromQuery] Guid companyId,
        [FromBody] BoynerPriceAndInventoryRequest request,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<BoynerBatchRequestResponse?>.Fail("CompanyId zorunludur.", 400));

        var result = await _boynerService.UpdatePriceAndInventoryAsync(companyId, request, cancellationToken);
        return Ok(ApiResponse<BoynerBatchRequestResponse?>.Success(result));
    }

    /// <summary>
    /// Boyner stok/fiyat güncellemesinin batch sonucunu getirir.
    /// </summary>
    [HttpPost("boyner/products/batch-requests")]
    public async Task<ActionResult<ApiResponse<BoynerBatchRequestResultResponse?>>> GetBoynerBatchRequestResultAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string batchRequestId,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<BoynerBatchRequestResultResponse?>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(batchRequestId))
            return BadRequest(ApiResponse<BoynerBatchRequestResultResponse?>.Fail("BatchRequestId zorunludur.", 400));

        var result = await _boynerService.GetBatchRequestResultAsync(companyId, batchRequestId, cancellationToken);
        return Ok(ApiResponse<BoynerBatchRequestResultResponse?>.Success(result));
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
    public async Task<ActionResult<ApiResponse<HepsijetTrackingData>>> GetHepsijetTrackingAsync(
        [FromQuery] Guid companyId,
        [FromQuery] string barcode,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<HepsijetTrackingData>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(barcode))
            return BadRequest(ApiResponse<HepsijetTrackingData>.Fail("Barcode zorunludur.", 400));

        var result = await _hepsijetCargoService.GetTrackingAsync(companyId, new HepsijetTrackingQuery(barcode), cancellationToken);
        return Ok(ApiResponse<HepsijetTrackingData>.Success(result));
    }

    /// <summary>
    /// Nebim Integrator üzerinden tanımlı sorguyu (RunProc) parametreleriyle çalıştırır.
    /// </summary>
    [HttpPost("nebim/run-proc")]
    public async Task<ActionResult<ApiResponse<JsonElement>>> RunNebimProcAsync(
        [FromQuery] Guid companyId,
        [FromBody] NebimRunProcRequest request,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<JsonElement>.Fail("CompanyId zorunludur.", 400));

        var result = await _nebimIntegratorService.RunProcAsync(companyId, request, cancellationToken);
        return Ok(ApiResponse<JsonElement>.Success(ParseNebimResult(result)));
    }

    /// <summary>
    /// Nebim Integrator post komutuna JSON modeli gönderir (sipariş, fatura vb.).
    /// </summary>
    [HttpPost("nebim/post")]
    public async Task<ActionResult<ApiResponse<JsonElement>>> PostNebimAsync(
        [FromQuery] Guid companyId,
        [FromBody] NebimPostRequest request,
        CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<JsonElement>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(request.OperationName))
            return BadRequest(ApiResponse<JsonElement>.Fail("OperationName zorunludur.", 400));

        var result = await _nebimIntegratorService.PostAsync(companyId, request.Content.GetRawText(), request.OperationName, cancellationToken);
        return Ok(ApiResponse<JsonElement>.Success(ParseNebimResult(result)));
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