using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Customer;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class CustomerService : ICustomerService
    {
        private readonly ICustomerRepository _customerRepository;

        public CustomerService(ICustomerRepository customerRepository)
        {
            _customerRepository = customerRepository;
        }

        public async Task<PagedResult<CustomerDetailResponse>> GetPagedAsync(PaginationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (request.CompanyId == Guid.Empty)
            {
                throw AppErrors.CompanyNotFound;
            }

            var query = _customerRepository.GetAll(tracking: false)
                .Where(c => c.CompanyId == request.CompanyId)
                .Include(c => c.User)
                .Include(c => c.SocialMediaAccount)
                .Include(c => c.Company)
                .Include(c => c.Addresses)
                .Include(c => c.Contacts)
                .Include(c => c.Descriptions)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(c =>
                    c.PlatformUsername.ToLower().Contains(searchTerm) ||
                    c.PlatformName.ToLower().Contains(searchTerm) ||
                    c.PlatformAccountId.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "platformusername" => request.SortDescending ? query.OrderByDescending(c => c.PlatformUsername) : query.OrderBy(c => c.PlatformUsername),
                "platformname" => request.SortDescending ? query.OrderByDescending(c => c.PlatformName) : query.OrderBy(c => c.PlatformName),
                "createddate" => request.SortDescending ? query.OrderByDescending(c => c.CreatedDate) : query.OrderBy(c => c.CreatedDate),
                _ => query.OrderByDescending(c => c.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            var responses = items.Select(c => MapToDetailResponse(c)).ToList();

            return PagedResult<CustomerDetailResponse>.Create(responses, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<CustomerResponse> GetByIdAsync(Guid id)
        {
            var customer = await _customerRepository.GetByIdAsync(id);
            if (customer is null)
                throw AppErrors.CustomerNotFound;

            return MapToResponse(customer);
        }

        public async Task<List<CustomerResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _customerRepository
                .GetWhere(c => c.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<List<CustomerResponse>> GetBySocialMediaAccountIdAsync(Guid accountId)
        {
            var items = await _customerRepository
                .GetWhere(c => c.SocialMediaAccountId == accountId, tracking: false)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<PagedResult<CustomerDetailResponse>> GetByCompanyIdAsync(Guid companyId, CustomerFilterRequest filter)
        {
            var query = _customerRepository
                .GetWhere(c => c.CompanyId == companyId, tracking: false)
                .Include(c => c.User)
                .Include(c => c.SocialMediaAccount)
                .Include(c => c.Company)
                .Include(c => c.Addresses)
                .Include(c => c.Contacts)
                .Include(c => c.Descriptions)
                .AsQueryable();

            // Filtreleme
            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                var searchTerm = filter.SearchTerm.ToLowerInvariant();
                query = query.Where(c =>
                    c.PlatformUsername.ToLower().Contains(searchTerm) ||
                    c.PlatformName.ToLower().Contains(searchTerm) ||
                    c.PlatformAccountId.ToLower().Contains(searchTerm));
            }

            if (!string.IsNullOrWhiteSpace(filter.PlatformName))
                query = query.Where(c => c.PlatformName == filter.PlatformName);

            if (filter.Status.HasValue)
                query = query.Where(c => c.Status == filter.Status.Value);

            if (filter.IsBlocked.HasValue)
                query = query.Where(c => c.IsBlocked == filter.IsBlocked.Value);

            if (filter.UserId.HasValue)
                query = query.Where(c => c.UserId == filter.UserId.Value);

            if (filter.SocialMediaAccountId.HasValue)
                query = query.Where(c => c.SocialMediaAccountId == filter.SocialMediaAccountId.Value);

            // Toplam sayı
            var totalCount = await query.CountAsync();

            // Sıralama
            query = filter.SortBy?.ToLowerInvariant() switch
            {
                "platformusername" => filter.SortDescending ? query.OrderByDescending(c => c.PlatformUsername) : query.OrderBy(c => c.PlatformUsername),
                "platformname" => filter.SortDescending ? query.OrderByDescending(c => c.PlatformName) : query.OrderBy(c => c.PlatformName),
                "createddate" => filter.SortDescending ? query.OrderByDescending(c => c.CreatedDate) : query.OrderBy(c => c.CreatedDate),
                _ => query.OrderByDescending(c => c.CreatedDate)
            };

            // Sayfalama
            var items = await query
                .Skip((filter.PageNumber - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync();

            var responses = items.Select(c => MapToDetailResponse(c)).ToList();

            return PagedResult<CustomerDetailResponse>.Create(responses, filter.PageNumber, filter.PageSize, totalCount);
        }

        public async Task<List<CustomerDetailResponse>> GetTestCustomersByCompanyIdAsync(Guid companyId)
        {
            var items = await _customerRepository
                .GetWhere(c => c.CompanyId == companyId && c.CustomerTypeId == CustomerTypeDefaults.Test, tracking: false)
                .Include(c => c.User)
                .Include(c => c.SocialMediaAccount)
                .Include(c => c.Company)
                .Include(c => c.Addresses)
                .Include(c => c.Contacts)
                .Include(c => c.Descriptions)
                .OrderByDescending(c => c.CreatedDate)
                .ToListAsync();

            return items.Select(c => MapToDetailResponse(c)).ToList();
        }

        public async Task<CustomerResponse> CreateAsync(CreateCustomerRequest request)
        {
            var customer = new Customer
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                SocialMediaAccountId = request.SocialMediaAccountId,
                CompanyId = request.CompanyId,
                PlatformAccountId = request.PlatformAccountId,
                PlatformUsername = request.PlatformUsername,
                PlatformName = request.PlatformName,
                Status = 1, // Active
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _customerRepository.AddAsync(customer);
            await _customerRepository.SaveChangesAsync();

            return MapToResponse(customer);
        }

        public async Task UpdateAsync(Guid id, UpdateCustomerRequest request)
        {
            var customer = await _customerRepository.GetByIdAsync(id);
            if (customer is null)
                throw AppErrors.CustomerNotFound;

            customer.UserId = request.UserId;
            customer.SocialMediaAccountId = request.SocialMediaAccountId;
            customer.CompanyId = request.CompanyId;
            customer.PlatformAccountId = request.PlatformAccountId;
            customer.PlatformUsername = request.PlatformUsername;
            customer.PlatformName = request.PlatformName;
            customer.Status = request.Status;
            customer.IsBlocked = request.IsBlocked;
            customer.UpdatedDate = DateTime.Now;

            _customerRepository.Update(customer);
            await _customerRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var customer = await _customerRepository.GetByIdAsync(id);
            if (customer is null)
                throw AppErrors.CustomerNotFound;

            _customerRepository.Remove(customer);
            await _customerRepository.SaveChangesAsync();
        }

        private static CustomerResponse MapToResponse(Customer c)
        {
            return new CustomerResponse(
                c.Id,
                c.UserId,
                c.SocialMediaAccountId,
                c.CompanyId,
                c.PlatformAccountId,
                c.PlatformUsername,
                c.PlatformName,
                c.Status,
                c.IsBlocked,
                c.CreatedDate,
                c.UpdatedDate);
        }

        private static CustomerDetailResponse MapToDetailResponse(Customer c)
        {
            return new CustomerDetailResponse(
                c.Id,
                c.UserId,
                c.SocialMediaAccountId,
                c.CompanyId,
                c.PlatformAccountId,
                c.PlatformUsername,
                c.PlatformName,
                c.Status,
                c.IsBlocked,
                c.CreatedDate,
                c.UpdatedDate,
                c.User is not null ? new UserSummary(c.User.Id, c.User.Name, c.User.LastName, c.User.Email) : null,
                c.SocialMediaAccount is not null ? new SocialMediaAccountSummary(c.SocialMediaAccount.Id, c.SocialMediaAccount.Name, null) : null,
                c.Company is not null ? new CompanySummary(c.Company.Id, c.Company.Name) : null,
                c.Addresses.Select(a => new CustomerAddressSummary(a.Id, a.AddressLine, a.PostalCode, a.IsDefault, a.IsBlocked)).ToList(),
                c.Contacts.Select(ct => new CustomerContactSummary(ct.Id, ct.ContactTypeId, ct.Value, ct.IsDefault, ct.IsBlocked)).ToList(),
                c.Descriptions.Select(d => new CustomerDescriptionSummary(d.Id, d.LangCode, d.FirstName, d.LastName, d.Description, d.TaxNumber, d.TaxOfficeCode, d.IsIndividualCustomer, d.IdentityNumber)).ToList());
        }
    }
}
