using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCartReminders — siparişe dönmeyen sepetin hatırlatma SMS'i (sepet başına tek kayıt; bir kez gönderilir).
/// SMS'teki bağlantı <see cref="CodeHash"/> ile tanınır ve ziyaretçiyi sepetine döndürür.
/// </summary>
public class StorefrontCartReminder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CartId { get; set; }
    /// <summary>Sepetin doldurulduğu sohbet.</summary>
    public Guid SessionId { get; set; }
    /// <summary>SMS'in gittiği numara (5XXXXXXXXX).</summary>
    public string Phone { get; set; } = string.Empty;
    /// <summary>StorefrontCodes.CartReminderStatuses</summary>
    public byte StatusCode { get; set; }
    /// <summary>Bağlantıdaki kodun SHA-256 özeti; SMS gönderilmediyse boştur.</summary>
    public string? CodeHash { get; set; }
    public DateTime? SentDate { get; set; }
    /// <summary>Ziyaretçinin bağlantıyla ilk dönüşü.</summary>
    public DateTime? OpenedDate { get; set; }
    /// <summary>Bağlantının en son açıldığı sohbet; başka cihazda <see cref="SessionId"/>'den farklıdır.</summary>
    public Guid? ResumedSessionId { get; set; }
    public string? ErrorMessage { get; set; }
    /// <summary>Bağlantı bu tarihten sonra çalışmaz.</summary>
    public DateTime ExpireDate { get; set; }
}
