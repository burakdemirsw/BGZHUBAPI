using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.MailSetting;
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
        private readonly IUserRepository _userRepository;
        private readonly IMailSettingService _mailSettingService;

        public TeamService(
            ITeamRepository teamRepository,
            ITeamInvitationRepository teamInvitationRepository,
            ITeamSettingRepository teamSettingRepository,
            IUserRepository userRepository,
            IMailSettingService mailSettingService)
        {
            _teamRepository = teamRepository;
            _teamInvitationRepository = teamInvitationRepository;
            _teamSettingRepository = teamSettingRepository;
            _userRepository = userRepository;
            _mailSettingService = mailSettingService;
        }

        // ══════════════════════════════════════
        //  TEAM
        // ══════════════════════════════════════

        public async Task<PagedResult<TeamResponse>> GetPagedTeamsAsync(PaginationRequest request)
        {
            var query = _teamRepository.GetAll(tracking: false).AsQueryable();

            // Filtre: company'e göre
            query = query.Where(t => t.CompanyId == request.CompanyId);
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
                CompanyId = request.CompanyId,
                TeamName = request.TeamName,
                ProfilePictureUrl = request.ProfilePictureUrl,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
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
            team.CompanyId = request.CompanyId;
            team.TeamName = request.TeamName;
            team.ProfilePictureUrl = request.ProfilePictureUrl;
            team.IsBlocked = request.IsBlocked;
            team.UpdatedDate = DateTime.Now;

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
                CompanyId = request.CompanyId,
                InvitingUserId = request.InvitingUserId,
                InvitedUserId = request.InvitedUserId,
                InvitationCode = request.InvitationCode,
                ExpiredDate = request.ExpiredDate,
                Status = 1, // Beklemede
                RespondedDate = null,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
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
            invitation.CompanyId = request.CompanyId;
            invitation.InvitingUserId = request.InvitingUserId;
            invitation.InvitedUserId = request.InvitedUserId;
            invitation.InvitationCode = request.InvitationCode;
            invitation.Status = request.Status;
            invitation.RespondedDate = request.RespondedDate;
            invitation.ExpiredDate = request.ExpiredDate;
            invitation.IsBlocked = request.IsBlocked;
            invitation.UpdatedDate = DateTime.Now;

            _teamInvitationRepository.Update(invitation);
            await _teamInvitationRepository.SaveChangesAsync();
        }

        public async Task<List<TeamInvitationResponse>> GetTeamInvitationsByCompanyIdAsync(Guid companyId)
        {
            var items = await _teamInvitationRepository
                .GetWhere(ti => ti.CompanyId == companyId, tracking: false)
                .ToListAsync();
            return items.Select(ti => MapToTeamInvitationResponse(ti)).ToList();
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
        //  TEAM INVITATION UTILITIES
        // ══════════════════════════════════════

        public async Task<CheckUserExistByEmailResponse> CheckUserExistByEmailAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                throw new ArgumentException("E-posta adresi boş olamaz.", nameof(email));

            var normalizedEmail = email.Trim().ToLowerInvariant();
            var user = await _userRepository
                .GetWhere(u => u.Email.ToLower() == normalizedEmail, tracking: false)
                .Select(u => new { u.Id })
                .FirstOrDefaultAsync();

            return user is not null
                ? new CheckUserExistByEmailResponse(true, user.Id)
                : new CheckUserExistByEmailResponse(false, null);
        }

        public async Task<CheckInvitationUsableResponse> CheckInvitationUsableAsync(Guid invitationId)
        {
            var invitation = await _teamInvitationRepository.GetByIdAsync(invitationId);
            if (invitation is null)
                throw AppErrors.TeamInvitationNotFound;

            if (invitation.IsBlocked)
                return new CheckInvitationUsableResponse(false, "Davet engellenmiştir.");

            if (invitation.Status != 1) // 1: Beklemede
                return new CheckInvitationUsableResponse(false, "Davet zaten yanıtlanmış.");

            if (invitation.ExpiredDate.HasValue && invitation.ExpiredDate.Value < DateTime.Now)
                return new CheckInvitationUsableResponse(false, "Davetin süresi dolmuş.");

            return new CheckInvitationUsableResponse(true, "Davet kullanılabilir.");
        }

        public async Task<SendMailResponse> CreateInvitationMailAsync(CreateInvitationMailRequest request)
        {
            var invitation = await _teamInvitationRepository.GetByIdAsync(request.InvitationId);
            if (invitation is null)
                throw AppErrors.TeamInvitationNotFound;

            var invitedUser = await _userRepository.GetByIdAsync(invitation.InvitedUserId);
            if (invitedUser is null)
                throw AppErrors.UserNotFound;

            var team = await _teamRepository.GetByIdAsync(invitation.TeamId);
            if (team is null)
                throw AppErrors.TeamNotFound;

            var mailRequest = new SendMailRequest(
                MailSettingId: request.MailSettingId,
                To: invitedUser.Email,
                Subject: $"Takım Daveti: {team.TeamName}",
                Body: $"<p>Merhaba {invitedUser.Name} {invitedUser.LastName},</p>" +
                      $"<p><strong>{team.TeamName}</strong> takımına davet edildiniz.</p>" +
                      $"<p>Davet Kodu: <strong>{invitation.InvitationCode}</strong></p>",
                IsHtml: true);

            return await _mailSettingService.SendMailAsync(mailRequest);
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
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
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
            setting.UpdatedDate = DateTime.Now;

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
            return new TeamResponse(t.Id, t.CreatorId, t.CompanyId, t.TeamName, t.ProfilePictureUrl,
                t.IsBlocked, t.CreatedDate, t.UpdatedDate);
        }

        private static TeamInvitationResponse MapToTeamInvitationResponse(TeamInvitation ti)
        {
            return new TeamInvitationResponse(ti.Id, ti.TeamId, ti.CompanyId, ti.InvitingUserId, ti.InvitedUserId,
                ti.InvitationCode, ti.Status, ti.RespondedDate, ti.ExpiredDate, ti.IsBlocked, ti.CreatedDate, ti.UpdatedDate);
        }

        private static TeamSettingResponse MapToTeamSettingResponse(TeamSetting ts)
        {
            return new TeamSettingResponse(ts.Id, ts.TeamId, ts.Prop, ts.Value,
                ts.IsBlocked, ts.CreatedDate, ts.UpdatedDate);
        }
    }
}
