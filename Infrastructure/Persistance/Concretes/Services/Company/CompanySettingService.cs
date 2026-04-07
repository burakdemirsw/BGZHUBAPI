using System;
using System.Threading.Tasks;
using Application.DTOs.Company;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class CompanySettingService : ICompanySettingService
    {
        private readonly ICompanySettingRepository _repository;

        public CompanySettingService(ICompanySettingRepository repository)
        {
            _repository = repository;
        }

        public async Task<CompanySettingResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanySettingNotFound;

            return MapToResponse(entity);
        }

        public async Task<CompanySettingResponse> GetByCompanyIdAsync(Guid companyId)
        {
            var entity = await _repository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.CompanySettingNotFound;

            return MapToResponse(entity);
        }

        public async Task<CompanySettingResponse> CreateAsync(CreateCompanySettingRequest request)
        {
            var exists = await _repository
                .GetWhere(x => x.CompanyId == request.CompanyId, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.CompanySettingAlreadyExists;

            var entity = new CompanySetting
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                IsTwoFactorAuthEnabled = request.IsTwoFactorAuthEnabled,
                IsAutoReplyEnabled = request.IsAutoReplyEnabled,
                IsUseWorkHours = request.IsUseWorkHours,
                WorkHoursStart = request.WorkHoursStart,
                WorkHoursEnd = request.WorkHoursEnd,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateCompanySettingRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanySettingNotFound;

            entity.IsTwoFactorAuthEnabled = request.IsTwoFactorAuthEnabled;
            entity.IsAutoReplyEnabled = request.IsAutoReplyEnabled;
            entity.IsUseWorkHours = request.IsUseWorkHours;
            entity.WorkHoursStart = request.WorkHoursStart;
            entity.WorkHoursEnd = request.WorkHoursEnd;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanySettingNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static CompanySettingResponse MapToResponse(CompanySetting e)
        {
            return new CompanySettingResponse(
                e.Id, e.CompanyId,
                e.IsTwoFactorAuthEnabled, e.IsAutoReplyEnabled,
                e.IsUseWorkHours, e.WorkHoursStart, e.WorkHoursEnd,
                e.CreatedDate, e.UpdatedDate);
        }
    }
}
