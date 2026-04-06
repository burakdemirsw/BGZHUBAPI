using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class CompanyService : ICompanyService
    {
        private readonly ICompanyRepository _repository;

        public CompanyService(ICompanyRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<CompanyResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetWhere(c => c.Id == request.CompanyId, tracking: false)
                .Include(c => c.Country)
                .Include(c => c.City)
                .Include(c => c.District)
                .Include(c => c.Neighbourhood)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(c =>
                    c.Name.ToLower().Contains(searchTerm) ||
                    (c.TaxNumber != null && c.TaxNumber.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(c => c.Name) : query.OrderBy(c => c.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(c => c.CreatedDate) : query.OrderBy(c => c.CreatedDate),
                _ => query.OrderBy(c => c.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<CompanyResponse>.Create(
                items.Select(c => MapToResponse(c)).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<CompanyResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(c => c.Country)
                .Include(c => c.City)
                .Include(c => c.District)
                .Include(c => c.Neighbourhood)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.CompanyNotFound;

            return MapToResponse(entity);
        }

        public async Task<CompanyResponse> GetByTaxNumberAsync(string taxNumber)
        {
            var entity = await _repository.GetWhere(x => x.TaxNumber == taxNumber, tracking: false)
                .Include(c => c.Country)
                .Include(c => c.City)
                .Include(c => c.District)
                .Include(c => c.Neighbourhood)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.CompanyNotFound;

            return MapToResponse(entity);
        }

        public async Task<CompanyResponse> CreateAsync(CreateCompanyRequest request)
        {
            var entity = new Company
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                TaxNumber = request.TaxNumber,
                TaxOffice = request.TaxOffice,
                TradeRegisterNo = request.TradeRegisterNo,
                MersisNo = request.MersisNo,
                Phone = request.Phone,
                Email = request.Email,
                Website = request.Website,
                LogoUrl = request.LogoUrl,
                CountryId = request.CountryId,
                CityId = request.CityId,
                DistrictId = request.DistrictId,
                NeighbourhoodId = request.NeighbourhoodId,
                Address = request.Address,
                PostalCode = request.PostalCode,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateCompanyRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanyNotFound;

            entity.Name = request.Name;
            entity.TaxNumber = request.TaxNumber;
            entity.TaxOffice = request.TaxOffice;
            entity.TradeRegisterNo = request.TradeRegisterNo;
            entity.MersisNo = request.MersisNo;
            entity.Phone = request.Phone;
            entity.Email = request.Email;
            entity.Website = request.Website;
            entity.LogoUrl = request.LogoUrl;
            entity.CountryId = request.CountryId;
            entity.CityId = request.CityId;
            entity.DistrictId = request.DistrictId;
            entity.NeighbourhoodId = request.NeighbourhoodId;
            entity.Address = request.Address;
            entity.PostalCode = request.PostalCode;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanyNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static CompanyResponse MapToResponse(Company c)
        {
            return new CompanyResponse(
                c.Id, c.Name, c.TaxNumber, c.TaxOffice, c.TradeRegisterNo, c.MersisNo,
                c.Phone, c.Email, c.Website, c.LogoUrl,
                c.CountryId, c.Country?.Name,
                c.CityId, c.City?.Name,
                c.DistrictId, c.District?.Name,
                c.NeighbourhoodId, c.Neighbourhood?.Name,
                c.Address, c.PostalCode, c.IsBlocked,
                c.CreatedDate, c.UpdatedDate);
        }
    }
}
