using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.Company;
using Extension.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    /// <summary>
    /// AI Sohbet'in "Neler yapabilirim?" listesi: eklenti başına özet, not ve özellikler (örnek soruyla). Bütün şirketlerde
    /// ortaktır. Liste oturumlu herkese açık (sohbet ekranı okur); ekleme, değiştirme ve silme yalnız Sistem Yöneticisi.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [ApiController]
    [Route("api/[controller]")]
    public class ExtensionChatFeaturesController : ControllerBase
    {
        private readonly IExtensionChatFeatureService _featureService;

        public ExtensionChatFeaturesController(IExtensionChatFeatureService featureService)
        {
            _featureService = featureService;
        }

        /// <summary>Bütün eklentiler ve özellikleri (pasif özellikler dahil, sıralı).</summary>
        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<ExtensionChatCapabilitiesResponse>>>> GetAllAsync(CancellationToken cancellationToken)
        {
            var data = await _featureService.GetAllAsync(cancellationToken);
            return Ok(ApiResponse<List<ExtensionChatCapabilitiesResponse>>.Success(data));
        }

        /// <summary>Özellik ekler; sıra boşsa eklentinin özelliklerinin sonuna eklenir.</summary>
        [SystemAdminRequired]
        [HttpPost("create")]
        public async Task<ActionResult<ApiResponse<ExtensionChatFeatureResponse>>> CreateAsync([FromBody] CreateExtensionChatFeatureRequest request, CancellationToken cancellationToken)
        {
            var data = await _featureService.CreateAsync(request, cancellationToken);
            return Ok(ApiResponse<ExtensionChatFeatureResponse>.Success(data));
        }

        /// <summary>Özelliği günceller.</summary>
        [SystemAdminRequired]
        [HttpPost("update")]
        public async Task<ActionResult<ApiResponse<ExtensionChatFeatureResponse>>> UpdateAsync([FromBody] UpdateExtensionChatFeatureRequest request, CancellationToken cancellationToken)
        {
            var data = await _featureService.UpdateAsync(request, cancellationToken);
            return Ok(ApiResponse<ExtensionChatFeatureResponse>.Success(data));
        }

        /// <summary>Özelliği siler.</summary>
        [SystemAdminRequired]
        [HttpPost("delete")]
        public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync([FromBody] ExtensionChatFeatureIdRequest request, CancellationToken cancellationToken)
        {
            await _featureService.DeleteAsync(request, cancellationToken);
            return Ok(ApiResponse<bool>.Success(true));
        }

        /// <summary>Eklentinin sohbet ekranındaki özetini ve notunu yazar; boş değer alanı temizler.</summary>
        [SystemAdminRequired]
        [HttpPost("summary")]
        public async Task<ActionResult<ApiResponse<ExtensionChatCapabilitiesResponse>>> UpdateSummaryAsync([FromBody] UpdateExtensionChatSummaryRequest request, CancellationToken cancellationToken)
        {
            var data = await _featureService.UpdateSummaryAsync(request, cancellationToken);
            return Ok(ApiResponse<ExtensionChatCapabilitiesResponse>.Success(data));
        }
    }
}
