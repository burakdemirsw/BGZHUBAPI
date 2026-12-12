using System;

namespace Storefront.Domain.Entities.ReadOnly;

/// <summary>dbo.Users — yalnız kullanıcının şirketini çözmek için okunur.</summary>
public class StorefrontUserRef
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
}

/// <summary>dbo.CompanyExtensions — widget'ın bağlanacağı e-ticaret eklentisini doğrulamak için okunur.</summary>
public class StorefrontCompanyExtensionRef
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ExtensionId { get; set; }
    public bool IsEnabled { get; set; }
}

/// <summary>dbo.ExtensionDefinitions — eklentinin kodu ve adı için okunur.</summary>
public class StorefrontExtensionRef
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
