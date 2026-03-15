using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.RequestCategory;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RequestCategoryService : IRequestCategoryService
    {
        private readonly IRequestCategoryRepository _requestCategoryRepository;

        public RequestCategoryService(IRequestCategoryRepository requestCategoryRepository)
        {
            _requestCategoryRepository = requestCategoryRepository;
        }

        public async Task<List<RequestCategoryResponse>> GetAllAsync()
        {
            var categories = await _requestCategoryRepository.GetAll(tracking: false).ToListAsync();
            return categories.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<RequestCategoryResponse> GetByIdAsync(Guid id)
        {
            var category = await _requestCategoryRepository.GetByIdAsync(id);
            if (category is null)
                throw AppErrors.RequestCategoryNotFound;

            return MapToResponse(category);
        }

        public async Task<RequestCategoryResponse> CreateAsync(CreateRequestCategoryRequest request)
        {
            var category = new RequestCategory
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _requestCategoryRepository.AddAsync(category);
            await _requestCategoryRepository.SaveChangesAsync();

            return MapToResponse(category);
        }

        public async Task UpdateAsync(Guid id, UpdateRequestCategoryRequest request)
        {
            var category = await _requestCategoryRepository.GetByIdAsync(id);
            if (category is null)
                throw AppErrors.RequestCategoryNotFound;

            category.Name = request.Name;
            category.Description = request.Description;
            category.IsBlocked = request.IsBlocked;
            category.UpdatedDate = DateTime.UtcNow;

            _requestCategoryRepository.Update(category);
            await _requestCategoryRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var category = await _requestCategoryRepository.GetByIdAsync(id);
            if (category is null)
                throw AppErrors.RequestCategoryNotFound;

            _requestCategoryRepository.Remove(category);
            await _requestCategoryRepository.SaveChangesAsync();
        }

        private static RequestCategoryResponse MapToResponse(RequestCategory c)
        {
            return new RequestCategoryResponse(
                c.Id, c.Name, c.Description, c.IsBlocked, c.CreatedDate, c.UpdatedDate);
        }
    }
}
