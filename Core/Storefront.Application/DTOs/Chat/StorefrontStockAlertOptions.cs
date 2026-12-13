namespace Storefront.Application.DTOs.Chat;

/// <summary>"Gelince haber ver" SMS'lerinin gönderildiği saatler (Arka Plan Servisleri → işin ayarları).</summary>
public sealed class StorefrontStockAlertOptions
{
    /// <summary>Bu saatten önce SMS gitmez (Türkiye saati).</summary>
    public int StartHour { get; set; } = 9;

    /// <summary>Bu saatten sonra SMS gitmez (Türkiye saati); gece gelen ürünün haberi sabah verilir.</summary>
    public int EndHour { get; set; } = 21;
}
