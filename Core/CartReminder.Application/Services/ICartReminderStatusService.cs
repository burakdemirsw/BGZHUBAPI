using System;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>Uygulamanın çalışma durumu (Ayarlar → Durum).</summary>
public interface ICartReminderStatusService
{
    /// <summary>Uygulamanın çalışmaya hazır olup olmadığı, son tarama ve gönderim sayıları.</summary>
    Task<CartReminderStatusResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);
}
