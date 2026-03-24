using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.TeamUser;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class TeamUserService : ITeamUserService
    {
        private readonly ITeamUserRepository _teamUserRepository;

        public TeamUserService(ITeamUserRepository teamUserRepository)
        {
            _teamUserRepository = teamUserRepository;
        }

        public async Task<PagedResult<TeamUserResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _teamUserRepository.GetAll(tracking: false).AsQueryable();
            query = query.Where(t => t.CompanyId == request.CompanyId);

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(tu => tu.CreatedDate)
                    : query.OrderBy(tu => tu.CreatedDate),
                _ => query.OrderByDescending(tu => tu.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(tu => MapToResponse(tu))
                .ToListAsync();

            return PagedResult<TeamUserResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<TeamUserResponse> GetByIdAsync(Guid id)
        {
            var teamUser = await _teamUserRepository.GetByIdAsync(id);
            if (teamUser is null)
                throw AppErrors.TeamUserNotFound;

            return MapToResponse(teamUser);
        }

        public async Task<List<TeamUserResponse>> GetByTeamIdAsync(Guid teamId)
        {
            var items = await _teamUserRepository
                .GetWhere(tu => tu.TeamId == teamId, tracking: false)
                .ToListAsync();
            return items.Select(tu => MapToResponse(tu)).ToList();
        }

        public async Task<List<TeamUserResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _teamUserRepository
                .GetWhere(tu => tu.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(tu => MapToResponse(tu)).ToList();
        }

        public async Task<TeamUserResponse> CreateAsync(CreateTeamUserRequest request)
        {
            var exists = await _teamUserRepository
                .GetSingleAsync(tu => tu.TeamId == request.TeamId && tu.UserId == request.UserId, tracking: false);
            if (exists is not null)
                throw AppErrors.TeamUserAlreadyExists;

            var teamUser = new TeamUser
            {
                Id = Guid.NewGuid(),
                TeamId = request.TeamId,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                IsActive = true,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _teamUserRepository.AddAsync(teamUser);
            await _teamUserRepository.SaveChangesAsync();

            return MapToResponse(teamUser);
        }

        public async Task UpdateAsync(Guid id, UpdateTeamUserRequest request)
        {
            var teamUser = await _teamUserRepository.GetByIdAsync(id);
            if (teamUser is null)
                throw AppErrors.TeamUserNotFound;

            teamUser.TeamId = request.TeamId;
            teamUser.UserId = request.UserId;
            teamUser.CompanyId = request.CompanyId;
            teamUser.IsActive = request.IsActive;
            teamUser.UpdatedDate = DateTime.Now;

            _teamUserRepository.Update(teamUser);
            await _teamUserRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var teamUser = await _teamUserRepository.GetByIdAsync(id);
            if (teamUser is null)
                throw AppErrors.TeamUserNotFound;

            _teamUserRepository.Remove(teamUser);
            await _teamUserRepository.SaveChangesAsync();
        }

        private static TeamUserResponse MapToResponse(TeamUser tu)
        {
            return new TeamUserResponse(
                tu.Id, tu.TeamId, tu.UserId, tu.CompanyId,
                tu.IsActive, tu.CreatedDate, tu.UpdatedDate);
        }
    }
}
