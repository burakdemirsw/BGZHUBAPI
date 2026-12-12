using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Application.DTOs.RoleUser;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    /// <summary>
    /// Şirketler. Liste, kullanıcı sayıları, ekleme, silme ve vergi numarasıyla arama yalnız Sistem Yöneticisi'ne açıktır;
    /// şirket kaydını görme / güncelleme kendi şirketine ya da Sistem Yöneticisi'ne (<see cref="ICompanyAccessService"/>).
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CompaniesController : ControllerBase
    {
        private readonly ICompanyService _service;
        private readonly ICompanyAccessService _companyAccess;
        private readonly IRoleUserService _roleUserService;

        public CompaniesController(ICompanyService service, ICompanyAccessService companyAccess, IRoleUserService roleUserService)
        {
            _service = service;
            _companyAccess = companyAccess;
            _roleUserService = roleUserService;
        }

        private Guid CurrentUserId =>
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id
                : throw AppErrors.InvalidCredentials;

        /// <summary>
        /// Oturumdaki kullanıcı bütün şirketleri yönetebilir mi (Sistem Yöneticisi): şirket detayında başka şirketin
        /// kullanıcısını ekleme / silme ve şifre sıfırlama düğmeleri buna göre görünür; yetkiyi yine uçlar verir.
        /// </summary>
        [HttpPost("access")]
        public async Task<ActionResult<ApiResponse<CompanyAccessResponse>>> GetAccess(CancellationToken cancellationToken)
        {
            bool canManageAll = await _roleUserService.IsInRoleAsync(CurrentUserId, RoleNames.SystemAdmin, cancellationToken);
            return Ok(ApiResponse<CompanyAccessResponse>.Success(new CompanyAccessResponse(canManageAll)));
        }

        [HttpPost("paged")]
        [SystemAdminRequired]
        public async Task<ActionResult<ApiResponse<PagedResult<CompanyResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<CompanyResponse>>.Success(data));
        }

        /// <summary>Şirketler listesindeki kullanıcı sayıları (toplam ve aktif).</summary>
        [HttpGet("user-counts")]
        [SystemAdminRequired]
        public async Task<ActionResult<ApiResponse<List<CompanyUserCountResponse>>>> GetUserCounts(CancellationToken cancellationToken)
        {
            var data = await _service.GetUserCountsAsync();
            return Ok(ApiResponse<List<CompanyUserCountResponse>>.Success(data, data.Count));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<CompanyResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, id, cancellationToken);
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<CompanyResponse>.Success(data));
        }

        [HttpGet("tax/{taxNumber}")]
        [SystemAdminRequired]
        public async Task<ActionResult<ApiResponse<CompanyResponse>>> GetByTaxNumber(string taxNumber, CancellationToken cancellationToken)
        {
            var data = await _service.GetByTaxNumberAsync(taxNumber);
            return Ok(ApiResponse<CompanyResponse>.Success(data));
        }

        [HttpPost]
        [SystemAdminRequired]
        public async Task<ActionResult<ApiResponse<CompanyResponse>>> Create([FromBody] CreateCompanyRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<CompanyResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateCompanyRequest request, CancellationToken cancellationToken)
        {
            await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, id, cancellationToken);
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket başarıyla güncellendi."));
        }

        [HttpPost("delete/{id:guid}")]
        [SystemAdminRequired]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket başarıyla silindi."));
        }
    }
}
