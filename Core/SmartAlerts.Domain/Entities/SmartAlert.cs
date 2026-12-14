using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Gerçekleşen uyarı. Durum sürdükçe aynı satır güncellenir, düzelince <see cref="ResolvedDate"/> yazılır; aynı konu
/// yeniden bozulursa yeni satır açılır. Kullanıcının kapattığı uyarı durum düzelene kadar yeniden açılmaz.
/// </summary>
public class SmartAlert : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RuleCode { get; set; } = string.Empty;

    /// <summary>Uyarının konusu (ürün ya da kanal); düzelmemiş uyarılarda kural + konu tekildir.</summary>
    public string SubjectKey { get; set; } = string.Empty;

    /// <summary>Uyarının kanalı; kanala bağlı olmayan uyarıda null.</summary>
    public Guid? CompanyExtensionId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;

    /// <summary>Ürünün sitedeki adresi; yoksa null.</summary>
    public string? LinkUrl { get; set; }

    public DateTime? ResolvedDate { get; set; }
    public DateTime? DismissedDate { get; set; }
    public Guid? DismissedByUserId { get; set; }

    /// <summary>
    /// Konunun telefona son bildirildiği an (UTC). Kısa süre önce bildirilmiş konu yeniden bozulursa uyarı sessiz açılır ve
    /// önceki bildirimin anını taşır.
    /// </summary>
    public DateTime? NotifiedDate { get; set; }
}
