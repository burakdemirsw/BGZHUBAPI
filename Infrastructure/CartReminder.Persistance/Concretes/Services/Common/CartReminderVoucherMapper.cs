using CartReminder.Application.DTOs;
using CartReminder.Domain.Entities;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>Hediye çeki ayarını panel yanıtına çevirir; kayıt yoksa varsayılanlar döner.</summary>
internal static class CartReminderVoucherMapper
{
    public static CartReminderVoucherSettingResponse ToResponse(CartReminderVoucherSetting? setting)
    {
        var s = setting ?? new CartReminderVoucherSetting();
        return new CartReminderVoucherSettingResponse(
            s.IsEnabled,
            s.DiscountType,
            s.DiscountValue,
            s.MinimumAmount,
            s.ValidDays,
            s.UsageCount,
            s.CodePrefix,
            s.AllowDiscountedProducts,
            s.IsCombinable,
            s.HasFreeShipping,
            s.CategoryCode,
            s.CategoryName,
            s.BrandCode,
            s.BrandName,
            s.IsWebActive,
            s.IsMobileActive,
            s.IsAndroidActive,
            s.IsIosActive);
    }
}
