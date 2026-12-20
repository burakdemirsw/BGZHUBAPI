using System.Security.Claims;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.ReleaseNote;
using Application.DTOs.RoleUser;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Sürüm notları (dbo.ReleaseNotes): client'taki Sürüm Notları sayfası okur. Notları yayın aracı yazar
/// (DeployController); ekleme / düzeltme / silme yalnız Sistem Yöneticisi'ne açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AiActionApp("Sürüm Notları")]
[ApiController]
[Route("api/[controller]")]
public class ReleaseNotesController : ControllerBase
{
    private readonly IReleaseNoteService _releaseNoteService;
    private readonly IRoleUserService _roleUserService;

    public ReleaseNotesController(IReleaseNoteService releaseNoteService, IRoleUserService roleUserService)
    {
        _releaseNoteService = releaseNoteService;
        _roleUserService = roleUserService;
    }

    /// <summary>
    /// Oturumdaki kullanıcının notları değiştirip değiştiremeyeceğini döner; ekran düzenleme düğmelerini buna göre gösterir.
    /// </summary>
    [HttpPost("access")]
    public async Task<ActionResult<ApiResponse<ReleaseNoteAccessResponse>>> GetAccessAsync(CancellationToken cancellationToken)
    {
        bool canManage = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
        return Ok(ApiResponse<ReleaseNoteAccessResponse>.Success(new ReleaseNoteAccessResponse(canManage)));
    }

    /// <summary>
    /// Notları yeniden eskiye döner; Target boşsa client ve API notları birlikte.
    /// </summary>
    [AiAction("release_notes.list", AiAppActionKind.Read, "Panelin sürüm notları, yeniden eskiye: her sürümde hangi ekranda ne değişti, ne zaman yayınlandı.", MenuUrl = MenuUrls.ReleaseNotes, Guidance = "target: Client (panel ekranları) ya da Api (arka plandaki işler); boşsa ikisi de. Kullanıcı \"son güncellemede ne değişti\" derse en yeni sürümlerden özetle; sürüm numarasını ve tarihini de yaz.")]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<ReleaseNoteResponse>>>> GetListAsync([FromBody] ReleaseNoteListRequest request)
    {
        var data = await _releaseNoteService.GetListAsync(request);
        return Ok(ApiResponse<List<ReleaseNoteResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Not ekler (Id boş) ya da düzeltir. Not panelde düzenlendi olarak işaretlenir; yayın aracı onu değiştirmez.
    /// </summary>
    [HttpPost("save")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<ReleaseNoteResponse>>> SaveAsync([FromBody] SaveReleaseNoteRequest request)
    {
        var data = await _releaseNoteService.SaveAsync(request);
        return Ok(ApiResponse<ReleaseNoteResponse>.Success(data));
    }

    /// <summary>
    /// Notu siler (silindi olarak işaretler): listede görünmez, dosyası duran not yayında yeniden eklenmez.
    /// </summary>
    [HttpPost("delete")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync([FromBody] DeleteReleaseNoteRequest request)
    {
        await _releaseNoteService.DeleteAsync(request.Id);
        return Ok(ApiResponse<object>.NoContent("Sürüm notu silindi."));
    }
}
