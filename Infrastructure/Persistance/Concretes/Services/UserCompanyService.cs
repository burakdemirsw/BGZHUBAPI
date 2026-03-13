using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.DTOs.UserCompany;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class UserCompanyService : IUserCompanyService
    {
        private readonly IUserCompanyRepository _userCompanyRepository;

        public UserCompanyService(IUserCompanyRepository userCompanyRepository)
        {
            _userCompanyRepository = userCompanyRepository;
        }

        public async Task<List<UserCompanyResponse>> GetAllAsync()
        {
            var items = await _userCompanyRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<UserCompanyResponse> GetByIdAsync(Guid id)
        {
            var company = await _userCompanyRepository.GetByIdAsync(id);
            if (company is null)
                throw AppErrors.CompanyNotFound;

            return MapToResponse(company);
        }

        public async Task<List<UserCompanyResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _userCompanyRepository
                .GetWhere(uc => uc.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<UserCompanyResponse> CreateAsync(CreateUserCompanyRequest request)
        {
            var company = new UserCompany
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationId = request.IntegrationId,
                CompanyName = request.CompanyName,
                TaxNumber = request.TaxNumber,
                TaxOffice = request.TaxOffice,
                TradeRegisterNo = request.TradeRegisterNo,
                MersisNo = request.MersisNo,
                Phone = request.Phone,
                Email = request.Email,
                Website = request.Website,
                CountryId = request.CountryId,
                CityId = request.CityId,
                DistrictId = request.DistrictId,
                Address = request.Address,
                PostalCode = request.PostalCode,
                IsDefault = request.IsDefault,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _userCompanyRepository.AddAsync(company);
            await _userCompanyRepository.SaveChangesAsync();

            return MapToResponse(company);
        }

        public async Task UpdateAsync(Guid id, UpdateUserCompanyRequest request)
        {
            var company = await _userCompanyRepository.GetByIdAsync(id);
            if (company is null)
                throw AppErrors.CompanyNotFound;

            company.CompanyName = request.CompanyName;
            company.TaxNumber = request.TaxNumber;
            company.TaxOffice = request.TaxOffice;
            company.TradeRegisterNo = request.TradeRegisterNo;
            company.MersisNo = request.MersisNo;
            company.Phone = request.Phone;
            company.Email = request.Email;
            company.Website = request.Website;
            company.CountryId = request.CountryId;
            company.CityId = request.CityId;
            company.DistrictId = request.DistrictId;
            company.Address = request.Address;
            company.PostalCode = request.PostalCode;
            company.IsDefault = request.IsDefault;
            company.IsBlocked = request.IsBlocked;
            company.UpdatedDate = DateTime.UtcNow;

            _userCompanyRepository.Update(company);
            await _userCompanyRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var company = await _userCompanyRepository.GetByIdAsync(id);
            if (company is null)
                throw AppErrors.CompanyNotFound;

            _userCompanyRepository.Remove(company);
            await _userCompanyRepository.SaveChangesAsync();
        }

        private static UserCompanyResponse MapToResponse(UserCompany c)
        {
            return new UserCompanyResponse(
                c.Id, c.UserId, c.IntegrationId, c.CompanyName, c.TaxNumber,
                c.TaxOffice, c.TradeRegisterNo, c.MersisNo, c.Phone, c.Email,
                c.Website, c.CountryId, c.CityId, c.DistrictId, c.Address,
                c.PostalCode, c.IsDefault, c.IsBlocked, c.CreatedDate, c.UpdatedDate);
        }
    }
}
