using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsSyncStates — e-ticaret eklentisi başına elle taramanın kaldığı yer. Tarama penceresi
/// <see cref="LastSyncedDate"/>'ten şimdiye kadardır; tarama başarısız olursa pencere ilerlemez.
/// </summary>
public class OrderSmsSyncState : BaseEntity
{
    public Guid CompanyId { get; set; }

    public Guid SourceCompanyExtensionId { get; set; }

    /// <summary>Son başarılı taramanın pencere sonu (UTC).</summary>
    public DateTime? LastSyncedDate { get; set; }

    public DateTime? LastRunDate { get; set; }

    /// <summary><see cref="Constants.OrderSmsCodes.SyncStatuses"/></summary>
    public byte? LastRunStatus { get; set; }

    public string? LastErrorMessage { get; set; }

    /// <summary>Son taramada okunan sipariş sayısı.</summary>
    public int LastOrderCount { get; set; }
}
