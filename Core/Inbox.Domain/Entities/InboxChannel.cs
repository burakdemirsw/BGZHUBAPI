using System;
using Domain.Entities.Common;

namespace Inbox.Domain.Entities;

/// <summary>
/// dbo.InboxChannels — firmanın mesaj aldığı hesap (bir Trendyol mağazası, bir web sitesi, bir WhatsApp numarası). Aynı
/// türden birden çok hesap ayrı satırdır; konuşma hangi hesaba geldiyse cevap o hesaptan gider.
/// </summary>
public class InboxChannel : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Konuşmaları okuyan adaptör (InboxCodes.Sources).</summary>
    public string SourceCode { get; set; } = string.Empty;
    /// <summary>Kanalın türü: trendyol, hepsiburada, website… (eklenti kodu, küçük harf).</summary>
    public string ChannelCode { get; set; } = string.Empty;
    /// <summary>Hesabın bağlı olduğu eklenti kaydı; eklentisi yoksa null.</summary>
    public Guid? CompanyExtensionId { get; set; }
    /// <summary>Hesabın kanal türü içinde tekil kimliği (pazaryerinde eklenti kaydı, sitede sohbet penceresi).</summary>
    public string ExternalAccountId { get; set; } = string.Empty;
    /// <summary>Ekranda görünen ad. İlk kayıtta kaynaktan gelir, sonra üzerine yazılmaz.</summary>
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
