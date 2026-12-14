using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>Şirketin Akıllı Uyarılar ayarı (şirket başına tek satır).</summary>
public class SmartAlertSetting : BaseEntity
{
    public Guid CompanyId { get; set; }
    public bool IsEnabled { get; set; }

    /// <summary>Uygulamanın son açıldığı an (UTC).</summary>
    public DateTime? ActivatedDate { get; set; }
}
