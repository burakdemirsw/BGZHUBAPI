using System;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Kayıtlı adresin okunur / dış sisteme gönderilen metni.</summary>
internal static class StorefrontAddressText
{
    /// <summary>
    /// Mahalle ile birlikte açık adres: "Caferağa Mah., Moda Cad. No: 5". Ticimax üye adresinde mahalle alanı olmadığı
    /// için mahalle metnin başına yazılır; müşteri adrese mahalleyi ayrıca yazdıysa tekrarlanmaz.
    /// </summary>
    public static string FullLine(StorefrontCustomerAddress address)
    {
        if (string.IsNullOrWhiteSpace(address.QuarterName))
            return address.Address;

        // "caferaga mah" hem "Caferağa Mah." hem "Caferağa Mahallesi" yazımını yakalar.
        var line = $" {StorefrontSearchText.Normalize(address.Address)}";
        var quarter = $" {StorefrontSearchText.Normalize(address.QuarterName)}";
        return line.Contains(quarter, StringComparison.Ordinal) ? address.Address : $"{address.QuarterName}, {address.Address}";
    }
}
