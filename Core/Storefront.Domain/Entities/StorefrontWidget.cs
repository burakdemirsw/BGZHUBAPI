using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontWidgets — şirketin sitesine gömülen sohbet widget'ı (şirket başına tek kayıt).
/// <see cref="PublicKey"/> script'e yazılır ve gizli değildir; erişim izinli domain kontrolüyle sınırlanır.
/// </summary>
public class StorefrontWidget : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Widget'ın bağlı olduğu e-ticaret eklentisi (şimdilik yalnız Ticimax).</summary>
    public Guid CompanyExtensionId { get; set; }
    public string PublicKey { get; set; } = string.Empty;
    /// <summary>Virgülle ayrılmış alan adları (www'siz, küçük harf).</summary>
    public string AllowedDomains { get; set; } = string.Empty;
    public string Position { get; set; } = "right";
    public string Title { get; set; } = string.Empty;
    public string? WelcomeMessage { get; set; }
    public string? AccentColor { get; set; }
    public bool IsPhoneVerificationEnabled { get; set; }
    public string? BankTransferInfo { get; set; }
    /// <summary>Siparişin gönderileceği Ticimax kargo firması (KargoFirmaId).</summary>
    public int? ShippingCompanyExternalId { get; set; }
    /// <summary>Sohbetin AI sağlayıcısı; boşsa şirketin varsayılan AI asistanının sağlayıcısı / modeli kullanılır.</summary>
    public Guid? AiProviderId { get; set; }
    /// <summary>Sağlayıcının modeli; boşsa sağlayıcının modelleri öncelik sırasıyla denenir.</summary>
    public Guid? AiModelId { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? CreatedUserId { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
