using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>Şirketin bir uyarı durumunu açıp kapatması; satırı yoksa durumun varsayılanı geçer.</summary>
public class SmartAlertRuleSetting : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
}

/// <summary>Uyarı durumunun bir sınırı için şirketin değeri (ör. "kaç günde biterse"); satırı yoksa varsayılan geçer.</summary>
public class SmartAlertRuleValue : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string ParameterKey { get; set; } = string.Empty;
    public int Value { get; set; }
}
