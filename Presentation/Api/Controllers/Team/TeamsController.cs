using Application.DTOs.Team;
using Application.DTOs.Common;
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

    [HttpGet]
    public async Task<IActionResult> GetPagedTeamsAsync([FromQuery] PaginationRequest request)
    {
        var data = await _teamService.GetPagedTeamsAsync(request);
        return Ok(ApiResponse<PagedResult<TeamResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTeamByIdAsync(Guid id)
    {
        var data = await _teamService.GetTeamByIdAsync(id);
        return Ok(ApiResponse<TeamResponse>.Success(data));
    }

    [HttpGet("by-creator/{creatorId:guid}")]
    public async Task<IActionResult> GetTeamsByCreatorIdAsync(Guid creatorId)
    {
        var data = await _teamService.GetTeamsByCreatorIdAsync(creatorId);
        return Ok(ApiResponse<List<TeamResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateTeamAsync([FromBody] CreateTeamRequest request)
    {
        var data = await _teamService.CreateTeamAsync(request);
        var response = ApiResponse<TeamResponse>.Created(data);
        return CreatedAtAction("GetTeamById", new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateTeamAsync(Guid id, [FromBody] UpdateTeamRequest request)
    {
        await _teamService.UpdateTeamAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Takım başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteTeamAsync(Guid id)
    {
        await _teamService.DeleteTeamAsync(id);
        return Ok(ApiResponse<object>.NoContent("Takım başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  TEAM INVITATION
    // ══════════════════════════════════════

    [HttpGet("invitations")]
    public async Task<IActionResult> GetPagedTeamInvitationsAsync([FromQuery] PaginationRequest request)
    {
        var data = await _teamService.GetPagedTeamInvitationsAsync(request);
        return Ok(ApiResponse<PagedResult<TeamInvitationResponse>>.Success(data));
    }

    [HttpGet("invitations/{id:guid}")]
    public async Task<IActionResult> GetTeamInvitationByIdAsync(Guid id)
    {
        var data = await _teamService.GetTeamInvitationByIdAsync(id);
        return Ok(ApiResponse<TeamInvitationResponse>.Success(data));
    }

    [HttpGet("{teamId:guid}/invitations")]
    public async Task<IActionResult> GetTeamInvitationsByTeamIdAsync(Guid teamId)
    {
        var data = await _teamService.GetTeamInvitationsByTeamIdAsync(teamId);
        return Ok(ApiResponse<List<TeamInvitationResponse>>.Success(data));
    }

    [HttpGet("invitations/by-invited-user/{invitedUserId:guid}")]
    public async Task<IActionResult> GetTeamInvitationsByInvitedUserIdAsync(Guid invitedUserId)
    {
        var data = await _teamService.GetTeamInvitationsByInvitedUserIdAsync(invitedUserId);
        return Ok(ApiResponse<List<TeamInvitationResponse>>.Success(data));
    }

    [HttpPost("invitations")]
    public async Task<IActionResult> CreateTeamInvitationAsync([FromBody] CreateTeamInvitationRequest request)
    {
        var data = await _teamService.CreateTeamInvitationAsync(request);
        var response = ApiResponse<TeamInvitationResponse>.Created(data);
        return CreatedAtAction("GetTeamInvitationById", new { id = data.Id }, response);
    }

    [HttpPost("update/invitations/{id:guid}")]
    public async Task<IActionResult> UpdateTeamInvitationAsync(Guid id, [FromBody] UpdateTeamInvitationRequest request)
    {
        await _teamService.UpdateTeamInvitationAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Davet başarıyla güncellendi."));
    }

    [HttpPost("delete/invitations/{id:guid}")]
    public async Task<IActionResult> DeleteTeamInvitationAsync(Guid id)
    {
        await _teamService.DeleteTeamInvitationAsync(id);
        return Ok(ApiResponse<object>.NoContent("Davet başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  TEAM SETTING
    // ══════════════════════════════════════

    [HttpGet("settings")]
    public async Task<IActionResult> GetPagedTeamSettingsAsync([FromQuery] PaginationRequest request)
    {
        var data = await _teamService.GetPagedTeamSettingsAsync(request);
        return Ok(ApiResponse<PagedResult<TeamSettingResponse>>.Success(data));
    }

    [HttpGet("settings/{id:guid}")]
    public async Task<IActionResult> GetTeamSettingByIdAsync(Guid id)
    {
        var data = await _teamService.GetTeamSettingByIdAsync(id);
        return Ok(ApiResponse<TeamSettingResponse>.Success(data));
    }

    [HttpGet("{teamId:guid}/settings")]
    public async Task<IActionResult> GetTeamSettingsByTeamIdAsync(Guid teamId)
    {
        var data = await _teamService.GetTeamSettingsByTeamIdAsync(teamId);
        return Ok(ApiResponse<List<TeamSettingResponse>>.Success(data));
    }

    [HttpPost("settings")]
    public async Task<IActionResult> CreateTeamSettingAsync([FromBody] CreateTeamSettingRequest request)
    {
        var data = await _teamService.CreateTeamSettingAsync(request);
        var response = ApiResponse<TeamSettingResponse>.Created(data);
        return CreatedAtAction("GetTeamSettingById", new { id = data.Id }, response);
    }

    [HttpPost("update/settings/{id:guid}")]
    public async Task<IActionResult> UpdateTeamSettingAsync(Guid id, [FromBody] UpdateTeamSettingRequest request)
    {
        await _teamService.UpdateTeamSettingAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Takım ayarı başarıyla güncellendi."));
    }

    [HttpPost("delete/settings/{id:guid}")]
    public async Task<IActionResult> DeleteTeamSettingAsync(Guid id)
    {
        await _teamService.DeleteTeamSettingAsync(id);
        return Ok(ApiResponse<object>.NoContent("Takım ayarı başarıyla silindi."));
    }
}
