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

/// <summary>
/// Otomatik yenileme işi (appsettings "SubscriptionAutoRenew", dbo.BackgroundJobs: SUBSCRIPTION_AUTO_RENEW). Değerler Arka Plan
/// Servisleri'nden değişir. Kart saklama Kartla Ödeme ayarında kapalıyken iş hiçbir şey yapmaz.
/// </summary>
public sealed class SubscriptionAutoRenewOptions
{
    public const string SectionName = "SubscriptionAutoRenew";

    public bool Enabled { get; set; } = true;
    public int PollSeconds { get; set; } = 3600;

    /// <summary>İlk çekimden kaç gün önce "kartınızdan çekilecek" maili gider.</summary>
    public int NoticeDays { get; set; } = 3;

    /// <summary>Lisansın bitişine kaç gün kala ilk kez çekilir; reddedilirse bitişe kadar günde bir yeniden denenir.</summary>
    public int ChargeDaysBefore { get; set; } = 2;

    /// <summary>Bir dönemde en çok kaç kez denenir; hepsi reddedilirse otomatik yenileme kapanır.</summary>
    public int MaxAttempts { get; set; } = 3;
}
