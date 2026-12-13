#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.NotificationInbox;
using Application.DTOs.PushNotification;
using Application.Helpers;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class NotificationInboxService : INotificationInboxService
    {
        private const int ListSize = 50;
        private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

        private readonly INotificationInboxRepository _repository;

        public NotificationInboxService(INotificationInboxRepository repository)
        {
            _repository = repository;
        }

        /// <inheritdoc />
        public async Task AddAsync(IReadOnlyCollection<Guid> userIds, PushNotificationMessage message, CancellationToken cancellationToken = default)
        {
            var recipients = userIds.Distinct().ToList();
            if (recipients.Count == 0)
                return;

            var now = DateTime.UtcNow;
            var tag = string.IsNullOrWhiteSpace(message.Tag) ? null : message.Tag;
            var items = recipients.Select(userId => new NotificationInboxItem
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Title = WebPushPolicy.Truncate(message.Title, WebPushPolicy.TitleMaxLength),
                Body = string.IsNullOrWhiteSpace(message.Body) ? null : WebPushPolicy.Truncate(message.Body, WebPushPolicy.BodyMaxLength),
                Url = WebPushPolicy.NormalizeUrl(message.Url),
                Tag = tag,
                CreatedDate = now,
                UpdatedDate = now
            }).ToList();

            await _repository.AddRangeAsync(items);
            try
            {
                await _repository.SaveChangesAsync();
            }
            catch
            {
                // Kaydedilemeyen satırlar ortak context'te kalırsa çağıranın sonraki kaydı da başarısız olur
                _repository.RemoveRange(items);
                throw;
            }

            await RemoveReplacedAsync(recipients, items, tag, now - Retention, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<NotificationInboxResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var items = await _repository
                .GetWhere(n => n.UserId == userId, tracking: false)
                .OrderByDescending(n => n.CreatedDate)
                .Take(ListSize)
                .Select(n => new NotificationInboxItemResponse(n.Id, n.Title, n.Body, n.Url, n.IsRead, n.CreatedDate))
                .ToListAsync(cancellationToken);
            var unreadCount = await Unread(userId).CountAsync(cancellationToken);
            return new NotificationInboxResponse(items, unreadCount);
        }

        /// <inheritdoc />
        public Task MarkReadAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            SetReadAsync(Unread(userId).Where(n => n.Id == id), cancellationToken);

        /// <inheritdoc />
        public Task MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default) =>
            SetReadAsync(Unread(userId), cancellationToken);

        private IQueryable<NotificationInboxItem> Unread(Guid userId) =>
            _repository.GetWhere(n => n.UserId == userId && !n.IsRead, tracking: false);

        private static Task SetReadAsync(IQueryable<NotificationInboxItem> items, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            return items.ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadDate, now)
                .SetProperty(n => n.UpdatedDate, now), cancellationToken);
        }

        /// <summary>Alıcıların aynı etiketli okunmamış önceki bildirimlerini ve saklama süresi dolanları siler.</summary>
        private async Task RemoveReplacedAsync(List<Guid> userIds, List<NotificationInboxItem> added, string? tag, DateTime expiredBefore,
            CancellationToken cancellationToken)
        {
            var addedIds = added.Select(n => n.Id).ToList();
            await _repository
                .GetWhere(n => userIds.Contains(n.UserId) && !addedIds.Contains(n.Id)
                    && (n.CreatedDate < expiredBefore || (tag != null && n.Tag == tag && !n.IsRead)), tracking: false)
                .ExecuteDeleteAsync(cancellationToken);
        }
    }
}
