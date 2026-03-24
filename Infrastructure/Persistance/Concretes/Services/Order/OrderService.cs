using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Order;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _repository;

        public OrderService(IOrderRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<Order>> GetAllAsync()
        {
            return await _repository.GetAll(tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.PaymentType)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<Order?> GetByIdAsync(Guid id)
        {
            return await _repository.GetWhere(x => x.Id == id, tracking: false)
                .Include(o => o.IntegrationUser)
                .Include(o => o.Company)
                .Include(o => o.OrderStatus)
                .Include(o => o.PaymentType)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.OrderPayments)
                .Include(o => o.Address)
                .Include(o => o.Customer)
                .FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<Order>> GetByIntegrationUserIdAsync(Guid integrationUserId)
        {
            return await _repository.GetWhere(x => x.IntegrationUserId == integrationUserId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<IEnumerable<Order>> GetByCompanyIdAsync(Guid companyId)
        {
            return await _repository.GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<PagedResult<OrderWithCustomerResponse>> GetByCompanyIdPagedAsync(Guid companyId, OrderFilterRequest filter)
        {
            var query = _repository.GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.PaymentType)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.OrderPayments)
                    .ThenInclude(op => op.PaymentType)
                .Include(o => o.OrderPayments)
                    .ThenInclude(op => op.PaymentStatus)
                .Include(o => o.Address)
                .AsQueryable();

            // Filtreleme
            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                var searchTerm = filter.SearchTerm.ToLowerInvariant();
                query = query.Where(o =>
                    (o.IntegrationOrderNo != null && o.IntegrationOrderNo.ToLower().Contains(searchTerm)) ||
                    (o.IntegrationOrderId != null && o.IntegrationOrderId.ToLower().Contains(searchTerm)) ||
                    (o.Customer != null && o.Customer.PlatformUsername.ToLower().Contains(searchTerm)));
            }

            if (filter.OrderStatusId.HasValue)
                query = query.Where(o => o.OrderStatusId == filter.OrderStatusId.Value);

            if (filter.PaymentTypeId.HasValue)
                query = query.Where(o => o.PaymentTypeId == filter.PaymentTypeId.Value);

            if (filter.CustomerId.HasValue)
                query = query.Where(o => o.CustomerId == filter.CustomerId.Value);

            if (filter.UserId.HasValue)
                query = query.Where(o => o.UserId == filter.UserId.Value);

            if (filter.StartDate.HasValue)
                query = query.Where(o => o.OrderDate >= filter.StartDate.Value);

            if (filter.EndDate.HasValue)
                query = query.Where(o => o.OrderDate <= filter.EndDate.Value);

            if (filter.IsCompleted.HasValue)
                query = query.Where(o => o.IsCompleted == filter.IsCompleted.Value);

            if (filter.IsCancel.HasValue)
                query = query.Where(o => o.IsCancel == filter.IsCancel.Value);

            // Toplam sayı
            var totalCount = await query.CountAsync();

            // Sıralama
            query = filter.SortBy?.ToLowerInvariant() switch
            {
                "orderdate" => filter.SortDescending ? query.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.OrderTime) : query.OrderBy(o => o.OrderDate).ThenBy(o => o.OrderTime),
                "customername" => filter.SortDescending ? query.OrderByDescending(o => o.Customer!.PlatformUsername) : query.OrderBy(o => o.Customer!.PlatformUsername),
                "status" => filter.SortDescending ? query.OrderByDescending(o => o.OrderStatus!.Name) : query.OrderBy(o => o.OrderStatus!.Name),
                "totalamount" => filter.SortDescending ? query.OrderByDescending(o => o.OrderItems.Sum(i => i.TotalPrice)) : query.OrderBy(o => o.OrderItems.Sum(i => i.TotalPrice)),
                _ => query.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.OrderTime)
            };

            // Sayfalama
            var items = await query
                .Skip((filter.PageNumber - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync();

            var responses = items.Select(MapToOrderWithCustomerResponse).ToList();

            return PagedResult<OrderWithCustomerResponse>.Create(responses, filter.PageNumber, filter.PageSize, totalCount);
        }

        private static OrderWithCustomerResponse MapToOrderWithCustomerResponse(Order o)
        {
            return new OrderWithCustomerResponse(
                o.Id,
                o.IntegrationOrderNo,
                o.IntegrationOrderId,
                o.OrderDate,
                o.OrderTime,
                o.Description,
                o.CurrencyCode,
                o.IsCompleted,
                o.IsCancel,
                o.IsCreatedByAgent,
                o.OrderItems?.Count ?? 0,
                o.OrderItems?.Sum(i => i.TotalPrice) ?? 0,
                o.OrderStatus is not null ? new OrderStatusSummary(o.OrderStatus.Id, o.OrderStatus.Name) : null,
                o.PaymentType is not null ? new PaymentTypeSummary(o.PaymentType.Id, o.PaymentType.Name) : null,
                o.Customer is not null ? new OrderCustomerSummary(
                    o.Customer.Id,
                    o.Customer.PlatformAccountId,
                    o.Customer.PlatformUsername,
                    o.Customer.PlatformName,
                    o.Customer.IsBlocked) : null,
                o.OrderItems?.Select(oi => new OrderItemSummary(
                    oi.Id,
                    oi.ProductId,
                    oi.Product?.Name,
                    oi.Product?.ImageUrl,
                    oi.Quantity,
                    oi.UnitPrice,
                    oi.DiscountRate,
                    oi.DiscountTotal,
                    oi.TaxRate,
                    oi.TaxTotal,
                    oi.TotalPrice)).ToList() ?? [],
                o.OrderPayments?.Select(op => new OrderPaymentSummary(
                    op.Id,
                    op.PaymentTypeId,
                    op.PaymentType?.Name,
                    op.PaymentStatusId,
                    op.PaymentStatus?.Name,
                    op.Amount,
                    op.CurrencyCode,
                    op.ReferenceNo,
                    op.PaymentDate)).ToList() ?? [],
                o.Address is not null ? new OrderAddressSummary(
                    o.Address.Id,
                    o.Address.AddressLine,
                    o.Address.PostalCode,
                    o.Address.IsDefault) : null);
        }

        public async Task<IEnumerable<Order>> GetByUserIdAsync(Guid userId)
        {
            return await _repository.GetWhere(x => x.UserId == userId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<IEnumerable<Order>> GetByCustomerIdAsync(Guid customerId)
        {
            return await _repository.GetWhere(x => x.CustomerId == customerId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<IEnumerable<Order>> GetByStatusAsync(Guid statusId)
        {
            return await _repository.GetWhere(x => x.OrderStatusId == statusId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderTime)
                .ToListAsync();
        }

        public async Task<Order> CreateAsync(Order entity)
        {
            entity.Id = Guid.NewGuid();
            entity.CreatedDate = DateTime.Now;
            entity.UpdatedDate = DateTime.Now;
            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task<Order> UpdateAsync(Order entity)
        {
            entity.UpdatedDate = DateTime.Now;
            _repository.Update(entity);
            await _repository.SaveChangesAsync();
            return entity;
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetSingleAsync(x => x.Id == id);
            if (entity != null)
            {
                _repository.Remove(entity);
                await _repository.SaveChangesAsync();
            }
        }
    }
}
