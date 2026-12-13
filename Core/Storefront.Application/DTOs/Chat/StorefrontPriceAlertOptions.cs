namespace Storefront.Application.DTOs.Chat;

/// <summary>"Fiyatı düşünce haber ver" SMS'lerinin kuralları (Arka Plan Servisleri → işin ayarları).</summary>
public sealed class StorefrontPriceAlertOptions
{
    /// <summary>Bu saatten önce SMS gitmez (Türkiye saati).</summary>
    public int StartHour { get; set; } = 9;

    /// <summary>Bu saatten sonra SMS gitmez (Türkiye saati); gece düşen fiyatın haberi sabah verilir.</summary>
    public int EndHour { get; set; } = 21;

    /// <summary>Fiyat en az bu yüzde kadar düşerse haber verilir.</summary>
    public int MinDropPercent { get; set; } = 1;
}
