using Api.Common;
using Api.Common.Models;
using Application.DTOs.Presence;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Aktif Kullanıcılar ekranı: paneli şu anda açık olan kullanıcılar, bütün şirketler. Yalnız Sistem Yöneticisi.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]")]
public class ActiveUsersController : ControllerBase
{
    private readonly IActiveUserService _activeUserService;

    public ActiveUsersController(IActiveUserService activeUserService)
    {
        _activeUserService = activeUserService;
    }

    /// <summary>Bağlı kullanıcılar, son hareketi en yeni olan önce.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<ActiveUserResponse>>>> GetListAsync(CancellationToken cancellationToken)
    {
        var data = await _activeUserService.GetListAsync(cancellationToken);
        return Ok(ApiResponse<List<ActiveUserResponse>>.Success(data, data.Count));
    }
}
