using System;
using System.Linq;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Siteden bulunan üyenin bilgilerinin maskeli yazımı. Sohbet başındaki telefon doğrulanmadığı için başkasının numarasını
/// yazan biri o kişinin adını ve açık adresini görmemelidir; sahibi ise kendi adresini tanıyabilmelidir.
/// </summary>
internal static class StorefrontMaskRules
{
    private const string Hidden = "***";
    private const int MaxAddressWords = 4;

    /// <summary>"Ayşe Yılmaz" → "A*** Y***".</summary>
    public static string Name(string fullName)
        => string.Join(' ', Words(fullName).Select(word => word[..1] + Hidden));

    /// <summary>"ayse@ornek.com" → "a***@ornek.com".</summary>
    public static string Email(string email)
    {
        var at = email.IndexOf('@');
        return at > 0 ? email[..1] + Hidden + email[at..] : Hidden;
    }

    /// <summary>
    /// "Caferağa Mah. Moda Cad. No:5" → "Ca*** Ma*** Mo*** Ca***, Kadıköy / İstanbul". Bina ve daire numarası hiç yazılmaz.
    /// </summary>
    public static string Address(StorefrontCustomerAddress address)
        => $"{AddressLine(StorefrontAddressText.FullLine(address))}, {address.DistrictName} / {address.CityName}";

    /// <summary>Açık adresin ilk kelimeleri, baş harfleriyle; rakam içeren kelime atlanır.</summary>
    public static string AddressLine(string line)
    {
        var words = Words(line)
            .Where(word => word.Length > 1 && char.IsLetter(word[0]) && !word.Any(char.IsDigit))
            .Take(MaxAddressWords)
            .Select(word => word[..Math.Min(2, word.Length - 1)] + Hidden)
            .ToList();
        return words.Count == 0 ? Hidden : string.Join(' ', words);
    }

    private static string[] Words(string value)
        => value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
