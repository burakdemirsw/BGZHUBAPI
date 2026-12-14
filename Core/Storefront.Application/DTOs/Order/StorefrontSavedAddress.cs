using System;

namespace Storefront.Application.DTOs.Order;

/// <summary>
/// Ziyaretçiye teslimat için önerilen kayıtlı adres. Siteden okunduysa Id oradaki kimliğidir; site okunamadığında müşterinin
/// sohbette daha önce kullandığı adres önerilir, onun kimliği <see cref="PreviousId"/> ile yazılır.
/// </summary>
public sealed record StorefrontSavedAddress(
    string Id,
    string? Title,
    string? RecipientName,
    string City,
    string District,
    string AddressLine)
{
    private const string PreviousPrefix = "chat-";

    /// <summary>Daha önce kullanılan adresin kimliği (StorefrontCustomerAddresses.Id).</summary>
    public static string PreviousId(Guid addressId) => PreviousPrefix + addressId.ToString("N");

    /// <summary>Kimlik daha önce kullanılan bir adresinse kaydın Id'si, sitedeki bir adresinse null.</summary>
    public static Guid? ParsePreviousId(string? id)
        => id is not null && id.StartsWith(PreviousPrefix, StringComparison.Ordinal) && Guid.TryParseExact(id[PreviousPrefix.Length..], "N", out var addressId)
            ? addressId
            : null;
}
