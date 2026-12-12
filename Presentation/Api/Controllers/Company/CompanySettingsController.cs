using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Company;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    /// <summary>
    /// Şirket ayarları: kategoriler (<c>categories*</c>), ayar tanımları (<c>definitions*</c>) ve şirket değerleri
    /// (<c>by-company/{companyId}</c>). Şirket değerleri yalnız kendi şirketine ya da Sistem Yöneticisi'ne açıktır
    /// (<see cref="ICompanyAccessService"/>).
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CompanySettingsController : ControllerBase
    {
        private readonly ICompanySettingService _service;
        private readonly ICompanyAccessService _companyAccess;

        public CompanySettingsController(ICompanySettingService service, ICompanyAccessService companyAccess)
        {
            _service = service;
            _companyAccess = companyAccess;
        }

        private Guid CurrentUserId =>
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id
                : throw AppErrors.InvalidCredentials;

        // ══════════════════════════════════════════════════════════════════════════════
        // KATEGORİLER
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Tüm ayar kategorilerini döner.</summary>
        [HttpGet("categories")]
        public async Task<ActionResult<ApiResponse<List<CompanySettingCategoryResponse>>>> GetCategories(CancellationToken cancellationToken)
        {
            var data = await _service.GetCategoriesAsync();
            return Ok(ApiResponse<List<CompanySettingCategoryResponse>>.Success(data, data.Count));
        }

        /// <summary>Ayar kategorisi açar.</summary>
        [HttpPost("categories")]
        public async Task<ActionResult<ApiResponse<CompanySettingCategoryResponse>>> CreateCategory([FromBody] CreateCompanySettingCategoryRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateCategoryAsync(request);
            var response = ApiResponse<CompanySettingCategoryResponse>.Created(data);
            return CreatedAtAction(nameof(GetCategories), routeValues: null, value: response);
        }

        /// <summary>Ayar kategorisini günceller (kod değişmez).</summary>
        [HttpPost("categories/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateCategory(Guid id, [FromBody] UpdateCompanySettingCategoryRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateCategoryAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket ayar kategorisi başarıyla güncellendi."));
        }

        /// <summary>Ayar kategorisini siler (bağlı tanımı yoksa).</summary>
        [HttpPost("categories/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteCategory(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteCategoryAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket ayar kategorisi başarıyla silindi."));
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TANIMLAR
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Ayar tanımlarını döner; <paramref name="categoryCode"/> verilirse yalnızca o kategori.</summary>
        [HttpGet("definitions")]
        public async Task<ActionResult<ApiResponse<List<CompanySettingDefinitionResponse>>>> GetDefinitions([FromQuery] string? categoryCode, CancellationToken cancellationToken)
        {
            var data = await _service.GetDefinitionsAsync(categoryCode);
            return Ok(ApiResponse<List<CompanySettingDefinitionResponse>>.Success(data, data.Count));
        }

        /// <summary>Anahtarla tek ayar tanımı döner.</summary>
        [HttpGet("definitions/{key}")]
        public async Task<ActionResult<ApiResponse<CompanySettingDefinitionResponse>>> GetDefinition(string key, CancellationToken cancellationToken)
        {
            var data = await _service.GetDefinitionAsync(key);
            return Ok(ApiResponse<CompanySettingDefinitionResponse>.Success(data));
        }

        /// <summary>Ayar tanımı açar.</summary>
        [HttpPost("definitions")]
        public async Task<ActionResult<ApiResponse<CompanySettingDefinitionResponse>>> CreateDefinition([FromBody] CreateCompanySettingDefinitionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateDefinitionAsync(request);
            var response = ApiResponse<CompanySettingDefinitionResponse>.Created(data);
            return CreatedAtAction(nameof(GetDefinition), new { key = data.Key }, response);
        }

        /// <summary>Ayar tanımını günceller (anahtar ve veri tipi değişmez).</summary>
        [HttpPost("definitions/update/{key}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateDefinition(string key, [FromBody] UpdateCompanySettingDefinitionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateDefinitionAsync(key, request);
            return Ok(ApiResponse<object>.NoContent("Şirket ayar tanımı başarıyla güncellendi."));
        }

        /// <summary>Ayar tanımını ve şirketlerin bu tanıma verdiği değerleri siler.</summary>
        [HttpPost("definitions/delete/{key}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteDefinition(string key, CancellationToken cancellationToken)
        {
            await _service.DeleteDefinitionAsync(key);
            return Ok(ApiResponse<object>.NoContent("Şirket ayar tanımı başarıyla silindi."));
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // ŞİRKET DEĞERLERİ
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Şirketin ayar ekranı: kategori bazında ayarlar, şirket değeri ve geçerli değerle.</summary>
        [HttpGet("by-company/{companyId:guid}")]
        public async Task<ActionResult<ApiResponse<CompanySettingsResponse>>> GetByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);
            var data = await _service.GetByCompanyIdAsync(companyId);
            return Ok(ApiResponse<CompanySettingsResponse>.Success(data));
        }

        /// <summary>Şirket değerlerini yazar; boş değer varsayılana döndürür.</summary>
        [HttpPost("by-company/{companyId:guid}")]
        public async Task<ActionResult<ApiResponse<CompanySettingsResponse>>> UpdateByCompanyId(Guid companyId, [FromBody] UpdateCompanySettingsRequest request, CancellationToken cancellationToken)
        {
            await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);
            var data = await _service.UpdateByCompanyIdAsync(companyId, request);
            return Ok(ApiResponse<CompanySettingsResponse>.Success(data));
        }
    }
}
