using System;
using System.Collections.Generic;
using Microsoft.Extensions.Caching.Memory;
using Storefront.Application.DTOs.Order;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>
/// Sitedeki üye aramasının sonucu, kısa süreliğine bellekte. Telefon girilince arka planda okunan adresler sipariş adımında
/// beklenmeden gösterilir; sitede bulunmayan numara aynı sohbette ikinci kez aranmaz. Kalıcı değildir.
/// </summary>
public sealed class StorefrontMemberCache(IMemoryCache cache)
{
    /// <summary>Adres sitede değişebilir; uzun tutulmaz.</summary>
    private static readonly TimeSpan AddressLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MissingLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Üyenin adresleri; okunmadıysa ya da başka bir telefonla okunduysa null.</summary>
    public IReadOnlyList<StorefrontGatewaySavedAddress>? GetAddresses(Guid companyExtensionId, string externalCustomerId, string phone)
        => cache.TryGetValue(new AddressKey(companyExtensionId, externalCustomerId), out MemberAddresses? entry) && entry?.Phone == phone
            ? entry.Addresses
            : null;

    public void SetAddresses(Guid companyExtensionId, string externalCustomerId, string phone, IReadOnlyList<StorefrontGatewaySavedAddress> addresses)
        => cache.Set(new AddressKey(companyExtensionId, externalCustomerId), new MemberAddresses(phone, addresses), AddressLifetime);

    /// <summary>Üyeye sohbetten adres eklendi: sıradaki okuma siteden yapılır.</summary>
    public void RemoveAddresses(Guid companyExtensionId, string externalCustomerId)
        => cache.Remove(new AddressKey(companyExtensionId, externalCustomerId));

    /// <summary>Site az önce bu numarayla üye olmadığını söyledi mi?</summary>
    public bool IsMissing(Guid companyExtensionId, string phone) => cache.TryGetValue(new MissingKey(companyExtensionId, phone), out _);

    public void SetMissing(Guid companyExtensionId, string phone) => cache.Set(new MissingKey(companyExtensionId, phone), true, MissingLifetime);

    /// <summary>Numarayla sohbetten üye açıldı: sıradaki sohbette yeniden aranır.</summary>
    public void RemoveMissing(Guid companyExtensionId, string phone) => cache.Remove(new MissingKey(companyExtensionId, phone));

    private sealed record AddressKey(Guid CompanyExtensionId, string ExternalCustomerId);

    private sealed record MissingKey(Guid CompanyExtensionId, string Phone);

    private sealed record MemberAddresses(string Phone, IReadOnlyList<StorefrontGatewaySavedAddress> Addresses);
}
