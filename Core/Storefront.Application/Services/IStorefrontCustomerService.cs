using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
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

    /// <summary>Müşteri, iletişim bilgileri, varsayılanlar ve kaynak karşılıklarıyla; yoksa null.</summary>
    Task<StorefrontCustomer?> GetAsync(Guid customerId, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin adresi (başka müşterinin adresi null döner).</summary>
    Task<StorefrontCustomerAddress?> GetAddressAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Teslimat adresini doğrular ve ekler; aynı adres daha önce girilmişse o kullanılır. Alıcı adı / telefonu boşsa
    /// müşterininki alınır. Kaydetmez.
    /// </summary>
    Task<StorefrontCustomerAddress> SaveShippingAddressAsync(StorefrontCustomer customer, StorefrontCheckoutAddressInput? input, CancellationToken cancellationToken = default);

    /// <summary>Müşterinin cep telefonu (5XXXXXXXXX); yoksa null.</summary>
    string? GetMobile(StorefrontCustomer customer);

    /// <summary>Müşterinin e-postası; yoksa null.</summary>
    string? GetEmail(StorefrontCustomer customer);

    /// <summary>Cep telefonunu doğrulanmış işaretler (kaydetmez).</summary>
    void ConfirmMobile(StorefrontCustomer customer, string phone);

    /// <summary>Müşteriyi e-ticaret sitesinde bulur ya da açar, karşılığını kaydeder ve dış kimliği döner.</summary>
    Task<string> EnsureSourceCustomerAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken = default);

    /// <summary>Adresi e-ticaret sitesindeki üyeye ekler (daha önce eklenmişse eklemez), karşılığını kaydeder ve dış kimliği döner.</summary>
    Task<string> EnsureSourceAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, StorefrontCustomerAddress address, CancellationToken cancellationToken = default);
}
