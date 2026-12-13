using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Kullanıcının açık sayfalarına listesine yeni bildirim eklendiğini haber verir (zil simgesi yenilenir). Bildirimin
    /// içeriği gönderilmez, sayfa kendi listesini API'den okur.
    /// </summary>
    public interface INotificationInboxNotifier
    {
        Task NotifyAsync(IReadOnlyCollection<Guid> userIds);
    }
}
