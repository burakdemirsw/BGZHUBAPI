using System;
using System.Collections.Generic;
using System.Linq;
using CartReminder.Application.DTOs;
using CartReminder.Domain.Constants;
using Extension.Application.DTOs.Marketplace;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>ikas ve Shopify çek sağlayıcılarının ortak işleri: istek, kategori yolu, sıralama.</summary>
internal static class CartReminderCustomerCoupons
{
    public const string Category = "Kategori";
    public const string Collection = "Koleksiyon";

    /// <summary>Mağaza panelinde kampanyanın adı.</summary>
    private const string CouponTitle = "Sepet Hatırlatma";

    private const string CategorySeparator = " › ";

    /// <summary>Kategori ağacında izlenecek en fazla üst kategori; kendini gösteren bozuk kayıtta döngü olmasın.</summary>
    private const int MaxCategoryDepth = 10;

    private static readonly StringComparer NameComparer = StringComparer.Create(CartReminderText.TurkishCulture, ignoreCase: true);

    /// <summary>İki sitede de karşılığı olan seçeneklerle istek; siteye özgü seçenekleri sağlayıcı ekler.</summary>
    public static CustomerCouponRequest ToRequest(string customerId, CartReminderVoucherIssue issue)
    {
        var setting = issue.Setting;
        return new CustomerCouponRequest
        {
            CodePrefix = setting.CodePrefix,
            Title = CouponTitle,
            CustomerId = customerId,
            IsPercent = setting.DiscountType == CartReminderCodes.DiscountTypes.Percent,
            Value = setting.DiscountValue,
            MinimumAmount = setting.MinimumAmount,
            EndDate = issue.EndDate,
            UsageCount = setting.UsageCount,
            IsCombinable = setting.IsCombinable,
            CategoryId = CartReminderText.TrimToNull(setting.CategoryCode),
        };
    }

    /// <summary>Kategoriler üst kategorileriyle adlandırılır ("Giyim › Elbise").</summary>
    public static List<CartReminderVoucherScope> WithPaths(IReadOnlyList<CustomerCouponScope> categories)
    {
        var map = categories.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        return Sorted(map.Values.Select(c => new CartReminderVoucherScope(c.Id, PathOf(c, map))));
    }

    public static List<CartReminderVoucherScope> Sorted(IEnumerable<CartReminderVoucherScope> scopes)
        => scopes
            .Where(s => !string.IsNullOrWhiteSpace(s.Code) && !string.IsNullOrWhiteSpace(s.Name))
            .DistinctBy(s => s.Code)
            .OrderBy(s => s.Name, NameComparer)
            .ToList();

    private static string PathOf(CustomerCouponScope category, Dictionary<string, CustomerCouponScope> categories)
    {
        var names = new List<string> { category.Name };
        var current = category;
        while (names.Count < MaxCategoryDepth && current.ParentId is { } parentId && categories.TryGetValue(parentId, out var parent))
        {
            names.Insert(0, parent.Name);
            current = parent;
        }

        return string.Join(CategorySeparator, names);
    }
}
