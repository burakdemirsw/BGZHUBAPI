using System;

namespace SmartAlerts.Domain.Entities.ReadOnly;

/// <summary>dbo.Users — yalnız kullanıcının şirketini çözmek için okunur.</summary>
public class SmartAlertUserRef
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
}

/// <summary>dbo.CompanyExtensions — izlenebilecek siteler için okunur.</summary>
public class SmartAlertCompanyExtensionRef
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ExtensionId { get; set; }
    public bool IsEnabled { get; set; }
    public int Priority { get; set; }

    /// <summary>Son bağlantı testinin sonucu; null: test edilmedi ya da bağlantı bilgisi testten sonra değişti.</summary>
    public bool? IsConnectionTestPassed { get; set; }

    /// <summary>Bağlantı testi gelmeden önce kullanımda olan bağlantı; test edilene kadar hazır sayılır.</summary>
    public bool IsLegacyConnection { get; set; }
}

/// <summary>dbo.ExtensionDefinitions — sitenin kodu ve adı için okunur.</summary>
public class SmartAlertExtensionRef
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
