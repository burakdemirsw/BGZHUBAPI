using System;

namespace OrderSms.Domain.Entities.ReadOnly;

/// <summary>dbo.Users — yalnız kullanıcının şirketini çözmek için okunur.</summary>
public class OrderSmsUserRef
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
}

/// <summary>dbo.Companies — SMS metnindeki {BrandName} için okunur.</summary>
public class OrderSmsCompanyRef
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>dbo.CompanyExtensions — e-ticaret sitesi, SMS terminali ve kargo eklentilerini doğrulamak için okunur.</summary>
public class OrderSmsCompanyExtensionRef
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

/// <summary>dbo.CompanyExtensionWebhooks — sitenin bildirim (webhook) bilgileri oluşturuldu mu diye okunur.</summary>
public class OrderSmsWebhookRef
{
    public Guid Id { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Şifrenin özeti; doluysa bildirim bilgileri oluşturulmuştur.</summary>
    public string? PasswordHash { get; set; }
}

/// <summary>dbo.ExtensionDefinitions — eklentinin kodu, adı ve kategorisi için okunur.</summary>
public class OrderSmsExtensionRef
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryCode { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
