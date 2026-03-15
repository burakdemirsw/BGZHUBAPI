using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.RequestStatus;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RequestStatusService : IRequestStatusService
    {
        private readonly IRequestStatusRepository _requestStatusRepository;

        public RequestStatusService(IRequestStatusRepository requestStatusRepository)
        {
            _requestStatusRepository = requestStatusRepository;
        }

        public async Task<List<RequestStatusResponse>> GetAllAsync()
        {
            var statuses = await _requestStatusRepository.GetAll(tracking: false).ToListAsync();
            return statuses.Select(s => MapToResponse(s)).ToList();
        }

        public async Task<RequestStatusResponse> GetByIdAsync(Guid id)
        {
            var status = await _requestStatusRepository.GetByIdAsync(id);
            if (status is null)
                throw AppErrors.RequestStatusNotFound;

            return MapToResponse(status);
        }

        public async Task<RequestStatusResponse> CreateAsync(CreateRequestStatusRequest request)
        {
            var status = new RequestStatus
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _requestStatusRepository.AddAsync(status);
            await _requestStatusRepository.SaveChangesAsync();

            return MapToResponse(status);
        }

        public async Task UpdateAsync(Guid id, UpdateRequestStatusRequest request)
        {
            var status = await _requestStatusRepository.GetByIdAsync(id);
            if (status is null)
                throw AppErrors.RequestStatusNotFound;

            status.Name = request.Name;
            status.Description = request.Description;
            status.IsBlocked = request.IsBlocked;
            status.UpdatedDate = DateTime.UtcNow;

            _requestStatusRepository.Update(status);
            await _requestStatusRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var status = await _requestStatusRepository.GetByIdAsync(id);
            if (status is null)
                throw AppErrors.RequestStatusNotFound;

            _requestStatusRepository.Remove(status);
            await _requestStatusRepository.SaveChangesAsync();
        }

        private static RequestStatusResponse MapToResponse(RequestStatus s)
        {
            return new RequestStatusResponse(
                s.Id, s.Name, s.Description, s.IsBlocked, s.CreatedDate, s.UpdatedDate);
        }
    }
}
