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

/// <summary>dbo.ExtensionWebhookEvents — siteden gelen bütün bildirimler; panelde listelenir.</summary>
public class OrderSmsExtensionWebhookEventRef
{
    /// <summary>Bildirim E-Ticaret SMS'e alındıysa <see cref="OrderSmsWebhookEvent"/> aynı kimliği taşır.</summary>
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string ProviderCode { get; set; } = string.Empty;

    /// <summary>Bildirim türü (order, order-created, product).</summary>
    public string Resource { get; set; } = string.Empty;

    /// <summary>Sipariş bildiriminde sipariş numarası; okunamadıysa null.</summary>
    public string? ExternalId { get; set; }
    public string? Payload { get; set; }

    /// <summary>Eklenti katmanının sonucu (ExtensionWebhookCodes.EventStatuses).</summary>
    public byte StatusCode { get; set; }
    public string? ResultMessage { get; set; }
    public DateTime CreatedDate { get; set; }
}

/// <summary>dbo.StorefrontWidgets — Web Sitesi AI Asistanı'nın siteye yazdığı sipariş kaynağı için okunur.</summary>
public class OrderSmsAssistantWidgetRef
{
    public Guid Id { get; set; }
    public Guid CompanyExtensionId { get; set; }

    /// <summary>Firmanın seçtiği kaynak; seçmediyse null (sipariş "BGZHUB" kaynağıyla gider).</summary>
    public string? OrderSourceName { get; set; }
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
