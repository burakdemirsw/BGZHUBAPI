using System;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetteki değişikliği şirketin açık panel ekranlarına anlık iletir (Api katmanında SignalR ile uygulanır).
/// Bildirim gönderilemezse hata fırlatmaz: sohbet bildirim yüzünden bozulmaz, panel kendi yenilemesiyle yakalar.
/// </summary>
public interface IStorefrontChatNotifier
{
    Task NotifyAsync(Guid companyId, StorefrontChatActivityNotification notification);
}
