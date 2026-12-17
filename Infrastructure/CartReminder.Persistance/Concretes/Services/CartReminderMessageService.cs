using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using CartReminder.Application.DTOs;
using CartReminder.Application.Repositories;
using CartReminder.Application.Services;
using CartReminder.Domain.Entities;
using CartReminder.Persistance.Concretes.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace CartReminder.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class CartReminderMessageService(
    ICartReminderReferenceRepository referenceRepository,
    ICartReminderRepository<CartReminderMessage> messageRepository) : ICartReminderMessageService
{
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<PagedResult<CartReminderMessageResponse>> GetPagedAsync(Guid userId, CartReminderMessagePagedRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        var query = messageRepository.GetWhere(m => m.CompanyId == companyId, tracking: false);

        if (CartReminderText.TrimToNull(request.SearchTerm) is { } term)
            query = query.Where(m => (m.DisplayNumber != null && m.DisplayNumber.Contains(term))
                                     || (m.CustomerName != null && m.CustomerName.Contains(term))
                                     || (m.VoucherCode != null && m.VoucherCode.Contains(term)));

        if (request.StatusCode is { } statusCode)
            query = query.Where(m => m.StatusCode == statusCode);

        // Panel günleri Türkiye saatiyle seçer; kayıtlar UTC tutulur. Bitiş günü dahildir.
        if (request.StartDate is { } startDate)
        {
            var startUtc = CartReminderTime.TurkeyToUtc(startDate.Date);
            query = query.Where(m => m.CreatedDate >= startUtc);
        }

        if (request.EndDate is { } endDate)
        {
            var endUtc = CartReminderTime.TurkeyToUtc(endDate.Date.AddDays(1));
            query = query.Where(m => m.CreatedDate < endUtc);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(m => m.CreatedDate)
            .ThenBy(m => m.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return PagedResult<CartReminderMessageResponse>.Create(
            rows.Select(CartReminderMessageMapper.ToResponse).ToList(), pageNumber, pageSize, totalCount);
    }
}
