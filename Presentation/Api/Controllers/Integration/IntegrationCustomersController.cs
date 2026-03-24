using Application.DTOs.IntegrationCustomer;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class IntegrationCustomersController : ControllerBase
{
    private readonly IIntegrationCustomerService _service;

    public IntegrationCustomersController(IIntegrationCustomerService service)
    {
        _service = service;
    }

    /// <summary>
    /// Tüm entegrasyon müşteri ilişkilerini sayfalı olarak listeler.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<IntegrationCustomerResponse>>>> GetAllAsync(
        [FromQuery] IntegrationCustomerFilterRequest filter)
    {
        if (filter.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("companyId is required.", 400));

        // Ensure the filter uses the provided companyId (companyId is mandatory)
        filter ??= new IntegrationCustomerFilterRequest();


        var data = await _service.GetAllAsync(filter);
        return Ok(ApiResponse<PagedResult<IntegrationCustomerResponse>>.Success(data));
    }

    /// <summary>
    /// ID ile entegrasyon müşteri ilişkisi getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<IntegrationCustomerResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<IntegrationCustomerResponse>.Success(data));
    }

    /// <summary>
    /// Entegrasyon kullanıcısına göre müşteri ilişkilerini listeler.
    /// </summary>
    [HttpGet("by-integration-user/{integrationUserId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationCustomerResponse>>>> GetByIntegrationUserIdAsync(Guid integrationUserId)
    {
        var data = await _service.GetByIntegrationUserIdAsync(integrationUserId);
        return Ok(ApiResponse<List<IntegrationCustomerResponse>>.Success(data));
    }

    /// <summary>
    /// Müşteriye göre entegrasyon ilişkilerini listeler.
    /// </summary>
    [HttpGet("by-customer/{customerId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationCustomerResponse>>>> GetByCustomerIdAsync(Guid customerId)
    {
        var data = await _service.GetByCustomerIdAsync(customerId);
        return Ok(ApiResponse<List<IntegrationCustomerResponse>>.Success(data));
    }

    /// <summary>
    /// Şirkete göre entegrasyon müşteri ilişkilerini listeler.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationCustomerResponse>>>> GetByCompanyIdAsync(Guid companyId)
    {
        var data = await _service.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<IntegrationCustomerResponse>>.Success(data));
    }

    /// <summary>
    /// Entegrasyon kullanıcısı ve müşteri ID'sine göre ilişkiyi getirir.
    /// </summary>
    [HttpGet("by-integration-user-and-customer")]
    public async Task<ActionResult<ApiResponse<IntegrationCustomerResponse>>> GetByIntegrationUserAndCustomerAsync(
        [FromQuery] Guid integrationUserId,
        [FromQuery] Guid customerId)
    {
        var data = await _service.GetByIntegrationUserAndCustomerAsync(integrationUserId, customerId);
        if (data is null)
            return Ok(ApiResponse<IntegrationCustomerResponse?>.Success(null));

        return Ok(ApiResponse<IntegrationCustomerResponse>.Success(data));
    }

    /// <summary>
    /// Yeni entegrasyon müşteri ilişkisi oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<IntegrationCustomerResponse>>> CreateAsync([FromBody] CreateIntegrationCustomerRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<IntegrationCustomerResponse>.Created(data));
    }

    /// <summary>
    /// Toplu entegrasyon müşteri ilişkisi oluşturur.
    /// </summary>
    [HttpPost("bulk")]
    public async Task<ActionResult<ApiResponse<List<IntegrationCustomerResponse>>>> BulkCreateAsync([FromBody] BulkCreateIntegrationCustomerRequest request)
    {
        var data = await _service.BulkCreateAsync(request);
        return Ok(ApiResponse<List<IntegrationCustomerResponse>>.Created(data));
    }

    /// <summary>
    /// Entegrasyon müşteri ilişkisini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateIntegrationCustomerRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("İlişki başarıyla güncellendi."));
    }

    /// <summary>
    /// Entegrasyon müşteri ilişkisini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("İlişki başarıyla silindi."));
    }

    /// <summary>
    /// Entegrasyon kullanıcısı ve müşteri ID'sine göre ilişkiyi siler.
    /// </summary>
    [HttpPost("delete-by-integration-user-and-customer")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteByIntegrationUserAndCustomerAsync(
        [FromQuery] Guid integrationUserId,
        [FromQuery] Guid customerId)
    {
        await _service.DeleteByIntegrationUserAndCustomerAsync(integrationUserId, customerId);
        return Ok(ApiResponse<object>.NoContent("İlişki başarıyla silindi."));
    }
}
