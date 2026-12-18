using System;

namespace Storefront.Domain.Entities.ReadOnly;

/// <summary>dbo.Users — kullanıcının şirketini ve panelde temsilcinin adını göstermek için okunur.</summary>
public class StorefrontUserRef
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
    /// <summary>Panelde temsilci mesajının ve AI'yı durduranın adı için okunur.</summary>
    public string? Name { get; set; }
    public string? LastName { get; set; }
    /// <summary>Engelli kullanıcıya sohbet atanamaz.</summary>
    public bool IsBlocked { get; set; }
}

/// <summary>dbo.CompanyExtensions — widget'ın bağlanacağı e-ticaret eklentisini doğrulamak için okunur.</summary>
public class StorefrontCompanyExtensionRef
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ExtensionId { get; set; }
    public bool IsEnabled { get; set; }
}

/// <summary>dbo.ExtensionDefinitions — eklentinin kodu, adı ve görseli için okunur.</summary>
public class StorefrontExtensionRef
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>Eklenti Tanımları'ndaki görsel; ayar ekranında sitenin logosu olarak gösterilir.</summary>
    public string? PhotoUrl { get; set; }
    public bool IsActive { get; set; }
}
