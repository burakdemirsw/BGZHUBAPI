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
        private readonly IIntegrationRepository _integrationRepository;
        private readonly IIntegrationUserRepository _integrationUserRepository;
        private readonly IIntegrationPropertyRepository _integrationPropertyRepository;

        public IntegrationService(
            IIntegrationRepository IntegrationRepository,
            IIntegrationUserRepository IntegrationUserRepository,
            IIntegrationPropertyRepository IntegrationPropertyRepository)
        {
            _integrationRepository = IntegrationRepository;
            _integrationUserRepository = IntegrationUserRepository;
            _integrationPropertyRepository = IntegrationPropertyRepository;
        }

        // ══════════════════════════════════════
        //  APPLICATION
        // ══════════════════════════════════════

        public async Task<List<IntegrationResponse>> GetAllIntegrationsAsync()
        {
            var items = await _integrationRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(a => MapToIntegrationResponse(a)).ToList();
        }

        public async Task<IntegrationResponse> GetIntegrationByIdAsync(Guid id)
        {
            var app = await _integrationRepository.GetByIdAsync(id);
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
                PhotoUrl = request.PhotoUrl,
                IntegrationTypeId = request.IntegrationTypeId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _integrationRepository.AddAsync(app);
            await _integrationRepository.SaveChangesAsync();

            return MapToIntegrationResponse(app);
        }

        public async Task UpdateIntegrationAsync(Guid id, UpdateIntegrationRequest request)
        {
            var app = await _integrationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            app.IntegrationDescription = request.IntegrationDescription;
            app.PhotoUrl = request.PhotoUrl;
            app.IntegrationTypeId = request.IntegrationTypeId;
            app.UpdatedDate = DateTime.UtcNow;

            _integrationRepository.Update(app);
            await _integrationRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationAsync(Guid id)
        {
            var app = await _integrationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            _integrationRepository.Remove(app);
            await _integrationRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  APPLICATION USER
        // ══════════════════════════════════════

        public async Task<List<IntegrationUserResponse>> GetAllIntegrationUsersAsync()
        {
            var items = await _integrationUserRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<IntegrationUserResponse> GetIntegrationUserByIdAsync(Guid id)
        {
            var au = await _integrationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            return MapToIntegrationUserResponse(au);
        }

        public async Task<List<IntegrationUserResponse>> GetIntegrationUsersByIntegrationIdAsync(Guid IntegrationId)
        {
            var items = await _integrationUserRepository
                .GetWhere(au => au.IntegrationId == IntegrationId, tracking: false)
                .ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<List<IntegrationUserResponse>> GetIntegrationUsersByUserIdAsync(Guid userId)
        {
            var items = await _integrationUserRepository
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

            await _integrationUserRepository.AddAsync(au);
            await _integrationUserRepository.SaveChangesAsync();

            return MapToIntegrationUserResponse(au);
        }

        public async Task UpdateIntegrationUserAsync(Guid id, UpdateIntegrationUserRequest request)
        {
            var au = await _integrationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            au.IntegrationId = request.IntegrationId;
            au.UserId = request.UserId;
            au.IsBlocked = request.IsBlocked;
            au.UpdatedDate = DateTime.UtcNow;

            _integrationUserRepository.Update(au);
            await _integrationUserRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationUserAsync(Guid id)
        {
            var au = await _integrationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            _integrationUserRepository.Remove(au);
            await _integrationUserRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  APPLICATION PROPERTY
        // ══════════════════════════════════════

        public async Task<List<IntegrationPropertyResponse>> GetAllIntegrationPropertiesAsync()
        {
            var items = await _integrationPropertyRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<IntegrationPropertyResponse> GetIntegrationPropertyByIdAsync(Guid id)
        {
            var ap = await _integrationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            return MapToIntegrationPropertyResponse(ap);
        }

        public async Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByIntegrationIdAsync(Guid IntegrationId)
        {
            var items = await _integrationPropertyRepository
                .GetWhere(ap => ap.IntegrationId == IntegrationId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByUserIdAsync(Guid userId)
        {
            var items = await _integrationPropertyRepository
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

            await _integrationPropertyRepository.AddAsync(ap);
            await _integrationPropertyRepository.SaveChangesAsync();

            return MapToIntegrationPropertyResponse(ap);
        }

        public async Task UpdateIntegrationPropertyAsync(Guid id, UpdateIntegrationPropertyRequest request)
        {
            var ap = await _integrationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            ap.IntegrationId = request.IntegrationId;
            ap.UserId = request.UserId;
            ap.Key = request.Key;
            ap.Value = request.Value;
            ap.IsBlocked = request.IsBlocked;
            ap.UpdatedDate = DateTime.UtcNow;

            _integrationPropertyRepository.Update(ap);
            await _integrationPropertyRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationPropertyAsync(Guid id)
        {
            var ap = await _integrationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            _integrationPropertyRepository.Remove(ap);
            await _integrationPropertyRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static IntegrationResponse MapToIntegrationResponse(Integration a)
        {
            return new IntegrationResponse(a.Id, a.IntegrationDescription, a.PhotoUrl, a.IntegrationTypeId, a.CreatedDate, a.UpdatedDate);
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
