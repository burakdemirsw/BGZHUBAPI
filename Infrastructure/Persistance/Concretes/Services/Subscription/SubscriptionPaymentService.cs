using System;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.Common;
using Application.DTOs.SubscriptionPayment;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Concretes.Services.Billing;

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
                .Include(p => p.Items)
                .AsQueryable();

            if (request.CompanyId != Guid.Empty)
            {
                query = query.Where(p => p.CompanyId == request.CompanyId);
            }

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.Trim();
                query = query.Where(p => p.Company.Name.Contains(searchTerm) || p.Description!.Contains(searchTerm)
                    || p.Items.Any(i => i.ProductCode!.Contains(searchTerm)));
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
                items.Select(SubscriptionPaymentMapper.ToResponse).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<SubscriptionPaymentResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(p => p.Id == id, tracking: false)
                .Include(p => p.Company)
                .Include(p => p.Items)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.SubscriptionPaymentNotFound;

            return SubscriptionPaymentMapper.ToResponse(entity);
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
                Status = request.IsSuccess ? SubscriptionPaymentStatuses.Paid : SubscriptionPaymentStatuses.Failed,
                ErrorMessage = request.ErrorMessage,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return SubscriptionPaymentMapper.ToResponse(entity);
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionPaymentNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }
    }
}
