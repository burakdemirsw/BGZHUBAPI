using System;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// Her hatırlatmayı kendi DI kapsamında gönderir: kaydın veritabanındaki güncel hâli okunur, bir gönderimin hatası ötekilere karışmaz.
/// </summary>
public sealed class CartReminderSendRunner(IServiceScopeFactory scopeFactory)
{
    /// <inheritdoc cref="CartReminderSender.SendAsync"/>
    public async Task<CartReminderMessage?> SendAsync(Guid messageId, CartReminderTarget target, bool isManual, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CartReminderSender>().SendAsync(messageId, target, isManual, cancellationToken);
    }
}
