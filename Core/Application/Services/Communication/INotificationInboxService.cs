#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.NotificationInbox;
using Application.DTOs.PushNotification;

namespace Application.Services
{
    /// <summary>
    /// Kullanıcının uygulama içindeki bildirim listesi (zil simgesi). Kayıtları <see cref="IPushNotificationPublisher"/>
    /// yazar: her bildirim, cihazında bildirim açık olmasa da bütün alıcıların listesine girer.
    /// </summary>
    public interface INotificationInboxService
    {
        /// <summary>
        /// Bildirimi alıcıların listesine ekler; aynı etiketli okunmamış önceki bildirimin yerine geçer. Süresi dolan eski
        /// bildirimler bu sırada silinir.
        /// </summary>
        Task AddAsync(IReadOnlyCollection<Guid> userIds, PushNotificationMessage message, CancellationToken cancellationToken = default);

        Task<NotificationInboxResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Kullanıcının kendi bildirimini okundu yapar; kayıt yoksa (yerine yenisi geldiyse) bir şey yapmaz.</summary>
        Task MarkReadAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

        Task MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default);
    }
}
