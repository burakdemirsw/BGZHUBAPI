using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontChatSessions — ziyaretçinin sohbet oturumu. Token'ın kendisi saklanmaz, yalnız SHA-256 özeti
/// (<see cref="TokenHash"/>) tutulur; oturum her istekte <see cref="ExpireDate"/> ileri alınır.
/// </summary>
public class StorefrontChatSession : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WidgetId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public string? Origin { get; set; }
    public string? CreatedIp { get; set; }
    public string? UserAgent { get; set; }
    public int MessageCount { get; set; }
    public DateTime LastActivityDate { get; set; }
    public DateTime ExpireDate { get; set; }

    /// <summary>Bu oturumda SMS koduyla doğrulanan cep telefonu (5XXXXXXXXX).</summary>
    public string? VerifiedPhone { get; set; }
    /// <summary>Bekleyen doğrulama kodunun SHA-256 özeti; kodun kendisi saklanmaz.</summary>
    public string? PhoneCodeHash { get; set; }
    /// <summary>Kodun gönderildiği numara.</summary>
    public string? PhoneCodePhone { get; set; }
    public DateTime? PhoneCodeExpireDate { get; set; }
    public int PhoneCodeAttemptCount { get; set; }
    public int PhoneCodeSentCount { get; set; }

    public virtual StorefrontWidget? Widget { get; set; }
    public virtual ICollection<StorefrontChatMessage> Messages { get; set; } = [];
}
