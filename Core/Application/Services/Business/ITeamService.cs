using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Team;

namespace Application.Services
{
    /// <summary>
    /// Team, TeamInvitation ve TeamSetting işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface ITeamService
    {
        // Team
        Task<List<TeamResponse>> GetAllTeamsAsync();
        Task<TeamResponse> GetTeamByIdAsync(Guid id);
        Task<List<TeamResponse>> GetTeamsByCreatorIdAsync(Guid creatorId);
        Task<TeamResponse> CreateTeamAsync(CreateTeamRequest request);
        Task UpdateTeamAsync(Guid id, UpdateTeamRequest request);
        Task DeleteTeamAsync(Guid id);

        // TeamInvitation
        Task<List<TeamInvitationResponse>> GetAllTeamInvitationsAsync();
        Task<TeamInvitationResponse> GetTeamInvitationByIdAsync(Guid id);
        Task<List<TeamInvitationResponse>> GetTeamInvitationsByTeamIdAsync(Guid teamId);
        Task<List<TeamInvitationResponse>> GetTeamInvitationsByInvitedUserIdAsync(Guid invitedUserId);
        Task<TeamInvitationResponse> CreateTeamInvitationAsync(CreateTeamInvitationRequest request);
        Task UpdateTeamInvitationAsync(Guid id, UpdateTeamInvitationRequest request);
        Task DeleteTeamInvitationAsync(Guid id);

        // TeamSetting
        Task<List<TeamSettingResponse>> GetAllTeamSettingsAsync();
        Task<TeamSettingResponse> GetTeamSettingByIdAsync(Guid id);
        Task<List<TeamSettingResponse>> GetTeamSettingsByTeamIdAsync(Guid teamId);
        Task<TeamSettingResponse> CreateTeamSettingAsync(CreateTeamSettingRequest request);
        Task UpdateTeamSettingAsync(Guid id, UpdateTeamSettingRequest request);
        Task DeleteTeamSettingAsync(Guid id);
    }
}
