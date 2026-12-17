using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Services;
using CartReminder.Domain.Constants;
using CartReminder.Domain.Exceptions;
using CartReminder.Persistance.Concretes.Services.Common;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace CartReminder.Persistance.Concretes.Sources;

/// <summary>
/// Ticimax'te siparişin üyesine hediye çeki açar. Çekin indirimi siteden geri okunup doğrulanır (<see cref="ITicimaxGiftVoucherIssuer"/>).
/// </summary>
public sealed class TicimaxCartReminderVoucherProvider(
    ITicimaxService ticimaxService,
    ITicimaxGiftVoucherIssuer voucherIssuer) : ICartReminderVoucherProvider
{
    private const string CategorySeparator = " › ";

    /// <summary>Kategori ağacında izlenecek en fazla üst kategori; kendini gösteren bozuk kayıtta döngü olmasın.</summary>
    private const int MaxCategoryDepth = 10;

    /// <summary>Ticimax'in hediye çeki bütün seçenekleri taşır.</summary>
    private static readonly string[] SupportedOptions =
    [
        CartReminderCodes.VoucherOptions.MinimumAmount,
        CartReminderCodes.VoucherOptions.UsageCount,
        CartReminderCodes.VoucherOptions.DiscountedProducts,
        CartReminderCodes.VoucherOptions.Combinable,
        CartReminderCodes.VoucherOptions.FreeShipping,
        CartReminderCodes.VoucherOptions.Category,
        CartReminderCodes.VoucherOptions.Brand,
        CartReminderCodes.VoucherOptions.Platforms,
    ];

    /// <inheritdoc />
    public string ProviderCode => CartReminderCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Options => SupportedOptions;

    /// <inheritdoc />
    public string CategoryLabel => CartReminderCustomerCoupons.Category;

    /// <inheritdoc />
    public string Note =>
        "İlk çekten önce sitenizde kodu DENEME ile başlayan bir çek açılabilir: çekin doğru indirimle açıldığı böyle denetlenir. "
        + "Yalnız o gün geçerlidir ve en az 1.000.000 TL'lik alışveriş ister.";

    /// <inheritdoc />
    public Task<string> IssueAsync(Guid companyId, CartReminderVoucherIssue issue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var memberId = TicimaxCartReminderOrderSource.ParseMemberId(issue.CustomerCode) ?? throw CartReminderErrors.VoucherCustomerMissing;
        var setting = issue.Setting;

        return voucherIssuer.IssueAsync(
            companyId,
            new TicimaxGiftVoucherRequest
            {
                MemberId = memberId,
                MemberName = issue.CustomerName,
                CodePrefix = setting.CodePrefix,
                Discount = setting.DiscountType == CartReminderCodes.DiscountTypes.Percent
                    ? TicimaxGiftVoucherDiscount.Percent
                    : TicimaxGiftVoucherDiscount.Amount,
                Value = setting.DiscountValue,
                MinimumAmount = setting.MinimumAmount,
                ValidUntil = issue.EndDate.ToDateTime(TimeOnly.MinValue),
                UsageCount = setting.UsageCount,
                AllowDiscountedProducts = setting.AllowDiscountedProducts,
                IsCombinable = setting.IsCombinable,
                HasFreeShipping = setting.HasFreeShipping,
                CategoryId = ParseScope(setting.CategoryCode),
                BrandId = ParseScope(setting.BrandCode),
                IsWebActive = setting.IsWebActive,
                IsMobileActive = setting.IsMobileActive,
                IsAndroidActive = setting.IsAndroidActive,
                IsIosActive = setting.IsIosActive,
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CartReminderVoucherScopesResponse> GetScopesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var categories = await ticimaxService.GetCategoriesAsync(companyId, cancellationToken);
        var brands = await ticimaxService.GetBrandsAsync(companyId, cancellationToken);
        var categoryMap = categories.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        var comparer = StringComparer.Create(CartReminderText.TurkishCulture, ignoreCase: true);

        return new CartReminderVoucherScopesResponse(
            categoryMap.Values
                .Where(c => c.IsActive)
                .Select(c => new CartReminderVoucherScope(ToCode(c.Id), GetCategoryPath(c, categoryMap)))
                .OrderBy(c => c.Name, comparer)
                .ToList(),
            brands
                .Where(b => b.IsActive)
                .DistinctBy(b => b.Id)
                .Select(b => new CartReminderVoucherScope(ToCode(b.Id), b.Name))
                .OrderBy(b => b.Name, comparer)
                .ToList());
    }

    /// <summary>Kategorinin üst kategorileriyle adı: "Giyim › Elbise".</summary>
    private static string GetCategoryPath(TicimaxCategory category, Dictionary<int, TicimaxCategory> categories)
    {
        var names = new List<string> { category.Name };
        var current = category;
        while (names.Count < MaxCategoryDepth && categories.TryGetValue(current.ParentId, out var parent))
        {
            names.Insert(0, parent.Name);
            current = parent;
        }

        return string.Join(CategorySeparator, names);
    }

    private static string ToCode(int id) => id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Ticimax'te 0: sınır yok (bütün kategoriler / markalar).</summary>
    private static int ParseScope(string? code)
        => int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;
}
