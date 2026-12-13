using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Inbox.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Api.Hubs;

/// <summary>
/// Mesaj Merkezi ekranının canlı bildirimleri (/hubs/inbox). Bağlanan kullanıcı şirketinin grubuna alınır; değişen konuşmanın
/// kimliği "InboxActivity" olayıyla gelir, mesaj metni gelmez (kullanıcı o kanalı göremiyor olabilir). Ekran konuşmayı
/// yetkisiyle yeniden okur. İstemci hub'a bir şey göndermez.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
public class InboxHub(IInboxService inboxService) : Hub
{
    public const string ActivityEvent = "InboxActivity";

    /// <summary>Şirketin bildirim grubu.</summary>
    public static string CompanyGroup(Guid companyId) => $"inbox_{companyId}";

    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && await inboxService.GetCompanyIdAsync(userId, Context.ConnectionAborted) is { } companyId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, CompanyGroup(companyId));
        }

        await base.OnConnectedAsync();
    }
}
