using Application.DTOs.RequestCategory;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class RequestCategoriesController : ControllerBase
{
    private readonly IRequestCategoryService _requestCategoryService;

    public RequestCategoriesController(IRequestCategoryService requestCategoryService)
    {
        _requestCategoryService = requestCategoryService;
    }

    /// <summary>
    /// Talep kategorilerini sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<RequestCategoryResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _requestCategoryService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<RequestCategoryResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre talep kategorisi getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<RequestCategoryResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _requestCategoryService.GetByIdAsync(id);
        return Ok(ApiResponse<RequestCategoryResponse>.Success(data));
    }

    /// <summary>
    /// Yeni talep kategorisi oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<RequestCategoryResponse>>> CreateAsync([FromBody] CreateRequestCategoryRequest request)
    {
        var data = await _requestCategoryService.CreateAsync(request);
        var response = ApiResponse<RequestCategoryResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut talep kategorisini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateRequestCategoryRequest request)
    {
        await _requestCategoryService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Talep kategorisi başarıyla güncellendi."));
    }

    /// <summary>
    /// Talep kategorisini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _requestCategoryService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Talep kategorisi başarıyla silindi."));
    }
}
