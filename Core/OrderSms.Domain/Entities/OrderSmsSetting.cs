using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsSettings — şirket başına tek satır: modül açık mı, siparişler hangi e-ticaret eklentisinden okunur,
/// SMS hangi terminalden (Telsam, NetGSM) gider.
/// </summary>
public class OrderSmsSetting : BaseEntity
{
    public Guid CompanyId { get; set; }

    public bool IsEnabled { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — siparişlerin okunduğu e-ticaret sitesi (website kategorisi).</summary>
    public Guid? SourceCompanyExtensionId { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — SMS terminali (santral kategorisi).</summary>
    public Guid? SmsCompanyExtensionId { get; set; }

    /// <summary>
    /// Modülün son açıldığı an (UTC). İlk tarama buradan başlar: açılmadan önceki siparişlere toplu SMS gitmez.
    /// </summary>
    public DateTime? ActivatedDate { get; set; }

    public Guid? CreatedUserId { get; set; }

    public Guid? LastUpdatedUserId { get; set; }
}
