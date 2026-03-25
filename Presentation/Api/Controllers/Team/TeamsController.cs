using Application.DTOs.Team;
using Application.DTOs.Common;
using Application.DTOs.MailSetting;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class TeamsController : ControllerBase
{
    private readonly ITeamService _teamService;

    public TeamsController(ITeamService teamService)
    {
        _teamService = teamService;
    }

    // ══════════════════════════════════════
    //  TEAM
    // ══════════════════════════════════════

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<TeamResponse>>>> GetPagedTeamsAsync([FromBody] PaginationRequest request)
    {
        var data = await _teamService.GetPagedTeamsAsync(request);
        return Ok(ApiResponse<PagedResult<TeamResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<TeamResponse>>> GetTeamByIdAsync(Guid id)
    {
        var data = await _teamService.GetTeamByIdAsync(id);
        return Ok(ApiResponse<TeamResponse>.Success(data));
    }

    [HttpGet("by-creator/{creatorId:guid}")]
    public async Task<ActionResult<ApiResponse<List<TeamResponse>>>> GetTeamsByCreatorIdAsync(Guid creatorId)
    {
        var data = await _teamService.GetTeamsByCreatorIdAsync(creatorId);
        return Ok(ApiResponse<List<TeamResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<TeamResponse>>> CreateTeamAsync([FromBody] CreateTeamRequest request)
    {
        var data = await _teamService.CreateTeamAsync(request);
        var response = ApiResponse<TeamResponse>.Created(data);
        return CreatedAtAction("GetTeamById", new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateTeamAsync(Guid id, [FromBody] UpdateTeamRequest request)
    {
        await _teamService.UpdateTeamAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Takım başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteTeamAsync(Guid id)
    {
        await _teamService.DeleteTeamAsync(id);
        return Ok(ApiResponse<object>.NoContent("Takım başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  TEAM INVITATION
    // ══════════════════════════════════════

    [HttpPost("invitations/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<TeamInvitationResponse>>>> GetPagedTeamInvitationsAsync([FromBody] PaginationRequest request)
    {
        var data = await _teamService.GetPagedTeamInvitationsAsync(request);
        return Ok(ApiResponse<PagedResult<TeamInvitationResponse>>.Success(data));
    }

    [HttpGet("invitations/{id:guid}")]
    public async Task<ActionResult<ApiResponse<TeamInvitationResponse>>> GetTeamInvitationByIdAsync(Guid id)
    {
        var data = await _teamService.GetTeamInvitationByIdAsync(id);
        return Ok(ApiResponse<TeamInvitationResponse>.Success(data));
    }

    [HttpGet("{teamId:guid}/invitations")]
    public async Task<ActionResult<ApiResponse<List<TeamInvitationResponse>>>> GetTeamInvitationsByTeamIdAsync(Guid teamId)
    {
        var data = await _teamService.GetTeamInvitationsByTeamIdAsync(teamId);
        return Ok(ApiResponse<List<TeamInvitationResponse>>.Success(data));
    }

    [HttpGet("invitations/by-invited-user/{invitedUserId:guid}")]
    public async Task<ActionResult<ApiResponse<List<TeamInvitationResponse>>>> GetTeamInvitationsByInvitedUserIdAsync(Guid invitedUserId)
    {
        var data = await _teamService.GetTeamInvitationsByInvitedUserIdAsync(invitedUserId);
        return Ok(ApiResponse<List<TeamInvitationResponse>>.Success(data));
    }

    [HttpGet("invitations/by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<TeamInvitationResponse>>>> GetTeamInvitationsByCompanyIdAsync(Guid companyId)
    {
        var data = await _teamService.GetTeamInvitationsByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<TeamInvitationResponse>>.Success(data));
    }

    [HttpPost("invitations")]
    public async Task<ActionResult<ApiResponse<TeamInvitationResponse>>> CreateTeamInvitationAsync([FromBody] CreateTeamInvitationRequest request)
    {
        var data = await _teamService.CreateTeamInvitationAsync(request);
        var response = ApiResponse<TeamInvitationResponse>.Created(data);
        return CreatedAtAction("GetTeamInvitationById", new { id = data.Id }, response);
    }

    [HttpPost("update/invitations/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateTeamInvitationAsync(Guid id, [FromBody] UpdateTeamInvitationRequest request)
    {
        await _teamService.UpdateTeamInvitationAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Davet başarıyla güncellendi."));
    }

    [HttpPost("delete/invitations/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteTeamInvitationAsync(Guid id)
    {
        await _teamService.DeleteTeamInvitationAsync(id);
        return Ok(ApiResponse<object>.NoContent("Davet başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  TEAM INVITATION UTILITIES
    // ══════════════════════════════════════

    /// <summary>
    /// Verilen e-posta adresine sahip kullanıcının veritabanında var olup olmadığını kontrol eder.
    /// </summary>
    [HttpGet("invitations/check-user-exist")]
    public async Task<ActionResult<ApiResponse<CheckUserExistByEmailResponse>>> CheckUserExistByEmailAsync([FromQuery] string email)
    {
        var data = await _teamService.CheckUserExistByEmailAsync(email);
        return Ok(ApiResponse<CheckUserExistByEmailResponse>.Success(data));
    }

    /// <summary>
    /// Davetin kullanılabilir olup olmadığını kontrol eder (süre, durum, engel).
    /// </summary>
    [HttpGet("invitations/{id:guid}/check-usable")]
    public async Task<ActionResult<ApiResponse<CheckInvitationUsableResponse>>> CheckInvitationUsableAsync(Guid id)
    {
        var data = await _teamService.CheckInvitationUsableAsync(id);
        return Ok(ApiResponse<CheckInvitationUsableResponse>.Success(data));
    }

    /// <summary>
    /// Davet bilgilerini alarak mail servisi üzerinden davet maili gönderir.
    /// </summary>
    [HttpPost("invitations/send-mail")]
    public async Task<ActionResult<ApiResponse<SendMailResponse>>> CreateInvitationMailAsync([FromBody] CreateInvitationMailRequest request)
    {
        var data = await _teamService.CreateInvitationMailAsync(request);
        return Ok(ApiResponse<SendMailResponse>.Success(data));
    }

    // ══════════════════════════════════════
    //  TEAM SETTING
    // ══════════════════════════════════════

    [HttpPost("settings/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<TeamSettingResponse>>>> GetPagedTeamSettingsAsync([FromBody] PaginationRequest request)
    {
        var data = await _teamService.GetPagedTeamSettingsAsync(request);
        return Ok(ApiResponse<PagedResult<TeamSettingResponse>>.Success(data));
    }

    [HttpGet("settings/{id:guid}")]
    public async Task<ActionResult<ApiResponse<TeamSettingResponse>>> GetTeamSettingByIdAsync(Guid id)
    {
        var data = await _teamService.GetTeamSettingByIdAsync(id);
        return Ok(ApiResponse<TeamSettingResponse>.Success(data));
    }

    [HttpGet("{teamId:guid}/settings")]
    public async Task<ActionResult<ApiResponse<List<TeamSettingResponse>>>> GetTeamSettingsByTeamIdAsync(Guid teamId)
    {
        var data = await _teamService.GetTeamSettingsByTeamIdAsync(teamId);
        return Ok(ApiResponse<List<TeamSettingResponse>>.Success(data));
    }

    [HttpPost("settings")]
    public async Task<ActionResult<ApiResponse<TeamSettingResponse>>> CreateTeamSettingAsync([FromBody] CreateTeamSettingRequest request)
    {
        var data = await _teamService.CreateTeamSettingAsync(request);
        var response = ApiResponse<TeamSettingResponse>.Created(data);
        return CreatedAtAction("GetTeamSettingById", new { id = data.Id }, response);
    }

    [HttpPost("update/settings/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateTeamSettingAsync(Guid id, [FromBody] UpdateTeamSettingRequest request)
    {
        await _teamService.UpdateTeamSettingAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Takım ayarı başarıyla güncellendi."));
    }

    [HttpPost("delete/settings/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteTeamSettingAsync(Guid id)
    {
        await _teamService.DeleteTeamSettingAsync(id);
        return Ok(ApiResponse<object>.NoContent("Takım ayarı başarıyla silindi."));
    }
}
