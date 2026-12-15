using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>Şirketin bir uyarı durumunu açıp kapatması ve ürün seçimi; satırı yoksa durumun varsayılanı geçer.</summary>
public class SmartAlertRuleSetting : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }

    /// <summary>Uyarı yalnız elle seçilen ürünlere (<see cref="SmartAlertRuleProduct"/>) baksın mı.</summary>
    public bool OnlySelectedProducts { get; set; }
}

/// <summary>Uyarı durumu için elle seçilen ürün.</summary>
public class SmartAlertRuleProduct : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public Guid ProductId { get; set; }
}

/// <summary>Uyarı durumunun bir sınırı için şirketin değeri (ör. "kaç günde biterse"); satırı yoksa varsayılan geçer.</summary>
public class SmartAlertRuleValue : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string ParameterKey { get; set; } = string.Empty;
    public int Value { get; set; }
}
