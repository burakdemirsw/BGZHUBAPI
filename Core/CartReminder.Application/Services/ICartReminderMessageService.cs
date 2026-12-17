using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>Hatırlatma kayıtlarının listesi.</summary>
public interface ICartReminderMessageService
{
    Task<PagedResult<CartReminderMessageResponse>> GetPagedAsync(Guid userId, CartReminderMessagePagedRequest request, CancellationToken cancellationToken = default);
}
