using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontTransferFollowUps — sohbetten havale / EFT ile verilen siparişin ödeme takibi (sipariş başına tek kayıt).
/// Ödeme mağazanın sitesinde onaylanınca ziyaretçiye bildirilir, gecikirse bir kez hatırlatılır.
/// </summary>
public class StorefrontTransferFollowUp : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public Guid OrderId { get; set; }
    public Guid SessionId { get; set; }
    /// <summary>StorefrontCodes.TransferFollowUpStatuses</summary>
    public byte StatusCode { get; set; }
    /// <summary>Siparişe siteden bir sonraki bakış; sitenin bildirimi gelince öne alınır.</summary>
    public DateTime NextCheckDate { get; set; }
    /// <summary>Müşteri sitede havale bildirimi yaptı; doluysa hatırlatma gönderilmez.</summary>
    public DateTime? TransferNoticeDate { get; set; }
    public DateTime? ReminderDate { get; set; }
    public DateTime? PaidDate { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime ExpireDate { get; set; }
}
