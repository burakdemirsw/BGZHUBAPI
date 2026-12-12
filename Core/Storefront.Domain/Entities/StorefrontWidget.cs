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
    /// <summary>Sohbet düğmesinin yanında çıkan balonun yazısı; boşsa balon çıkmaz.</summary>
    public string? LauncherText { get; set; }
    public string? AccentColor { get; set; }
    public bool IsPhoneVerificationEnabled { get; set; }
    /// <summary>Ziyaretçi sohbete yazmadan önce cep telefonunu girer (varsayılan açık); telefon oturuma yazılır.</summary>
    public bool IsPhoneRequiredBeforeChat { get; set; } = true;
    public string? BankTransferInfo { get; set; }
    /// <summary>Siparişin gönderileceği Ticimax kargo firması (KargoFirmaId).</summary>
    public int? ShippingCompanyExternalId { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? CreatedUserId { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
