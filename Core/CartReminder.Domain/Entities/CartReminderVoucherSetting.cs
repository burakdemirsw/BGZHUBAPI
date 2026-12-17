using System;
using CartReminder.Domain.Constants;
using Domain.Entities.Common;

namespace CartReminder.Domain.Entities;

/// <summary>
/// dbo.CartReminderVoucherSettings — hatırlatmayla birlikte sitede açılacak hediye çekinin ayarları, şirket başına tek satır. Çek
/// siparişin üyesine açılır; başkası kullanamaz.
/// </summary>
public class CartReminderVoucherSetting : BaseEntity
{
    public Guid CompanyId { get; set; }

    public bool IsEnabled { get; set; }

    /// <summary><see cref="CartReminderCodes.DiscountTypes"/></summary>
    public string DiscountType { get; set; } = CartReminderCodes.DiscountTypes.Percent;

    /// <summary>İndirim tutarı ya da yüzdesi.</summary>
    public decimal DiscountValue { get; set; } = CartReminderCodes.Voucher.DefaultValue;

    /// <summary>Çekin geçeceği en az alışveriş tutarı; 0: sınır yok.</summary>
    public decimal MinimumAmount { get; set; }

    /// <summary>Çek SMS'in gittiği günden başlayarak bu kadar gün geçer.</summary>
    public int ValidDays { get; set; } = CartReminderCodes.Voucher.DefaultValidDays;

    public int UsageCount { get; set; } = 1;

    public string CodePrefix { get; set; } = CartReminderCodes.Voucher.DefaultCodePrefix;

    public bool AllowDiscountedProducts { get; set; } = true;

    /// <summary>Sitedeki başka kampanyalarla birlikte geçer.</summary>
    public bool IsCombinable { get; set; }

    public bool HasFreeShipping { get; set; }

    /// <summary>Sitedeki kategorinin kodu; boşsa çek bütün kategorilerde geçer. Site değişince temizlenir.</summary>
    public string? CategoryCode { get; set; }

    public string? CategoryName { get; set; }

    /// <summary>Sitedeki markanın kodu; boşsa çek bütün markalarda geçer. Site değişince temizlenir.</summary>
    public string? BrandCode { get; set; }

    public string? BrandName { get; set; }

    public bool IsWebActive { get; set; } = true;

    public bool IsMobileActive { get; set; } = true;

    public bool IsAndroidActive { get; set; } = true;

    public bool IsIosActive { get; set; } = true;

    public Guid? LastUpdatedUserId { get; set; }
}
