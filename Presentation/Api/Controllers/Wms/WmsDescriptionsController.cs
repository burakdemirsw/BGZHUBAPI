using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;

namespace Api.Controllers.Wms;

/// <summary>
/// Tanım adlarının dilleri (Nebim cdDataLanguage). Tanım ekranları (renk, ülke, depo, ofis ...) adı bu dillerle sorar; ad ana kaydın
/// ucuyla (Descriptions alanı) yazılır.
/// </summary>
[Route("api/wms/descriptions")]
public class WmsDescriptionsController(IWmsDescriptionService descriptions) : WmsControllerBase
{
    /// <summary>Ad yazılabilen diller (aktif olanlar), zorunlu dil (TR) başta; adları Türkçe.</summary>
    [HttpGet("languages")]
    public async Task<ActionResult<ApiResponse<List<WmsLanguageOption>>>> GetLanguagesAsync(CancellationToken cancellationToken)
    {
        var data = await descriptions.GetLanguagesAsync(cancellationToken);
        return Ok(ApiResponse<List<WmsLanguageOption>>.Success(data, data.Count));
    }
}
