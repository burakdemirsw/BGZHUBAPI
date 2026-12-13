using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontPaymentAccounts — mağazanın kendi sanal POS hesabı (PayTR); şirket + sağlayıcı başına tek kayıt. Sohbetteki
/// kartlı ödemeler bu hesaba geçer. Parola ve gizli anahtar panele geri gönderilmez, loga yazılmaz.
/// </summary>
public class StorefrontPaymentAccount : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>StorefrontCodes.PaymentProviders</summary>
    public string ProviderCode { get; set; } = string.Empty;
    public string MerchantId { get; set; } = string.Empty;
    public string MerchantKey { get; set; } = string.Empty;
    public string MerchantSalt { get; set; } = string.Empty;
    /// <summary>Deneme: para çekilmez; kartla ödeme yalnız panelin "Bu Sayfada Dene" sohbetinde sunulur.</summary>
    public bool IsTestMode { get; set; } = true;
    /// <summary>En fazla taksit: 1 tek çekim, 2-12 üst sınır, 0 mağazanın PayTR'deki sınırı.</summary>
    public int MaxInstallment { get; set; } = 1;
    public Guid? CreatedUserId { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
