using System;

namespace SmartAlerts.Domain.Entities.ReadOnly;

/// <summary>dbo.Users — yalnız kullanıcının şirketini çözmek için okunur.</summary>
public class SmartAlertUserRef
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
}

/// <summary>dbo.CompanyExtensions — izlenebilecek satış kanalları için okunur.</summary>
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

/// <summary>dbo.ExtensionDefinitions — kanalın kodu ve adı için okunur.</summary>
public class SmartAlertExtensionRef
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

/// <summary>dbo.WmsReturnClaims — Sipariş Takip &amp; İade'deki iade talepleri; iade oranı için okunur.</summary>
public class SmartAlertReturnClaimRef
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime ClaimDate { get; set; }
    public byte StatusCode { get; set; }
    public string? ReturnReasonCode { get; set; }
}

/// <summary>dbo.WmsReturnClaimLines — iade talebinin ürünleri.</summary>
public class SmartAlertReturnClaimLineRef
{
    public Guid Id { get; set; }
    public Guid ClaimHeaderId { get; set; }
    public string? Barcode { get; set; }
    public string? ItemDescription { get; set; }
    public int Quantity { get; set; }
    public string? ReturnReasonCode { get; set; }
}

/// <summary>dbo.WmsReturnClaimReasons — iade nedeninin adı.</summary>
public class SmartAlertReturnReasonRef
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public string ReturnReasonDescription { get; set; } = string.Empty;
}
