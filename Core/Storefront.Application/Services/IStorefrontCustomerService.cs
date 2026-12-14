using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetten açılan müşteri (katmanlı: StorefrontCustomers → Communications / Addresses / Defaults, kaynak bazında
/// StorefrontCustomerSources / AddressSources). Müşteri cep telefonuyla tanınır; aynı numara yeniden girilirse
/// aynı müşteri kullanılır ve ad / e-posta son girilen değerle güncellenir.
/// </summary>
public interface IStorefrontCustomerService
{
    /// <summary>Formdaki bilgileri doğrular ve müşteriyi açar / günceller (kaydetmez; çağıran SaveChanges yapar).</summary>
    Task<StorefrontCustomer> SaveCheckoutCustomerAsync(Guid companyId, StorefrontCheckoutCustomerInput? input, string? createdIp, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sitede telefonla bulunan üyeyi müşteri olarak kaydeder ve karşılığını yazar (müşteri daha önce başka bir üyeye
    /// bağlandıysa karşılığı bu üyeye çevrilir). Üyenin sitede adı ya da soyadı yoksa null döner (bilgiler formla alınır).
    /// </summary>
    Task<StorefrontCustomer?> SaveMemberAsync(StorefrontWidget widget, string providerCode, string phone, StorefrontGatewayMember member, string? createdIp, CancellationToken cancellationToken = default);

    /// <summary>Bu cep telefonuyla (5XXXXXXXXX) önceki sohbetlerde kaydedilmiş, sitede üyesi olan müşteri; yoksa null.</summary>
    Task<StorefrontCustomer?> FindMemberCustomerAsync(StorefrontWidget widget, string phone, CancellationToken cancellationToken = default);

    /// <summary>Müşteri, iletişim bilgileri, varsayılanlar ve kaynak karşılıklarıyla; yoksa null.</summary>
    Task<StorefrontCustomer?> GetAsync(Guid customerId, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin adresi (başka müşterinin adresi null döner).</summary>
    Task<StorefrontCustomerAddress?> GetAddressAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Teslimat adresini doğrular ve ekler; aynı adres daha önce girilmişse o kullanılır. Alıcı adı / telefonu boşsa
    /// müşterininki alınır. Kaydetmez.
    /// </summary>
    Task<StorefrontCustomerAddress> SaveShippingAddressAsync(StorefrontCustomer customer, StorefrontCheckoutAddressInput? input, CancellationToken cancellationToken = default);

    /// <summary>Sitedeki kayıtlı adresi müşterinin teslimat adresi yapar; aynı adres kayıtlıysa o kullanılır. Kaydetmez.</summary>
    Task<StorefrontCustomerAddress> SaveSavedAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, StorefrontGatewaySavedAddress saved, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin sohbette daha önce kullandığı teslimat adresleri, en son kullanılan önce.</summary>
    Task<IReadOnlyList<StorefrontCustomerAddress>> GetPreviousAddressesAsync(Guid customerId, int count, CancellationToken cancellationToken = default);

    /// <summary>Daha önce kullanılan adresi yeniden müşterinin teslimat adresi yapar; adres müşterinin değilse null. Kaydetmez.</summary>
    Task<StorefrontCustomerAddress?> UsePreviousAddressAsync(StorefrontCustomer customer, Guid addressId, CancellationToken cancellationToken = default);

    /// <summary>Sitedeki adres eksiksiz ve saklanabilir uzunlukta mı (değilse ziyaretçiye önerilmez)?</summary>
    bool CanStoreAddress(StorefrontGatewaySavedAddress saved);

    /// <summary>Müşterinin cep telefonu (5XXXXXXXXX); yoksa null.</summary>
    string? GetMobile(StorefrontCustomer customer);

    /// <summary>Müşterinin e-postası; yoksa null.</summary>
    string? GetEmail(StorefrontCustomer customer);

    /// <summary>Cep telefonunu doğrulanmış işaretler (kaydetmez).</summary>
    void ConfirmMobile(StorefrontCustomer customer, string phone);

    /// <summary>
    /// Müşteriyi e-ticaret sitesinde bulur ya da açar, karşılığını kaydeder ve dış kimliği döner. Üyeyi siparişle birlikte açan
    /// platformda bulunamayan müşteri için null; karşılığı siparişten sonra <see cref="LinkSourceCustomerAsync"/> yazar.
    /// </summary>
    Task<string?> EnsureSourceCustomerAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin siparişle birlikte açılan / bulunan üyesini kaydeder; karşılığı zaten varsa değiştirmez.</summary>
    Task LinkSourceCustomerAsync(StorefrontWidget widget, StorefrontCustomer customer, string externalCustomerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adresi e-ticaret sitesindeki üyeye ekler (daha önce eklenmişse eklemez), karşılığını kaydeder ve dış kimliği döner. Adresi
    /// yalnız siparişle birlikte alan platformda null.
    /// </summary>
    Task<string?> EnsureSourceAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, StorefrontCustomerAddress address, CancellationToken cancellationToken = default);
}
