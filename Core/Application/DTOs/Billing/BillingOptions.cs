namespace Application.DTOs.Billing;

/// <summary>Abonelik kuralları (appsettings "Billing").</summary>
public sealed class BillingOptions
{
    public const string SectionName = "Billing";

    /// <summary>Lisans fiyatlarına eklenen KDV yüzdesi; fiyatlar KDV hariç yazılır.</summary>
    public decimal VatRate { get; set; } = 20;

    /// <summary>Bitişe bu kadar gün kala "süreniz doluyor" uyarısı çıkar.</summary>
    public int ExpiringSoonDays { get; set; } = 7;

    /// <summary>
    /// true ise aboneliği olmayan / biten ya da uygulamanın lisansı bulunmayan şirketin o uygulamasının panel uçları 403
    /// döner. Kapalıyken yalnız uyarı gösterilir. Açmadan önce mevcut müşterilere lisans verilmelidir.
    /// </summary>
    public bool EnforceAccess { get; set; }

    /// <summary>
    /// Bitiş tarihinden sonra tanınan ek süre: son dönemin kalan AI kredisi bu süre boyunca kullanılır, arka plan işleri ve
    /// SMS çalışır, EnforceAccess açıksa uygulamalar da açık kalır.
    /// </summary>
    public int GraceDays { get; set; } = 7;
}
