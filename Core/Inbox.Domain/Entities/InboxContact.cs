using System;
using Domain.Entities.Common;

namespace Inbox.Domain.Entities;

/// <summary>
/// dbo.InboxContacts — firmaya yazan kişi. Kanallardaki hesapları <see cref="InboxContactIdentity"/>'dedir; kişinin diğer
/// konuşmaları bununla bulunur. Kimliği belli olmayan kişi (adını yazmamış ziyaretçi) için kayıt açılmaz.
/// </summary>
public class InboxContact : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string? DisplayName { get; set; }
    public string? Phone { get; set; }
    /// <summary>dbo.StorefrontCustomers.Id; site sohbetinden kaydolan müşteri değilse null.</summary>
    public Guid? StorefrontCustomerId { get; set; }
}

/// <summary>dbo.InboxContactIdentities — kişinin bir kanaldaki hesabı (pazaryeri müşteri numarası, site müşterisi, telefon).</summary>
public class InboxContactIdentity : BaseEntity
{
    public Guid ContactId { get; set; }
    public Guid ChannelId { get; set; }
    /// <summary>Kişinin kanaldaki kimliği; kanal içinde tekildir.</summary>
    public string ExternalUserId { get; set; } = string.Empty;
    /// <summary>Kimlik kanal tarafından doğrulanmış mı (ziyaretçinin kendi yazdığı telefon doğrulanmamıştır).</summary>
    public bool IsVerified { get; set; }

    public virtual InboxContact? Contact { get; set; }
}
