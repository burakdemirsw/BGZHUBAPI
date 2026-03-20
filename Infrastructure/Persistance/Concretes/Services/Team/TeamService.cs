using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Team;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class TeamService : ITeamService
    {
        private readonly ITeamRepository _teamRepository;
        private readonly ITeamInvitationRepository _teamInvitationRepository;
        private readonly ITeamSettingRepository _teamSettingRepository;

        public TeamService(
            ITeamRepository teamRepository,
            ITeamInvitationRepository teamInvitationRepository,
            ITeamSettingRepository teamSettingRepository)
        {
            _teamRepository = teamRepository;
            _teamInvitationRepository = teamInvitationRepository;
            _teamSettingRepository = teamSettingRepository;
        }

        // ══════════════════════════════════════
        //  TEAM
        // ══════════════════════════════════════

        public async Task<PagedResult<TeamResponse>> GetPagedTeamsAsync(PaginationRequest request)
        {
            var query = _teamRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(t => t.TeamName.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "teamname" => request.SortDescending ? query.OrderByDescending(t => t.TeamName) : query.OrderBy(t => t.TeamName),
                "createddate" => request.SortDescending ? query.OrderByDescending(t => t.CreatedDate) : query.OrderBy(t => t.CreatedDate),
                _ => query.OrderByDescending(t => t.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(t => MapToTeamResponse(t))
                .ToListAsync();

            return PagedResult<TeamResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<TeamResponse> GetTeamByIdAsync(Guid id)
        {
            var team = await _teamRepository.GetByIdAsync(id);
            if (team is null)
                throw AppErrors.TeamNotFound;

            return MapToTeamResponse(team);
        }

        public async Task<List<TeamResponse>> GetTeamsByCreatorIdAsync(Guid creatorId)
        {
            var items = await _teamRepository
                .GetWhere(t => t.CreatorId == creatorId, tracking: false)
                .ToListAsync();
            return items.Select(t => MapToTeamResponse(t)).ToList();
        }

        public async Task<TeamResponse> CreateTeamAsync(CreateTeamRequest request)
        {
            var team = new Team
            {
                Id = Guid.NewGuid(),
                CreatorId = request.CreatorId,
                TeamName = request.TeamName,
                ProfilePictureUrl = request.ProfilePictureUrl,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _teamRepository.AddAsync(team);
            await _teamRepository.SaveChangesAsync();

            return MapToTeamResponse(team);
        }

        public async Task UpdateTeamAsync(Guid id, UpdateTeamRequest request)
        {
            var team = await _teamRepository.GetByIdAsync(id);
            if (team is null)
                throw AppErrors.TeamNotFound;

            team.CreatorId = request.CreatorId;
            team.TeamName = request.TeamName;
            team.ProfilePictureUrl = request.ProfilePictureUrl;
            team.IsBlocked = request.IsBlocked;
            team.UpdatedDate = DateTime.UtcNow;

            _teamRepository.Update(team);
            await _teamRepository.SaveChangesAsync();
        }

        public async Task DeleteTeamAsync(Guid id)
        {
            var team = await _teamRepository.GetByIdAsync(id);
            if (team is null)
                throw AppErrors.TeamNotFound;

            _teamRepository.Remove(team);
            await _teamRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  TEAM INVITATION
        // ══════════════════════════════════════

        public async Task<PagedResult<TeamInvitationResponse>> GetPagedTeamInvitationsAsync(PaginationRequest request)
        {
            var query = _teamInvitationRepository.GetAll(tracking: false).AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(ti => ti.CreatedDate) : query.OrderBy(ti => ti.CreatedDate),
                "status" => request.SortDescending ? query.OrderByDescending(ti => ti.Status) : query.OrderBy(ti => ti.Status),
                _ => query.OrderByDescending(ti => ti.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(ti => MapToTeamInvitationResponse(ti))
                .ToListAsync();

            return PagedResult<TeamInvitationResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<TeamInvitationResponse> GetTeamInvitationByIdAsync(Guid id)
        {
            var invitation = await _teamInvitationRepository.GetByIdAsync(id);
            if (invitation is null)
                throw AppErrors.TeamInvitationNotFound;

            return MapToTeamInvitationResponse(invitation);
        }

        public async Task<List<TeamInvitationResponse>> GetTeamInvitationsByTeamIdAsync(Guid teamId)
        {
            var items = await _teamInvitationRepository
                .GetWhere(ti => ti.TeamId == teamId, tracking: false)
                .ToListAsync();
            return items.Select(ti => MapToTeamInvitationResponse(ti)).ToList();
        }

        public async Task<List<TeamInvitationResponse>> GetTeamInvitationsByInvitedUserIdAsync(Guid invitedUserId)
        {
            var items = await _teamInvitationRepository
                .GetWhere(ti => ti.InvitedUserId == invitedUserId, tracking: false)
                .ToListAsync();
            return items.Select(ti => MapToTeamInvitationResponse(ti)).ToList();
        }

        public async Task<TeamInvitationResponse> CreateTeamInvitationAsync(CreateTeamInvitationRequest request)
        {
            var invitation = new TeamInvitation
            {
                Id = Guid.NewGuid(),
                TeamId = request.TeamId,
                InvitingUserId = request.InvitingUserId,
                InvitedUserId = request.InvitedUserId,
                InvitationCode = request.InvitationCode,
                Status = 1, // Beklemede
                RespondedDate = null,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _teamInvitationRepository.AddAsync(invitation);
            await _teamInvitationRepository.SaveChangesAsync();

            return MapToTeamInvitationResponse(invitation);
        }

        public async Task UpdateTeamInvitationAsync(Guid id, UpdateTeamInvitationRequest request)
        {
            var invitation = await _teamInvitationRepository.GetByIdAsync(id);
            if (invitation is null)
                throw AppErrors.TeamInvitationNotFound;

            invitation.TeamId = request.TeamId;
            invitation.InvitingUserId = request.InvitingUserId;
            invitation.InvitedUserId = request.InvitedUserId;
            invitation.InvitationCode = request.InvitationCode;
            invitation.Status = request.Status;
            invitation.RespondedDate = request.RespondedDate;
            invitation.IsBlocked = request.IsBlocked;
            invitation.UpdatedDate = DateTime.UtcNow;

            _teamInvitationRepository.Update(invitation);
            await _teamInvitationRepository.SaveChangesAsync();
        }

        public async Task DeleteTeamInvitationAsync(Guid id)
        {
            var invitation = await _teamInvitationRepository.GetByIdAsync(id);
            if (invitation is null)
                throw AppErrors.TeamInvitationNotFound;

            _teamInvitationRepository.Remove(invitation);
            await _teamInvitationRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  TEAM SETTING
        // ══════════════════════════════════════

        public async Task<PagedResult<TeamSettingResponse>> GetPagedTeamSettingsAsync(PaginationRequest request)
        {
            var query = _teamSettingRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(ts => ts.Prop.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "prop" => request.SortDescending ? query.OrderByDescending(ts => ts.Prop) : query.OrderBy(ts => ts.Prop),
                "createddate" => request.SortDescending ? query.OrderByDescending(ts => ts.CreatedDate) : query.OrderBy(ts => ts.CreatedDate),
                _ => query.OrderByDescending(ts => ts.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(ts => MapToTeamSettingResponse(ts))
                .ToListAsync();

            return PagedResult<TeamSettingResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<TeamSettingResponse> GetTeamSettingByIdAsync(Guid id)
        {
            var setting = await _teamSettingRepository.GetByIdAsync(id);
            if (setting is null)
                throw AppErrors.TeamSettingNotFound;

            return MapToTeamSettingResponse(setting);
        }

        public async Task<List<TeamSettingResponse>> GetTeamSettingsByTeamIdAsync(Guid teamId)
        {
            var items = await _teamSettingRepository
                .GetWhere(ts => ts.TeamId == teamId, tracking: false)
                .ToListAsync();
            return items.Select(ts => MapToTeamSettingResponse(ts)).ToList();
        }

        public async Task<TeamSettingResponse> CreateTeamSettingAsync(CreateTeamSettingRequest request)
        {
            var setting = new TeamSetting
            {
                Id = Guid.NewGuid(),
                TeamId = request.TeamId,
                Prop = request.Prop,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _teamSettingRepository.AddAsync(setting);
            await _teamSettingRepository.SaveChangesAsync();

            return MapToTeamSettingResponse(setting);
        }

        public async Task UpdateTeamSettingAsync(Guid id, UpdateTeamSettingRequest request)
        {
            var setting = await _teamSettingRepository.GetByIdAsync(id);
            if (setting is null)
                throw AppErrors.TeamSettingNotFound;

            setting.TeamId = request.TeamId;
            setting.Prop = request.Prop;
            setting.Value = request.Value;
            setting.IsBlocked = request.IsBlocked;
            setting.UpdatedDate = DateTime.UtcNow;

            _teamSettingRepository.Update(setting);
            await _teamSettingRepository.SaveChangesAsync();
        }

        public async Task DeleteTeamSettingAsync(Guid id)
        {
            var setting = await _teamSettingRepository.GetByIdAsync(id);
            if (setting is null)
                throw AppErrors.TeamSettingNotFound;

            _teamSettingRepository.Remove(setting);
            await _teamSettingRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static TeamResponse MapToTeamResponse(Team t)
        {
            return new TeamResponse(t.Id, t.CreatorId, t.TeamName, t.ProfilePictureUrl,
                t.IsBlocked, t.CreatedDate, t.UpdatedDate);
        }

        private static TeamInvitationResponse MapToTeamInvitationResponse(TeamInvitation ti)
        {
            return new TeamInvitationResponse(ti.Id, ti.TeamId, ti.InvitingUserId, ti.InvitedUserId,
                ti.InvitationCode, ti.Status, ti.RespondedDate, ti.IsBlocked, ti.CreatedDate, ti.UpdatedDate);
        }

        private static TeamSettingResponse MapToTeamSettingResponse(TeamSetting ts)
        {
            return new TeamSettingResponse(ts.Id, ts.TeamId, ts.Prop, ts.Value,
                ts.IsBlocked, ts.CreatedDate, ts.UpdatedDate);
        }
    }
}
