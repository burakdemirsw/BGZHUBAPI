using Application.DTOs.Customer;
using Application.DTOs.Common;
using Api.Common.Models;
using Api.Controllers.Webhook.DTOs.Auth;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;
    private readonly IAuthService _authService;

    public CustomersController(ICustomerService customerService, IAuthService authService)
    {
        _customerService = customerService;
        _authService = authService;
    }

    /// <summary>
    /// Müşterileri detaylı bilgileriyle sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<CustomerDetailResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _customerService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<CustomerDetailResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre müşteri getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _customerService.GetByIdAsync(id);
        return Ok(ApiResponse<CustomerResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait müşterileri getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<CustomerResponse>>>> GetByUserIdAsync(Guid userId)
    {
        var data = await _customerService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<CustomerResponse>>.Success(data));
    }

    /// <summary>
    /// Sosyal medya hesabına ait müşterileri getirir.
    /// </summary>
    [HttpGet("by-account/{accountId:guid}")]
    public async Task<ActionResult<ApiResponse<List<CustomerResponse>>>> GetBySocialMediaAccountIdAsync(Guid accountId)
    {
        var data = await _customerService.GetBySocialMediaAccountIdAsync(accountId);
        return Ok(ApiResponse<List<CustomerResponse>>.Success(data));
    }

    /// <summary>
    /// Şirkete ait müşterileri sayfalanmış ve filtrelenmiş olarak getirir.
    /// İlişkili User, SocialMediaAccount ve Company bilgileri dahildir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<PagedResult<CustomerDetailResponse>>>> GetByCompanyIdAsync(Guid companyId, [FromQuery] CustomerFilterRequest filter)
    {
        var data = await _customerService.GetByCompanyIdAsync(companyId, filter);
        return Ok(ApiResponse<PagedResult<CustomerDetailResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni müşteri oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<CustomerResponse>>> CreateAsync([FromBody] CreateCustomerRequest request)
    {
        var data = await _customerService.CreateAsync(request);
        var response = ApiResponse<CustomerResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Müşteriyi günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateCustomerRequest request)
    {
        await _customerService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Müşteri başarıyla güncellendi."));
    }

    /// <summary>
    /// Müşteriyi siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _customerService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Müşteri başarıyla silindi."));
    }

    /// <summary>
    /// Şirkete ait test müşterilerini getirir.
    /// </summary>
    [HttpGet("test-customers/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<CustomerDetailResponse>>>> GetTestCustomersByCompanyIdAsync(Guid companyId)
    {
        var data = await _customerService.GetTestCustomersByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<CustomerDetailResponse>>.Success(data));
    }

    /// <summary>
    /// Belirtilen şirket ve kullanıcı için test müşterisi oluşturur.
    /// </summary>
    [HttpPost("create-test-customer")]
    public async Task<ActionResult<ApiResponse<CreateTestCustomerResponse>>> CreateTestCustomerAsync(
        [FromBody] CreateTestCustomerRequest request)
    {
        var (customer, description) = await _authService.CreateTestCustomerForCompanyAsync(
            request.CompanyId, request.UserId);

        var data = new CreateTestCustomerResponse(
            customer.Id,
            customer.CompanyId,
            customer.UserId,
            customer.SocialMediaAccountId,
            customer.PlatformAccountId,
            customer.PlatformUsername,
            customer.PlatformName,
            description.FirstName,
            description.LastName,
            description.Description,
            description.TaxNumber,
            description.TaxOfficeCode,
            description.IsIndividualCustomer,
            description.IdentityNumber,
            customer.CreatedDate);

        return Ok(ApiResponse<CreateTestCustomerResponse>.Created(data));
    }
}
