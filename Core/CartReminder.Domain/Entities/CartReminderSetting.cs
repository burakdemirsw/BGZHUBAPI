using System;
using CartReminder.Domain.Constants;
using Domain.Entities.Common;

namespace CartReminder.Domain.Entities;

/// <summary>
/// dbo.CartReminderSettings — şirket başına tek satır: uygulama açık mı, ödemesiz siparişler hangi siteden okunur, SMS hangi
/// terminalden ve hangi kurallarla gider. Hediye çeki ayrı satırdadır (<see cref="CartReminderVoucherSetting"/>).
/// </summary>
public class CartReminderSetting : BaseEntity
{
    public Guid CompanyId { get; set; }

    public bool IsEnabled { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — siparişlerin okunduğu e-ticaret sitesi (website kategorisi).</summary>
    public Guid? SourceCompanyExtensionId { get; set; }

    /// <summary>dbo.CompanyExtensions.Id — SMS terminali (santral kategorisi).</summary>
    public Guid? SmsCompanyExtensionId { get; set; }

    /// <summary>Uygulamanın son açıldığı an (UTC); daha önce verilmiş siparişlere SMS gitmez.</summary>
    public DateTime? ActivatedDate { get; set; }

    /// <summary>Sipariş verildikten sonra hatırlatma için beklenen süre (dk).</summary>
    public int DelayMinutes { get; set; } = CartReminderCodes.Defaults.DelayMinutes;

    /// <summary>Hatırlatmalar bu saatten önce gitmez (Türkiye saati).</summary>
    public TimeOnly SendStart { get; set; } = CartReminderCodes.Defaults.SendStart;

    /// <summary>Hatırlatmalar bu saatten sonra gitmez, ertesi güne kalır (Türkiye saati).</summary>
    public TimeOnly SendEnd { get; set; } = CartReminderCodes.Defaults.SendEnd;

    /// <summary>Yalnız sitede SMS izni olan üyelere gönderilir.</summary>
    public bool RequiresSmsPermission { get; set; } = true;

    /// <summary>Tutarı bundan düşük siparişe SMS gitmez; 0: sınır yok.</summary>
    public decimal MinimumOrderAmount { get; set; }

    /// <summary>Aynı numaraya ikinci bir siparişi için SMS gitmeden önce geçecek gün; 0: sınır yok.</summary>
    public int PhoneCooldownDays { get; set; } = CartReminderCodes.Defaults.PhoneCooldownDays;

    /// <summary>Hediye çeki verilmeyen SMS'in metni.</summary>
    public string Template { get; set; } = CartReminderCodes.Defaults.Template;

    /// <summary>Hediye çekli SMS'in metni.</summary>
    public string VoucherTemplate { get; set; } = CartReminderCodes.Defaults.VoucherTemplate;

    /// <summary>{StoreUrl} adresi; boşsa sitenin adresi kullanılır.</summary>
    public string? StoreUrl { get; set; }

    public Guid? CreatedUserId { get; set; }

    public Guid? LastUpdatedUserId { get; set; }
}
