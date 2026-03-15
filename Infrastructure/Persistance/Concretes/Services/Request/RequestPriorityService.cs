using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.RequestPriority;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RequestPriorityService : IRequestPriorityService
    {
        private readonly IRequestPriorityRepository _requestPriorityRepository;

        public RequestPriorityService(IRequestPriorityRepository requestPriorityRepository)
        {
            _requestPriorityRepository = requestPriorityRepository;
        }

        public async Task<List<RequestPriorityResponse>> GetAllAsync()
        {
            var priorities = await _requestPriorityRepository.GetAll(tracking: false).ToListAsync();
            return priorities.Select(p => MapToResponse(p)).ToList();
        }

        public async Task<RequestPriorityResponse> GetByIdAsync(Guid id)
        {
            var priority = await _requestPriorityRepository.GetByIdAsync(id);
            if (priority is null)
                throw AppErrors.RequestPriorityNotFound;

            return MapToResponse(priority);
        }

        public async Task<RequestPriorityResponse> CreateAsync(CreateRequestPriorityRequest request)
        {
            var priority = new RequestPriority
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _requestPriorityRepository.AddAsync(priority);
            await _requestPriorityRepository.SaveChangesAsync();

            return MapToResponse(priority);
        }

        public async Task UpdateAsync(Guid id, UpdateRequestPriorityRequest request)
        {
            var priority = await _requestPriorityRepository.GetByIdAsync(id);
            if (priority is null)
                throw AppErrors.RequestPriorityNotFound;

            priority.Name = request.Name;
            priority.Description = request.Description;
            priority.IsBlocked = request.IsBlocked;
            priority.UpdatedDate = DateTime.UtcNow;

            _requestPriorityRepository.Update(priority);
            await _requestPriorityRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var priority = await _requestPriorityRepository.GetByIdAsync(id);
            if (priority is null)
                throw AppErrors.RequestPriorityNotFound;

            _requestPriorityRepository.Remove(priority);
            await _requestPriorityRepository.SaveChangesAsync();
        }

        private static RequestPriorityResponse MapToResponse(RequestPriority p)
        {
            return new RequestPriorityResponse(
                p.Id, p.Name, p.Description, p.IsBlocked, p.CreatedDate, p.UpdatedDate);
        }
    }
}
