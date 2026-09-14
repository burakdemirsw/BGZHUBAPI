using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Nebim;
using Application.Services.Nebim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Nebim şema kataloğu (tablo/view + kolon metadata) senkronizasyon uç noktaları.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NebimSchemaController : ControllerBase
{
    /// <summary>
    /// Sync isteğinde Top belirtilmediğinde senkronize edilecek tablo sayısı.
    /// </summary>
    private const int DefaultSyncTop = 50;

    private readonly INebimSchemaSyncService _schemaSyncService;
    private readonly INebimSchemaSemanticService _semanticService;
    private readonly INebimSchemaCatalogService _catalogService;

    public NebimSchemaController(
        INebimSchemaSyncService schemaSyncService,
        INebimSchemaSemanticService semanticService,
        INebimSchemaCatalogService catalogService)
    {
        _schemaSyncService = schemaSyncService;
        _semanticService = semanticService;
        _catalogService = catalogService;
    }

    /// <summary>
    /// Şirket için varsayılan Nebim semantik kurallarını veritabanına yükler.
    /// Kurallar zaten varsa hiçbir kayıt eklenmez.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("semantic-rules/seed")]
    public async Task<ActionResult<ApiResponse<object>>> SeedSemanticRulesAsync(
        [FromBody] NebimSchemaSyncRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null || request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", StatusCodes.Status400BadRequest));

        var inserted = await _semanticService
            .SeedDefaultRulesAsync(request.CompanyId, cancellationToken)
            .ConfigureAwait(false);

        return Ok(ApiResponse<object>.Success(new { companyId = request.CompanyId, insertedRuleCount = inserted }));
    }

    /// <summary>
    /// MSG_ prosedürlerinde en çok kullanılan tabloları kolon ve Türkçe açıklamalarıyla birlikte senkronize eder.
    /// Kaç tablonun alınacağı <see cref="NebimSchemaSyncRequest.Top"/> ile belirlenir.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("sync")]
    public async Task<ActionResult<ApiResponse<NebimSchemaSyncResponse>>> SyncAsync(
        [FromBody] NebimSchemaSyncRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null || request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", StatusCodes.Status400BadRequest));

        var data = await _schemaSyncService
            .SyncMostUsedObjectsAsync(request.CompanyId, request.Top ?? DefaultSyncTop, cancellationToken)
            .ConfigureAwait(false);

        return Ok(ApiResponse<NebimSchemaSyncResponse>.Success(data));
    }

    /// <summary>
    /// Şema objelerini (tablo/view) sayfalı olarak listeler.
    /// </summary>
    [HttpPost("objects/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<NebimSchemaObjectResponse>>>> GetObjectsPagedAsync(
        [FromBody] PaginationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetObjectsPagedAsync(request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<PagedResult<NebimSchemaObjectResponse>>.Success(data));
    }

    [HttpGet("objects/{id:guid}")]
    public async Task<ActionResult<ApiResponse<NebimSchemaObjectResponse>>> GetObjectByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetObjectByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<NebimSchemaObjectResponse>.Success(data));
    }

    /// <summary>
    /// Objenin iş adı, açıklaması, önceliği ve AI erişim durumunu günceller.
    /// </summary>
    [HttpPost("objects/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateObjectAsync(
        Guid id,
        [FromBody] UpdateNebimSchemaObjectRequest request,
        CancellationToken cancellationToken)
    {
        await _catalogService.UpdateObjectAsync(id, request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.NoContent("Nebim şema objesi başarıyla güncellendi."));
    }

    /// <summary>
    /// Birden fazla objenin AI erişim durumunu tek istekte değiştirir.
    /// </summary>
    [HttpPost("objects/set-allowed")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateObjectsAllowedAsync(
        [FromBody] UpdateNebimSchemaObjectsAllowedRequest request,
        CancellationToken cancellationToken)
    {
        var affected = await _catalogService.UpdateObjectsAllowedAsync(request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.Success(new { affectedCount = affected }));
    }

    [HttpPost("objects/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteObjectAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _catalogService.DeleteObjectAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.NoContent("Nebim şema objesi başarıyla silindi."));
    }

    /// <summary>
    /// Nebim şema kategorilerini listeler.
    /// </summary>
    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<List<NebimSchemaCategoryResponse>>>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetCategoriesAsync(cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<List<NebimSchemaCategoryResponse>>.Success(data));
    }

    /// <summary>
    /// Id ile Nebim şema kategorisi getirir.
    /// </summary>
    [HttpGet("categories/{id:guid}")]
    public async Task<ActionResult<ApiResponse<NebimSchemaCategoryResponse>>> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetCategoryByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<NebimSchemaCategoryResponse>.Success(data));
    }

    /// <summary>
    /// Yeni Nebim şema kategorisi oluşturur.
    /// </summary>
    [HttpPost("categories")]
    public async Task<ActionResult<ApiResponse<NebimSchemaCategoryResponse>>> CreateCategoryAsync(
        [FromBody] CreateNebimSchemaCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.CreateCategoryAsync(request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<NebimSchemaCategoryResponse>.Created(data));
    }

    /// <summary>
    /// Nebim şema kategorisini günceller.
    /// </summary>
    [HttpPost("categories/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateCategoryAsync(
        Guid id,
        [FromBody] UpdateNebimSchemaCategoryRequest request,
        CancellationToken cancellationToken)
    {
        await _catalogService.UpdateCategoryAsync(id, request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.NoContent("Nebim şema kategorisi başarıyla güncellendi."));
    }

    /// <summary>
    /// Nebim şema kategorisini siler.
    /// </summary>
    [HttpPost("categories/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteCategoryAsync(Guid id, CancellationToken cancellationToken)
    {
        await _catalogService.DeleteCategoryAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.NoContent("Nebim şema kategorisi başarıyla silindi."));
    }

    /// <summary>
    /// Bir şema objesine bağlı kategorileri listeler.
    /// </summary>
    [HttpGet("objects/{schemaObjectId:guid}/categories")]
    public async Task<ActionResult<ApiResponse<List<NebimSchemaCategoryResponse>>>> GetObjectCategoriesAsync(
        Guid schemaObjectId,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetObjectCategoriesAsync(schemaObjectId, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<List<NebimSchemaCategoryResponse>>.Success(data));
    }

    /// <summary>
    /// Bir şema objesinin kategori eşlemelerini toplu olarak günceller.
    /// </summary>
    [HttpPost("objects/{schemaObjectId:guid}/categories")]
    public async Task<ActionResult<ApiResponse<object>>> SetObjectCategoriesAsync(
        Guid schemaObjectId,
        [FromBody] SetNebimSchemaObjectCategoriesRequest request,
        CancellationToken cancellationToken)
    {
        var affected = await _catalogService.SetObjectCategoriesAsync(schemaObjectId, request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.Success(new { categoryCount = affected }));
    }

    /// <summary>
    /// Bir objenin tüm kolonlarını sıra numarasına göre listeler.
    /// </summary>
    [HttpGet("columns/by-object/{schemaObjectId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NebimSchemaColumnResponse>>>> GetColumnsByObjectIdAsync(
        Guid schemaObjectId,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetColumnsByObjectIdAsync(schemaObjectId, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<List<NebimSchemaColumnResponse>>.Success(data));
    }

    [HttpPost("columns/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<NebimSchemaColumnResponse>>>> GetColumnsPagedAsync(
        [FromBody] PaginationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetColumnsPagedAsync(request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<PagedResult<NebimSchemaColumnResponse>>.Success(data));
    }

    [HttpGet("columns/{id:guid}")]
    public async Task<ActionResult<ApiResponse<NebimSchemaColumnResponse>>> GetColumnByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetColumnByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<NebimSchemaColumnResponse>.Success(data));
    }

    /// <summary>
    /// Kolonun iş adını, açıklamasını ve AI davranış bayraklarını (çekirdek kolon, filtrelenebilir vb.) günceller.
    /// </summary>
    [HttpPost("columns/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateColumnAsync(
        Guid id,
        [FromBody] UpdateNebimSchemaColumnRequest request,
        CancellationToken cancellationToken)
    {
        await _catalogService.UpdateColumnAsync(id, request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.NoContent("Nebim şema kolonu başarıyla güncellendi."));
    }

    [HttpPost("columns/set-allowed")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateColumnsAllowedAsync(
        [FromBody] UpdateNebimSchemaColumnsAllowedRequest request,
        CancellationToken cancellationToken)
    {
        var affected = await _catalogService.UpdateColumnsAllowedAsync(request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.Success(new { affectedCount = affected }));
    }

    [HttpPost("columns/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteColumnAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _catalogService.DeleteColumnAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.NoContent("Nebim şema kolonu başarıyla silindi."));
    }

    /// <summary>
    /// Bir objeden kurulabilecek JOIN ilişkilerini listeler.
    /// </summary>
    [HttpGet("relations/by-object/{sourceObjectId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NebimSchemaRelationResponse>>>> GetRelationsByObjectIdAsync(
        Guid sourceObjectId,
        CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetRelationsByObjectIdAsync(sourceObjectId, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<List<NebimSchemaRelationResponse>>.Success(data));
    }

    /// <summary>
    /// İlişkinin JOIN üretiminde kullanılabilirliğini değiştirir.
    /// </summary>
    [HttpPost("relations/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateRelationAsync(
        Guid id,
        [FromBody] UpdateNebimSchemaRelationRequest request,
        CancellationToken cancellationToken)
    {
        await _catalogService.UpdateRelationAsync(id, request, cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<object>.NoContent("Nebim şema ilişkisi başarıyla güncellendi."));
    }
}
