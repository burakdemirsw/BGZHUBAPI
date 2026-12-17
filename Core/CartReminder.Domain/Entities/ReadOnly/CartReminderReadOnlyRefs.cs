using System;

namespace CartReminder.Domain.Entities.ReadOnly;

/// <summary>dbo.Users — yalnız kullanıcının şirketini çözmek için okunur.</summary>
public class CartReminderUserRef
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
}

/// <summary>dbo.Companies — SMS metnindeki {BrandName} için okunur.</summary>
public class CartReminderCompanyRef
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>dbo.CompanyExtensions — e-ticaret sitesini ve SMS terminalini doğrulamak için okunur.</summary>
public class CartReminderCompanyExtensionRef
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

/// <summary>dbo.ExtensionDefinitions — eklentinin kodu, adı ve kategorisi için okunur.</summary>
public class CartReminderExtensionRef
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryCode { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
