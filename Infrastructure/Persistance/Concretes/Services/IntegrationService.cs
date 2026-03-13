using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Integration;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class IntegrationService : IIntegrationService
    {
        private readonly IIntegrationRepository _applicationRepository;
        private readonly IIntegrationUserRepository _applicationUserRepository;
        private readonly IIntegrationPropertyRepository _applicationPropertyRepository;

        public IntegrationService(
            IIntegrationRepository IntegrationRepository,
            IIntegrationUserRepository IntegrationUserRepository,
            IIntegrationPropertyRepository IntegrationPropertyRepository)
        {
            _applicationRepository = IntegrationRepository;
            _applicationUserRepository = IntegrationUserRepository;
            _applicationPropertyRepository = IntegrationPropertyRepository;
        }

        // ══════════════════════════════════════
        //  APPLICATION
        // ══════════════════════════════════════

        public async Task<List<IntegrationResponse>> GetAllIntegrationsAsync()
        {
            var items = await _applicationRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(a => MapToIntegrationResponse(a)).ToList();
        }

        public async Task<IntegrationResponse> GetIntegrationByIdAsync(Guid id)
        {
            var app = await _applicationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            return MapToIntegrationResponse(app);
        }

        public async Task<IntegrationResponse> CreateIntegrationAsync(CreateIntegrationRequest request)
        {
            var app = new Integration
            {
                Id = Guid.NewGuid(),
                IntegrationDescription = request.IntegrationDescription,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _applicationRepository.AddAsync(app);
            await _applicationRepository.SaveChangesAsync();

            return MapToIntegrationResponse(app);
        }

        public async Task UpdateIntegrationAsync(Guid id, UpdateIntegrationRequest request)
        {
            var app = await _applicationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            app.IntegrationDescription = request.IntegrationDescription;
            app.UpdatedDate = DateTime.UtcNow;

            _applicationRepository.Update(app);
            await _applicationRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationAsync(Guid id)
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

        public async Task<List<IntegrationUserResponse>> GetAllIntegrationUsersAsync()
        {
            var items = await _applicationUserRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<IntegrationUserResponse> GetIntegrationUserByIdAsync(Guid id)
        {
            var au = await _applicationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            return MapToIntegrationUserResponse(au);
        }

        public async Task<List<IntegrationUserResponse>> GetIntegrationUsersByIntegrationIdAsync(Guid IntegrationId)
        {
            var items = await _applicationUserRepository
                .GetWhere(au => au.IntegrationId == IntegrationId, tracking: false)
                .ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<List<IntegrationUserResponse>> GetIntegrationUsersByUserIdAsync(Guid userId)
        {
            var items = await _applicationUserRepository
                .GetWhere(au => au.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<IntegrationUserResponse> CreateIntegrationUserAsync(CreateIntegrationUserRequest request)
        {
            var au = new IntegrationUser
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                UserId = request.UserId,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _applicationUserRepository.AddAsync(au);
            await _applicationUserRepository.SaveChangesAsync();

            return MapToIntegrationUserResponse(au);
        }

        public async Task UpdateIntegrationUserAsync(Guid id, UpdateIntegrationUserRequest request)
        {
            var au = await _applicationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            au.IntegrationId = request.IntegrationId;
            au.UserId = request.UserId;
            au.IsBlocked = request.IsBlocked;
            au.UpdatedDate = DateTime.UtcNow;

            _applicationUserRepository.Update(au);
            await _applicationUserRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationUserAsync(Guid id)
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

        public async Task<List<IntegrationPropertyResponse>> GetAllIntegrationPropertiesAsync()
        {
            var items = await _applicationPropertyRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<IntegrationPropertyResponse> GetIntegrationPropertyByIdAsync(Guid id)
        {
            var ap = await _applicationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            return MapToIntegrationPropertyResponse(ap);
        }

        public async Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByIntegrationIdAsync(Guid IntegrationId)
        {
            var items = await _applicationPropertyRepository
                .GetWhere(ap => ap.IntegrationId == IntegrationId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByUserIdAsync(Guid userId)
        {
            var items = await _applicationPropertyRepository
                .GetWhere(ap => ap.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<IntegrationPropertyResponse> CreateIntegrationPropertyAsync(CreateIntegrationPropertyRequest request)
        {
            var ap = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                UserId = request.UserId,
                Key = request.Key,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _applicationPropertyRepository.AddAsync(ap);
            await _applicationPropertyRepository.SaveChangesAsync();

            return MapToIntegrationPropertyResponse(ap);
        }

        public async Task UpdateIntegrationPropertyAsync(Guid id, UpdateIntegrationPropertyRequest request)
        {
            var ap = await _applicationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            ap.IntegrationId = request.IntegrationId;
            ap.UserId = request.UserId;
            ap.Key = request.Key;
            ap.Value = request.Value;
            ap.IsBlocked = request.IsBlocked;
            ap.UpdatedDate = DateTime.UtcNow;

            _applicationPropertyRepository.Update(ap);
            await _applicationPropertyRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationPropertyAsync(Guid id)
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

        private static IntegrationResponse MapToIntegrationResponse(Integration a)
        {
            return new IntegrationResponse(a.Id, a.IntegrationDescription, a.CreatedDate, a.UpdatedDate);
        }

        private static IntegrationUserResponse MapToIntegrationUserResponse(IntegrationUser au)
        {
            return new IntegrationUserResponse(au.Id, au.IntegrationId, au.UserId, au.IsBlocked, au.CreatedDate, au.UpdatedDate);
        }

        private static IntegrationPropertyResponse MapToIntegrationPropertyResponse(IntegrationProperty ap)
        {
            return new IntegrationPropertyResponse(ap.Id, ap.IntegrationId, ap.UserId, ap.Key, ap.Value, ap.IsBlocked, ap.CreatedDate, ap.UpdatedDate);
        }
    }
}
