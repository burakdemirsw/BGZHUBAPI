using Application.DTOs.Common;
using Application.DTOs.Product;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    /// <summary>
    /// Ürünleri sayfalı olarak listeler.
    /// </summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PagedResult<ProductResponse>>>> GetAllAsync([FromBody] ProductFilterRequest filter)
    {
        var data = await _productService.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<ProductResponse>>.Success(data));
    }

    /// <summary>
    /// ID ile ürün getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ProductResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _productService.GetByIdAsync(id);
        return Ok(ApiResponse<ProductResponse>.Success(data));
    }

    /// <summary>
    /// Ürün kodu ile ürün getirir.
    /// </summary>
    [HttpGet("by-code/{productCode}")]
    public async Task<ActionResult<ApiResponse<ProductResponse>>> GetByProductCodeAsync(string productCode)
    {
        var data = await _productService.GetByProductCodeAsync(productCode);
        return Ok(ApiResponse<ProductResponse>.Success(data));
    }

    /// <summary>
    /// Entegrasyon kullanıcısına göre ürünleri listeler.
    /// </summary>
    [HttpGet("by-integration-user/{integrationUserId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ProductResponse>>>> GetByIntegrationUserIdAsync(Guid integrationUserId)
    {
        var data = await _productService.GetByIntegrationUserIdAsync(integrationUserId);
        return Ok(ApiResponse<List<ProductResponse>>.Success(data));
    }

    /// <summary>
    /// Şirkete göre ürünleri sayfalı olarak listeler.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<PagedResult<ProductResponse>>>> GetByCompanyIdAsync(Guid companyId, [FromBody] ProductFilterRequest filter)
    {
        var data = await _productService.GetByCompanyIdAsync(companyId, filter);
        return Ok(ApiResponse<PagedResult<ProductResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni ürün oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ProductResponse>>> CreateAsync([FromBody] CreateProductRequest request)
    {
        var data = await _productService.CreateAsync(request);
        return Ok(ApiResponse<ProductResponse>.Created(data));
    }

    /// <summary>
    /// Ürünü günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateProductRequest request)
    {
        await _productService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Ürün başarıyla güncellendi."));
    }

    /// <summary>
    /// Ürünü siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _productService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Ürün başarıyla silindi."));
    }
}
