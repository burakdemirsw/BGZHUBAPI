using Ai.Application.Services;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Application.Services;
using Extension.Application.DTOs.Company;
using Extension.Application.Services;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    [ApiController]
    [AiActionApp("Eklentiler")]
    [Route("api/[controller]")]
    [Authorize]
    public class CompanyExtensionsController : ControllerBase
    {
        private readonly ICompanyExtensionService _service;
        private readonly IExtensionFunctionToolService _functionToolService;
        private readonly ICompanyAccessService _companyAccess;
        private readonly IExtensionConnectionTestService _connectionTestService;
        private readonly IExtensionWebhookService _webhookService;

        public CompanyExtensionsController(
            ICompanyExtensionService service,
            IExtensionFunctionToolService functionToolService,
            ICompanyAccessService companyAccess,
            IExtensionConnectionTestService connectionTestService,
            IExtensionWebhookService webhookService)
        {
            _service = service;
            _functionToolService = functionToolService;
            _companyAccess = companyAccess;
            _connectionTestService = connectionTestService;
            _webhookService = webhookService;
        }

        private Guid CurrentUserId =>
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id
                : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

        // Şirket kayıtlarında pazaryeri API anahtarları var: yalnız o şirketin kullanıcısı ya da Sistem Yöneticisi erişir.
        // Kategori, tip, tanım, ayar alanı ve AI aracı bütün şirketlerde ortaktır: bunları değiştiren uçlar
        // [SystemAdminRequired]; okuma uçları oturumlu herkese açıktır.
        private Task EnsureCompanyAccessAsync(Guid companyId, CancellationToken cancellationToken) =>
            _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);

        /// <summary>Extension kategorilerini (pazaryeri, website, kargo ...) listeler.</summary>
        [HttpGet("categories")]
        public async Task<ActionResult<ApiResponse<List<ExtensionCategoryResponse>>>> GetCategories(CancellationToken cancellationToken)
        {
            var data = await _service.GetCategoriesAsync();
            return Ok(ApiResponse<List<ExtensionCategoryResponse>>.Success(data, data.Count));
        }

        /// <summary>Yeni extension kategorisi açar.</summary>
        [SystemAdminRequired]
        [HttpPost("categories")]
        public async Task<ActionResult<ApiResponse<ExtensionCategoryResponse>>> CreateCategory([FromBody] CreateExtensionCategoryRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateCategoryAsync(request);
            var response = ApiResponse<ExtensionCategoryResponse>.Created(data);
            return CreatedAtAction(nameof(GetCategories), routeValues: null, value: response);
        }

        /// <summary>Kategoriyi günceller (kod değiştirilmez; extension tanımları koda bağlıdır).</summary>
        [SystemAdminRequired]
        [HttpPost("categories/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateCategory(Guid id, [FromBody] UpdateExtensionCategoryRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateCategoryAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Extension kategorisi başarıyla güncellendi."));
        }

        /// <summary>Kategoriyi siler; bağlı extension tanımı varsa silinmez.</summary>
        [SystemAdminRequired]
        [HttpPost("categories/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteCategory(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteCategoryAsync(id);
            return Ok(ApiResponse<object>.NoContent("Extension kategorisi başarıyla silindi."));
        }

        /// <summary>Bağlantı tiplerini (API, Webhook, MCP ...) listeler, pasifler dahil.</summary>
        [HttpGet("types")]
        public async Task<ActionResult<ApiResponse<List<ExtensionTypeResponse>>>> GetTypes(CancellationToken cancellationToken)
        {
            var data = await _service.GetTypesAsync();
            return Ok(ApiResponse<List<ExtensionTypeResponse>>.Success(data, data.Count));
        }

        /// <summary>Yeni bağlantı tipi açar.</summary>
        [SystemAdminRequired]
        [HttpPost("types")]
        public async Task<ActionResult<ApiResponse<ExtensionTypeResponse>>> CreateType([FromBody] CreateExtensionTypeRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateTypeAsync(request);
            var response = ApiResponse<ExtensionTypeResponse>.Created(data);
            return CreatedAtAction(nameof(GetTypes), routeValues: null, value: response);
        }

        /// <summary>Tipi günceller (kod değiştirilmez; eklentiler tipe kod ile bağlıdır).</summary>
        [SystemAdminRequired]
        [HttpPost("types/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateType(Guid id, [FromBody] UpdateExtensionTypeRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateTypeAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Eklenti tipi başarıyla güncellendi."));
        }

        /// <summary>Tipi siler; bağlı eklenti varsa silinmez.</summary>
        [SystemAdminRequired]
        [HttpPost("types/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteType(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteTypeAsync(id);
            return Ok(ApiResponse<object>.NoContent("Eklenti tipi başarıyla silindi."));
        }

        /// <summary>Ayar alanı kategorilerini (Bağlantı Bilgileri, Otomasyon ...) listeler; tüm extension'lar için ortaktır.</summary>
        [HttpGet("setting-categories")]
        public async Task<ActionResult<ApiResponse<List<ExtensionSettingCategoryResponse>>>> GetSettingCategories(CancellationToken cancellationToken)
        {
            var data = await _service.GetSettingCategoriesAsync();
            return Ok(ApiResponse<List<ExtensionSettingCategoryResponse>>.Success(data, data.Count));
        }

        /// <summary>Yeni ayar alanı kategorisi açar.</summary>
        [SystemAdminRequired]
        [HttpPost("setting-categories")]
        public async Task<ActionResult<ApiResponse<ExtensionSettingCategoryResponse>>> CreateSettingCategory([FromBody] CreateExtensionSettingCategoryRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateSettingCategoryAsync(request);
            var response = ApiResponse<ExtensionSettingCategoryResponse>.Created(data);
            return CreatedAtAction(nameof(GetSettingCategories), routeValues: null, value: response);
        }

        /// <summary>Ayar kategorisini günceller (kod değiştirilmez; ayar alanları koda bağlıdır).</summary>
        [SystemAdminRequired]
        [HttpPost("setting-categories/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateSettingCategory(Guid id, [FromBody] UpdateExtensionSettingCategoryRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateSettingCategoryAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Ayar kategorisi başarıyla güncellendi."));
        }

        /// <summary>Ayar kategorisini siler; bağlı ayar alanı varsa silinmez.</summary>
        [SystemAdminRequired]
        [HttpPost("setting-categories/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteSettingCategory(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteSettingCategoryAsync(id);
            return Ok(ApiResponse<object>.NoContent("Ayar kategorisi başarıyla silindi."));
        }

        [HttpGet("definitions")]
        public async Task<ActionResult<ApiResponse<List<ExtensionDefinitionResponse>>>> GetDefinitions(CancellationToken cancellationToken)
        {
            var data = await _service.GetDefinitionsAsync();
            return Ok(ApiResponse<List<ExtensionDefinitionResponse>>.Success(data));
        }

        [SystemAdminRequired]
        [HttpPost("definitions")]
        public async Task<ActionResult<ApiResponse<ExtensionDefinitionResponse>>> CreateDefinition([FromBody] CreateExtensionDefinitionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateDefinitionAsync(request);
            var response = ApiResponse<ExtensionDefinitionResponse>.Created(data);
            return CreatedAtAction(nameof(GetDefinitions), routeValues: null, value: response);
        }

        [SystemAdminRequired]
        [HttpPost("definitions/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateDefinition(Guid id, [FromBody] UpdateExtensionDefinitionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateDefinitionAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Extension tanımı başarıyla güncellendi."));
        }

        [SystemAdminRequired]
        [HttpPost("definitions/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteDefinition(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteDefinitionAsync(id);
            return Ok(ApiResponse<object>.NoContent("Extension tanımı başarıyla silindi."));
        }

        [AiAction("extensions.list", AiAppActionKind.Read, "Şirketin eklentileri (ERP, web sitesi, pazaryeri, kargo, SMS…): açık mı, bağlantı testi geçti mi, veri çekilebiliyor mu.")]
        [HttpGet("by-company/{companyId:guid}")]
        public async Task<ActionResult<ApiResponse<List<CompanyExtensionResponse>>>> GetByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(companyId, cancellationToken);
            var data = await _service.GetCompanyExtensionsAsync(companyId);
            return Ok(ApiResponse<List<CompanyExtensionResponse>>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<CompanyExtensionResponse>>> Create([FromBody] CreateCompanyExtensionRequest request, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(request.CompanyId, cancellationToken);
            var data = await _service.CreateCompanyExtensionAsync(request);
            var response = ApiResponse<CompanyExtensionResponse>.Created(data);
            return CreatedAtAction(nameof(GetByCompanyId), new { companyId = data.CompanyId }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateCompanyExtensionRequest request, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(await _service.GetCompanyIdOfCompanyExtensionAsync(id), cancellationToken);
            await _service.UpdateCompanyExtensionAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket extension kaydı başarıyla güncellendi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(await _service.GetCompanyIdOfCompanyExtensionAsync(id), cancellationToken);
            await _service.DeleteCompanyExtensionAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket extension kaydı başarıyla silindi."));
        }

        /// <summary>
        /// Şirketin kayıtlı bağlantı bilgileriyle sağlayıcıya (ERP, web sitesi, pazaryeri) küçük bir okuma isteği atar ve
        /// sonucu kayda yazar. Testi geçmeyen eklentiden veri çekilmez. Bağlanılamaması da 200 döner (IsPassed false).
        /// </summary>
        [AiAction("extensions.test_connection", AiAppActionKind.Change, "Eklentinin bağlantısını kayıtlı bilgilerle dener; sonuç kayda yazılır, testi geçmeyen eklentiden veri çekilmez.", Guidance = "extensionId, extensions.list sonucundaki extensionId alanıdır (kaydın id’si değil).")]
        [HttpPost("connection-test")]
        public async Task<ActionResult<ApiResponse<CompanyExtensionConnectionTestResponse>>> TestConnection([FromBody] TestCompanyExtensionConnectionRequest request, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(request.CompanyId, cancellationToken);
            var data = await _connectionTestService.TestAsync(request.CompanyId, request.ExtensionId, cancellationToken);
            return Ok(ApiResponse<CompanyExtensionConnectionTestResponse>.Success(data));
        }

        [HttpGet("settings/{companyId:guid}/{extensionId:guid}")]
        public async Task<ActionResult<ApiResponse<List<CompanyExtensionSettingResponse>>>> GetSettings(Guid companyId, Guid extensionId, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(companyId, cancellationToken);
            var data = await _service.GetSettingsAsync(companyId, extensionId);
            return Ok(ApiResponse<List<CompanyExtensionSettingResponse>>.Success(data));
        }

        [HttpPost("settings")]
        public async Task<ActionResult<ApiResponse<CompanyExtensionSettingResponse>>> CreateSetting([FromBody] CreateCompanyExtensionSettingRequest request, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(request.CompanyId, cancellationToken);
            var data = await _service.CreateSettingAsync(request);
            var response = ApiResponse<CompanyExtensionSettingResponse>.Created(data);
            return CreatedAtAction(nameof(GetSettings), new { companyId = data.CompanyId, extensionId = data.ExtensionId }, response);
        }

        [HttpPost("settings/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateSetting(Guid id, [FromBody] UpdateCompanyExtensionSettingRequest request, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(await _service.GetCompanyIdOfSettingAsync(id), cancellationToken);
            await _service.UpdateSettingAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket extension ayarı başarıyla güncellendi."));
        }

        [HttpPost("settings/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteSetting(Guid id, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(await _service.GetCompanyIdOfSettingAsync(id), cancellationToken);
            await _service.DeleteSettingAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket extension ayarı başarıyla silindi."));
        }

        /// <summary>
        /// Şirket bağlantısının bildirim (webhook) bilgisi: anahtar, kullanıcı adı, son bildirim. Bildirim gönderemeyen
        /// eklentide <c>isSupported</c> false döner. Şirket erişimi serviste doğrulanır.
        /// </summary>
        [HttpGet("{id:guid}/webhook")]
        public async Task<ActionResult<ApiResponse<ExtensionWebhookInfoResponse>>> GetWebhook(Guid id, CancellationToken cancellationToken)
        {
            var data = await _webhookService.GetInfoAsync(CurrentUserId, id, cancellationToken);
            return Ok(ApiResponse<ExtensionWebhookInfoResponse>.Success(data));
        }

        /// <summary>
        /// Bildirim anahtarını ve kullanıcı adını (yoksa) oluşturur, yeni şifre verir; eski şifre geçersiz olur. Şifre
        /// yalnız bu yanıtta döner.
        /// </summary>
        [HttpPost("{id:guid}/webhook/generate")]
        public async Task<ActionResult<ApiResponse<ExtensionWebhookCredentialsResponse>>> GenerateWebhook(Guid id, CancellationToken cancellationToken)
        {
            var data = await _webhookService.GenerateCredentialsAsync(CurrentUserId, id, cancellationToken);
            return Ok(ApiResponse<ExtensionWebhookCredentialsResponse>.Success(data));
        }

        [HttpGet("definitions/{extensionId}/setting-keys")]
        public async Task<ActionResult<ApiResponse<List<ExtensionSettingDefinitionResponse>>>> GetSettingDefinitions(string extensionId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(extensionId, out var parsedExtensionId))
                return BadRequest(ApiResponse<object>.Fail("Geçersiz extension id.", 400));

            var data = await _service.GetSettingDefinitionsAsync(parsedExtensionId);
            return Ok(ApiResponse<List<ExtensionSettingDefinitionResponse>>.Success(data));
        }

        [SystemAdminRequired]
        [HttpPost("definitions/setting-keys")]
        public async Task<ActionResult<ApiResponse<ExtensionSettingDefinitionResponse>>> CreateSettingDefinition([FromBody] CreateExtensionSettingDefinitionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateSettingDefinitionAsync(request);
            var response = ApiResponse<ExtensionSettingDefinitionResponse>.Created(data);
            return CreatedAtAction(nameof(GetSettingDefinitions), new { extensionId = data.ExtensionId }, response);
        }

        [SystemAdminRequired]
        [HttpPost("definitions/setting-keys/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateSettingDefinition(Guid id, [FromBody] UpdateExtensionSettingDefinitionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateSettingDefinitionAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Extension ayar alanı başarıyla güncellendi."));
        }

        [SystemAdminRequired]
        [HttpPost("definitions/setting-keys/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteSettingDefinition(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteSettingDefinitionAsync(id);
            return Ok(ApiResponse<object>.NoContent("Extension ayar alanı başarıyla silindi."));
        }

        // ══════════════════════════════════════════════════════════════
        // Extension Function Tools
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// Extension function tool tanımlarını sayfalı listeler. CompanyId verilirse global + şirkete özel kayıtlar döner.
        /// </summary>
        [HttpPost("definitions/function-tools/paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<ExtensionFunctionToolResponse>>>> GetFunctionToolsPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _functionToolService.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<ExtensionFunctionToolResponse>>.Success(data));
        }

        /// <summary>
        /// Tüm function tool tanımlarını (global ve şirkete özel) sayfalamadan listeler.
        /// </summary>
        [HttpGet("definitions/function-tools")]
        public async Task<ActionResult<ApiResponse<List<ExtensionFunctionToolResponse>>>> GetAllFunctionTools(CancellationToken cancellationToken)
        {
            var data = await _functionToolService.GetAllAsync();
            return Ok(ApiResponse<List<ExtensionFunctionToolResponse>>.Success(data));
        }

        /// <summary>
        /// Bir extension'a bağlı function tool tanımlarını listeler.
        /// </summary>
        [HttpGet("definitions/{extensionId:guid}/function-tools")]
        public async Task<ActionResult<ApiResponse<List<ExtensionFunctionToolResponse>>>> GetFunctionToolsByExtensionId(Guid extensionId, CancellationToken cancellationToken)
        {
            var data = await _functionToolService.GetByExtensionIdAsync(extensionId);
            return Ok(ApiResponse<List<ExtensionFunctionToolResponse>>.Success(data));
        }

        /// <summary>
        /// Şirket için geçerli (global + şirkete özel) function tool tanımlarını listeler.
        /// </summary>
        [HttpGet("definitions/function-tools/by-company/{companyId:guid}")]
        public async Task<ActionResult<ApiResponse<List<ExtensionFunctionToolResponse>>>> GetFunctionToolsByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            await EnsureCompanyAccessAsync(companyId, cancellationToken);
            var data = await _functionToolService.GetByCompanyIdAsync(companyId);
            return Ok(ApiResponse<List<ExtensionFunctionToolResponse>>.Success(data));
        }

        /// <summary>
        /// Function tool tanımını id ile getirir.
        /// </summary>
        [HttpGet("definitions/function-tools/{id:guid}")]
        public async Task<ActionResult<ApiResponse<ExtensionFunctionToolResponse>>> GetFunctionToolById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _functionToolService.GetByIdAsync(id);
            return Ok(ApiResponse<ExtensionFunctionToolResponse>.Success(data));
        }

        /// <summary>
        /// Yeni function tool tanımı oluşturur.
        /// </summary>
        [SystemAdminRequired]
        [HttpPost("definitions/function-tools")]
        public async Task<ActionResult<ApiResponse<ExtensionFunctionToolResponse>>> CreateFunctionTool([FromBody] CreateExtensionFunctionToolRequest request, CancellationToken cancellationToken)
        {
            var data = await _functionToolService.CreateAsync(request);
            var response = ApiResponse<ExtensionFunctionToolResponse>.Created(data);
            return CreatedAtAction(nameof(GetFunctionToolById), new { id = data.Id }, response);
        }

        /// <summary>
        /// Function tool tanımını günceller.
        /// </summary>
        [SystemAdminRequired]
        [HttpPost("definitions/function-tools/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateFunctionTool(Guid id, [FromBody] UpdateExtensionFunctionToolRequest request, CancellationToken cancellationToken)
        {
            await _functionToolService.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Extension function tool tanımı başarıyla güncellendi."));
        }

        /// <summary>
        /// Kod içindeki hardcoded function tool tanımlarını ExtensionFunctionTools tablosuna aktarır (upsert).
        /// extensionId verilirse yalnızca o extension senkronize edilir.
        /// </summary>
        [SystemAdminRequired]
        [HttpPost("definitions/function-tools/sync-from-code")]
        public async Task<ActionResult<ApiResponse<ExtensionFunctionToolSyncResponse>>> SyncFunctionToolsFromCode([FromQuery] Guid? extensionId, CancellationToken cancellationToken)
        {
            var data = await _functionToolService.SyncFromCodeAsync(extensionId);
            return Ok(ApiResponse<ExtensionFunctionToolSyncResponse>.Success(data));
        }

        /// <summary>
        /// Function tool tanımını siler.
        /// </summary>
        [SystemAdminRequired]
        [HttpPost("definitions/function-tools/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteFunctionTool(Guid id, CancellationToken cancellationToken)
        {
            await _functionToolService.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Extension function tool tanımı başarıyla silindi."));
        }
    }
}
