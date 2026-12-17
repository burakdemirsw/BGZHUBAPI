using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Storefront.Application.Services;

namespace Api.Hubs;

/// <summary>
/// Web Sitesi AI Asistanı Sohbetler ekranının canlı bildirimleri (/hubs/storefront-chat). Bağlanan panel kullanıcısı
/// şirketinin grubuna alınır; sohbete yazılan her mesaj ve durum değişikliği "StorefrontChatActivity" olayıyla gelir.
/// İstemci hub'a bir şey göndermez; şirket token'daki kullanıcıdan çözülür.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
public class StorefrontChatHub(IStorefrontConversationService conversationService) : Hub
{
    public const string ActivityEvent = "StorefrontChatActivity";

    /// <summary>Şirketin sohbet bildirim grubu.</summary>
    public static string CompanyGroup(Guid companyId) => $"storefront_{companyId}";

    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && await conversationService.GetCompanyIdAsync(userId, Context.ConnectionAborted) is { } companyId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, CompanyGroup(companyId));
        }

        await base.OnConnectedAsync();
    }
}
