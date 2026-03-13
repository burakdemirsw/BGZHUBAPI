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
        private readonly IApplicationPropertyRepository _applicationPropertyRepository;

        public AppService(
            IApplicationRepository applicationRepository,
            IApplicationUserRepository applicationUserRepository,
            IApplicationPropertyRepository applicationPropertyRepository)
        {
            _applicationRepository = applicationRepository;
            _applicationUserRepository = applicationUserRepository;
            _applicationPropertyRepository = applicationPropertyRepository;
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
        //  APPLICATION PROPERTY
        // ══════════════════════════════════════

        public async Task<List<ApplicationPropertyResponse>> GetAllApplicationPropertiesAsync()
        {
            var items = await _applicationPropertyRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(ap => MapToApplicationPropertyResponse(ap)).ToList();
        }

        public async Task<ApplicationPropertyResponse> GetApplicationPropertyByIdAsync(Guid id)
        {
            var ap = await _applicationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            return MapToApplicationPropertyResponse(ap);
        }

        public async Task<List<ApplicationPropertyResponse>> GetApplicationPropertiesByApplicationIdAsync(Guid applicationId)
        {
            var items = await _applicationPropertyRepository
                .GetWhere(ap => ap.ApplicationId == applicationId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToApplicationPropertyResponse(ap)).ToList();
        }

        public async Task<List<ApplicationPropertyResponse>> GetApplicationPropertiesByUserIdAsync(Guid userId)
        {
            var items = await _applicationPropertyRepository
                .GetWhere(ap => ap.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToApplicationPropertyResponse(ap)).ToList();
        }

        public async Task<ApplicationPropertyResponse> CreateApplicationPropertyAsync(CreateApplicationPropertyRequest request)
        {
            var ap = new Domain.Entities.ApplicationProperty
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                UserId = request.UserId,
                Key = request.Key,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _applicationPropertyRepository.AddAsync(ap);
            await _applicationPropertyRepository.SaveChangesAsync();

            return MapToApplicationPropertyResponse(ap);
        }

        public async Task UpdateApplicationPropertyAsync(Guid id, UpdateApplicationPropertyRequest request)
        {
            var ap = await _applicationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            ap.ApplicationId = request.ApplicationId;
            ap.UserId = request.UserId;
            ap.Key = request.Key;
            ap.Value = request.Value;
            ap.IsBlocked = request.IsBlocked;
            ap.UpdatedDate = DateTime.UtcNow;

            _applicationPropertyRepository.Update(ap);
            await _applicationPropertyRepository.SaveChangesAsync();
        }

        public async Task DeleteApplicationPropertyAsync(Guid id)
        {
            var ap = await _applicationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            _applicationPropertyRepository.Remove(ap);
            await _applicationPropertyRepository.SaveChangesAsync();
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

        private static ApplicationPropertyResponse MapToApplicationPropertyResponse(Domain.Entities.ApplicationProperty ap)
        {
            return new ApplicationPropertyResponse(ap.Id, ap.ApplicationId, ap.UserId, ap.Key, ap.Value, ap.IsBlocked, ap.CreatedDate, ap.UpdatedDate);
        }
    }
}
