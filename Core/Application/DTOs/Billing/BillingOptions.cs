namespace Application.DTOs.Billing;

/// <summary>Abonelik kuralları (appsettings "Billing").</summary>
public sealed class BillingOptions
{
    public const string SectionName = "Billing";

    /// <summary>Paket fiyatlarına eklenen KDV yüzdesi; paket fiyatları KDV hariç yazılır.</summary>
    public decimal VatRate { get; set; } = 20;

    /// <summary>Bitişe bu kadar gün kala "süreniz doluyor" uyarısı çıkar.</summary>
    public int ExpiringSoonDays { get; set; } = 7;

    /// <summary>
    /// true ise aboneliği olmayan / biten ya da paketinde uygulama bulunmayan şirketin o uygulamasının panel uçları 403
    /// döner. Kapalıyken yalnız uyarı gösterilir. Açmadan önce mevcut müşterilere paket atanmalıdır.
    /// </summary>
    public bool EnforceAccess { get; set; }

    /// <summary>
    /// Bitiş tarihinden sonra tanınan ek süre: son dönemin kalan AI kredisi bu süre boyunca kullanılır, EnforceAccess
    /// açıksa uygulamalar da açık kalır.
    /// </summary>
    public int GraceDays { get; set; } = 7;
}

/// <summary>PayTR mağaza bilgileri (appsettings "PayTr"); hepsi dolu değilse kartla ödeme kapalıdır.</summary>
public sealed class PayTrOptions
{
    public const string SectionName = "PayTr";

    public string MerchantId { get; set; } = string.Empty;
    public string MerchantKey { get; set; } = string.Empty;
    public string MerchantSalt { get; set; } = string.Empty;

    /// <summary>Deneme ödemesi: para çekilmez. Canlıda false olmalıdır.</summary>
    public bool TestMode { get; set; } = true;

    /// <summary>Ödeme bitince müşterinin döneceği panel adresi (örn. https://hub.raftakip.com).</summary>
    public string ReturnBaseUrl { get; set; } = string.Empty;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(MerchantId) && !string.IsNullOrWhiteSpace(MerchantKey)
        && !string.IsNullOrWhiteSpace(MerchantSalt) && !string.IsNullOrWhiteSpace(ReturnBaseUrl);
}
