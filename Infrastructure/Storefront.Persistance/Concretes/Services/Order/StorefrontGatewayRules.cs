using System;
using System.Linq;
using Storefront.Application.DTOs.Order;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>Sipariş uyarlayıcılarının sitedeki üye ve adresleri eşlerken kullandığı ortak kurallar.</summary>
internal static class StorefrontGatewayRules
{
    /// <summary>Sitedeki numara (boşluklu, 0'lı ya da +90'lı olabilir) aranan 5XXXXXXXXX ile aynı mı?</summary>
    public static bool IsSamePhone(string? value, string mobilePhone)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        return digits.Length is >= 10 and <= 14 && digits.EndsWith(mobilePhone, StringComparison.Ordinal)
            && digits[..^mobilePhone.Length] is "" or "0" or "90" or "090" or "0090";
    }

    /// <summary>Sohbetten yalnız yurt içine sipariş verilir; ülkesi yazılmamış adres yurt içi sayılır.</summary>
    public static bool IsDomestic(string? country)
        => StorefrontSearchText.Normalize(country ?? string.Empty).Trim() is "" or "turkiye" or "turkey" or "tr" or "tur" or "turkiye cumhuriyeti";

    /// <summary>
    /// Adresin alıcısı ad ve soyad olarak (site adres için ikisini ayrı ister). Son kelime soyaddır; tek kelimelik alıcıda soyadı,
    /// alıcı boşsa ikisi de müşterininkidir.
    /// </summary>
    public static (string FirstName, string LastName) SplitRecipient(string recipientName, StorefrontGatewayCustomer customer)
    {
        var name = recipientName.Trim();
        var space = name.LastIndexOf(' ');
        return name.Length == 0 ? (customer.FirstName, customer.LastName)
            : space < 0 ? (name, customer.LastName)
            : (name[..space].TrimEnd(), name[(space + 1)..]);
    }
}
