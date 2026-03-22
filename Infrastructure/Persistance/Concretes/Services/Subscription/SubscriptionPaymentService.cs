using System;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.SubscriptionPayment;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Subscription
{
    public class SubscriptionPaymentService : ISubscriptionPaymentService
    {
        private readonly ISubscriptionPaymentRepository _repository;

        public SubscriptionPaymentService(ISubscriptionPaymentRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<SubscriptionPaymentResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false)
                .Include(p => p.Company)
                .AsQueryable();

            if (request.CompanyId != Guid.Empty)
            {
                query = query.Where(p => p.CompanyId == request.CompanyId);
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "paymentdate" => request.SortDescending ? query.OrderByDescending(p => p.PaymentDate) : query.OrderBy(p => p.PaymentDate),
                "amount" => request.SortDescending ? query.OrderByDescending(p => p.Amount) : query.OrderBy(p => p.Amount),
                _ => query.OrderByDescending(p => p.PaymentDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<SubscriptionPaymentResponse>.Create(
                items.Select(MapToResponse).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<SubscriptionPaymentResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(p => p.Id == id, tracking: false)
                .Include(p => p.Company)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.SubscriptionPaymentNotFound;

            return MapToResponse(entity);
        }

        public async Task<SubscriptionPaymentResponse> CreateAsync(CreateSubscriptionPaymentRequest request)
        {
            var entity = new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                SubscriptionId = request.SubscriptionId,
                Amount = request.Amount,
                Currency = request.Currency,
                PaymentMethod = request.PaymentMethod,
                PaymentDate = request.PaymentDate,
                IsSuccess = request.IsSuccess,
                ErrorMessage = request.ErrorMessage,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionPaymentNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static SubscriptionPaymentResponse MapToResponse(SubscriptionPayment entity) => new(
            entity.Id,
            entity.CompanyId,
            entity.Company?.Name,
            entity.SubscriptionId,
            entity.Amount,
            entity.Currency,
            entity.PaymentMethod,
            entity.PaymentDate,
            entity.IsSuccess,
            entity.ErrorMessage,
            entity.CreatedDate,
            entity.UpdatedDate);
    }
}
