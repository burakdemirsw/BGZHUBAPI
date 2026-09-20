using Ai.Application.DTOs.Ai;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NvidiaController : ControllerBase
{
    private readonly INvidiaService _nvidiaService;

    public NvidiaController(INvidiaService nvidiaService)
    {
        _nvidiaService = nvidiaService;
    }

    /// <summary>
    /// NVIDIA NIM'e chat completion isteği gönderir. aiProviderId verilmezse ilk aktif NVIDIA sağlayıcısı kullanılır;
    /// model, sağlayıcının AiModels kayıtlarında tanımlı olmalıdır (boşsa en yüksek öncelikli model).
    /// </summary>
    [HttpPost("chat/completions")]
    public async Task<ActionResult<ApiResponse<NvidiaChatCompletionResponse>>> CreateChatCompletionAsync([FromBody] NvidiaChatCompletionRequest request, [FromQuery] Guid? aiProviderId, CancellationToken cancellationToken)
    {
        if (request.Messages is null or { Count: 0 })
            return BadRequest(ApiResponse<NvidiaChatCompletionResponse>.Fail("Messages zorunludur.", 400));

        var data = await _nvidiaService.CreateChatCompletionAsync(request, aiProviderId, cancellationToken);
        return Ok(ApiResponse<NvidiaChatCompletionResponse>.Success(data));
    }

    /// <summary>
    /// NVIDIA model kataloğunu listeler; sağlayıcının AiModels kayıtlarında olanlar IsRegistered=true ile başta gelir.
    /// </summary>
    [HttpGet("models")]
    public async Task<ActionResult<ApiResponse<List<NvidiaModelResponse>>>> GetModelsAsync([FromQuery] Guid? aiProviderId, CancellationToken cancellationToken)
    {
        var data = await _nvidiaService.GetModelsAsync(aiProviderId, cancellationToken);
        return Ok(ApiResponse<List<NvidiaModelResponse>>.Success(data, data.Count));
    }
}
