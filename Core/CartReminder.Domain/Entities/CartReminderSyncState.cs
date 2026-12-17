using System;
using Domain.Entities.Common;

namespace CartReminder.Domain.Entities;

/// <summary>
/// dbo.CartReminderSyncStates — sitenin ödemesiz sipariş taramasının kaldığı yer, site başına tek satır. Site okunamazsa
/// <see cref="LastScannedDate"/> ilerlemez; o aradaki siparişler sonraki turda okunur.
/// </summary>
public class CartReminderSyncState : BaseEntity
{
    public Guid CompanyId { get; set; }

    public Guid SourceCompanyExtensionId { get; set; }

    /// <summary>Bu ana kadar (UTC) verilmiş siparişlere bakıldı.</summary>
    public DateTime? LastScannedDate { get; set; }

    public DateTime? LastRunDate { get; set; }

    /// <summary><see cref="Constants.CartReminderCodes.SyncStatuses"/></summary>
    public byte? LastRunStatus { get; set; }

    public string? LastErrorMessage { get; set; }
}
