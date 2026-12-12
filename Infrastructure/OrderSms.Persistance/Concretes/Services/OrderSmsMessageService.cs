using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Entities;
using OrderSms.Persistance.Concretes.Services.Common;

namespace OrderSms.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OrderSmsMessageService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsMessage> messageRepository) : IOrderSmsMessageService
{
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<PagedResult<OrderSmsMessageResponse>> GetPagedAsync(Guid userId, OrderSmsMessagePagedRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        var query = messageRepository.GetWhere(m => m.CompanyId == companyId, tracking: false);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(m => m.OrderNumber.Contains(term) || (m.CustomerName != null && m.CustomerName.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(request.OrderStatusCode))
        {
            var orderStatusCode = request.OrderStatusCode.Trim();
            query = query.Where(m => m.ProviderStatusCode == orderStatusCode);
        }

        if (request.StatusCode is { } statusCode)
            query = query.Where(m => m.StatusCode == statusCode);

        // Panel günleri Türkiye saatiyle seçer; kayıtlar UTC tutulur. Bitiş günü dahildir.
        if (request.StartDate is { } startDate)
        {
            var startUtc = OrderSmsTime.TurkeyToUtc(startDate.Date);
            query = query.Where(m => m.CreatedDate >= startUtc);
        }

        if (request.EndDate is { } endDate)
        {
            var endUtc = OrderSmsTime.TurkeyToUtc(endDate.Date.AddDays(1));
            query = query.Where(m => m.CreatedDate < endUtc);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(m => m.CreatedDate)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return PagedResult<OrderSmsMessageResponse>.Create(
            rows.Select(OrderSmsMessageMapper.ToResponse).ToList(),
            pageNumber,
            pageSize,
            totalCount);
    }
}
