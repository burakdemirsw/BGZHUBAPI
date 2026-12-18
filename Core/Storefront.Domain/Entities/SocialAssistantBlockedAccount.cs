using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.SocialAssistantBlockedAccounts — asistanın cevap yazmadığı sosyal medya hesapları (rakip, istenmeyen hesap). Hesap kanaldaki
/// kullanıcı adıyla tutulur (Instagram'da "@" olmadan, küçük harf); bu hesabın mesajları temsilciye kalır.
/// </summary>
public class SocialAssistantBlockedAccount : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Kanal (<see cref="Constants.SocialAssistantCodes.Channels"/>).</summary>
    public string ChannelCode { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    /// <summary>Neden engellendiği (firmanın notu).</summary>
    public string? Note { get; set; }
    public Guid? CreatedUserId { get; set; }
}
