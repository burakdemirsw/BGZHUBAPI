namespace Storefront.Application.DTOs.Order;

/// <summary>Sepet hatırlatma SMS'inin saatleri (Arka Plan Servisleri → işin ayarları).</summary>
public sealed class StorefrontCartReminderOptions
{
    /// <summary>Bu saatten önce hatırlatma gitmez (Türkiye saati).</summary>
    public int StartHour { get; set; } = 9;

    /// <summary>Bu saatten sonra hatırlatma gitmez (Türkiye saati).</summary>
    public int EndHour { get; set; } = 21;
}
