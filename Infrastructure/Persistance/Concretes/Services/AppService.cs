using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.App;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class AppService : IAppService
    {
        private readonly IApplicationRepository _applicationRepository;
        private readonly IApplicationUserRepository _applicationUserRepository;

        public AppService(
            IApplicationRepository applicationRepository,
            IApplicationUserRepository applicationUserRepository)
        {
            _applicationRepository = applicationRepository;
            _applicationUserRepository = applicationUserRepository;
        }

        // ══════════════════════════════════════
        //  APPLICATION
        // ══════════════════════════════════════

        public async Task<List<ApplicationResponse>> GetAllApplicationsAsync()
        {
            var items = await _applicationRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(a => MapToApplicationResponse(a)).ToList();
        }

        public async Task<ApplicationResponse> GetApplicationByIdAsync(Guid id)
        {
            var app = await _applicationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            return MapToApplicationResponse(app);
        }

        public async Task<ApplicationResponse> CreateApplicationAsync(CreateApplicationRequest request)
        {
            var app = new Domain.Entities.Application
            {
                Id = Guid.NewGuid(),
                ApplicationDescription = request.ApplicationDescription,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _applicationRepository.AddAsync(app);
            await _applicationRepository.SaveChangesAsync();

            return MapToApplicationResponse(app);
        }

        public async Task UpdateApplicationAsync(Guid id, UpdateApplicationRequest request)
        {
            var app = await _applicationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            app.ApplicationDescription = request.ApplicationDescription;
            app.UpdatedDate = DateTime.UtcNow;

            _applicationRepository.Update(app);
            await _applicationRepository.SaveChangesAsync();
        }

        public async Task DeleteApplicationAsync(Guid id)
        {
            var app = await _applicationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            _applicationRepository.Remove(app);
            await _applicationRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  APPLICATION USER
        // ══════════════════════════════════════

        public async Task<List<ApplicationUserResponse>> GetAllApplicationUsersAsync()
        {
            var items = await _applicationUserRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(au => MapToApplicationUserResponse(au)).ToList();
        }

        public async Task<ApplicationUserResponse> GetApplicationUserByIdAsync(Guid id)
        {
            var au = await _applicationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            return MapToApplicationUserResponse(au);
        }

        public async Task<List<ApplicationUserResponse>> GetApplicationUsersByApplicationIdAsync(Guid applicationId)
        {
            var items = await _applicationUserRepository
                .GetWhere(au => au.ApplicationId == applicationId, tracking: false)
                .ToListAsync();
            return items.Select(au => MapToApplicationUserResponse(au)).ToList();
        }

        public async Task<List<ApplicationUserResponse>> GetApplicationUsersByUserIdAsync(Guid userId)
        {
            var items = await _applicationUserRepository
                .GetWhere(au => au.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(au => MapToApplicationUserResponse(au)).ToList();
        }

        public async Task<ApplicationUserResponse> CreateApplicationUserAsync(CreateApplicationUserRequest request)
        {
            var au = new Domain.Entities.ApplicationUser
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                UserId = request.UserId,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _applicationUserRepository.AddAsync(au);
            await _applicationUserRepository.SaveChangesAsync();

            return MapToApplicationUserResponse(au);
        }

        public async Task UpdateApplicationUserAsync(Guid id, UpdateApplicationUserRequest request)
        {
            var au = await _applicationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            au.ApplicationId = request.ApplicationId;
            au.UserId = request.UserId;
            au.IsBlocked = request.IsBlocked;
            au.UpdatedDate = DateTime.UtcNow;

            _applicationUserRepository.Update(au);
            await _applicationUserRepository.SaveChangesAsync();
        }

        public async Task DeleteApplicationUserAsync(Guid id)
        {
            var au = await _applicationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            _applicationUserRepository.Remove(au);
            await _applicationUserRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static ApplicationResponse MapToApplicationResponse(Domain.Entities.Application a)
        {
            return new ApplicationResponse(a.Id, a.ApplicationDescription, a.CreatedDate, a.UpdatedDate);
        }

        private static ApplicationUserResponse MapToApplicationUserResponse(Domain.Entities.ApplicationUser au)
        {
            return new ApplicationUserResponse(au.Id, au.ApplicationId, au.UserId, au.IsBlocked, au.CreatedDate, au.UpdatedDate);
        }
    }
}
