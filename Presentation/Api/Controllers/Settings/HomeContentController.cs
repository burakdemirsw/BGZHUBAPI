using Api.Common.Models;
using Application.DTOs.SiteReference;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Ana sayfanın (/home) içeriği: eklentilerdeki firmalar, referanslar ve satıştaki paketler. Sayfa giriş istemediği
/// için uç da istemez; yalnız herkese açık bilgi döner, cevap 5 dakika önbellekten gelir.
/// </summary>
[AllowAnonymous]
[ApiController]
[Route("api/[controller]")]
public class HomeContentController : ControllerBase
{
    private readonly IHomeContentService _homeContentService;

    public HomeContentController(IHomeContentService homeContentService)
    {
        _homeContentService = homeContentService;
    }

    /// <summary>Aktif eklentiler (kategori sırasıyla) aktif referanslar ve satıştaki paketler (kendi sıralarıyla).</summary>
    [HttpPost("get")]
    public async Task<ActionResult<ApiResponse<HomeContentResponse>>> GetAsync(CancellationToken cancellationToken)
    {
        var data = await _homeContentService.GetAsync(cancellationToken);
        return Ok(ApiResponse<HomeContentResponse>.Success(data));
    }
}
