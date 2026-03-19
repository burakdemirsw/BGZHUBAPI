using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Customer;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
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

        public async Task<List<CustomerResponse>> GetAllAsync()
        {
            var items = await _customerRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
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

        public async Task<CustomerResponse> CreateAsync(CreateCustomerRequest request)
        {
            var customer = new Customer
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                SocialMediaAccountId = request.SocialMediaAccountId,
                PlatformAccountId = request.PlatformAccountId,
                PlatformUsername = request.PlatformUsername,
                PlatformName = request.PlatformName,
                Status = 1, // Active
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
            customer.PlatformAccountId = request.PlatformAccountId;
            customer.PlatformUsername = request.PlatformUsername;
            customer.PlatformName = request.PlatformName;
            customer.Status = request.Status;
            customer.IsBlocked = request.IsBlocked;
            customer.UpdatedDate = DateTime.UtcNow;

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
                c.PlatformAccountId,
                c.PlatformUsername,
                c.PlatformName,
                c.Status,
                c.IsBlocked,
                c.CreatedDate,
                c.UpdatedDate);
        }
    }
}
