using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.Services;

/// <summary>
/// E-ticaret platformuna üye, adres ve sipariş yazan uyarlayıcı. Her platform bir uygulama yazar; eklentinin
/// sağlayıcı koduyla (<see cref="ProviderCode"/>) seçilir.
/// </summary>
public interface IStorefrontOrderGateway
{
    /// <summary>Eklentinin kodu (ExtensionDefinitions.Code), örn. "ticimax".</summary>
    string ProviderCode { get; }

    /// <summary>
    /// Ödeme yönteminin platformdaki varsayılan kodu (eklenti için ayrı eşleme girilmemişse kullanılır); platform
    /// yöntemi desteklemiyorsa null.
    /// </summary>
    int? GetDefaultPaymentType(string paymentMethodCode);

    /// <summary>
    /// Üyeyi bulur ya da açar ve dış sistemdeki kimliğini döner. knownExternalId verilirse yeniden aranmaz.
    /// Önce telefon / e-postayla aranır; yoksa yeni üye açılır (şifreyi platform üretir).
    /// </summary>
    Task<string> EnsureCustomerAsync(Guid companyId, StorefrontGatewayCustomer customer, string? knownExternalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cep telefonu (5XXXXXXXXX) bu numara olan üyeyi bulur; yoksa null. Yalnız telefonu birebir aynı olan üye döner
    /// (e-postayla eşleşme kabul edilmez). Site kısa sürede cevap vermezse istisna fırlatır.
    /// </summary>
    Task<StorefrontGatewayMember?> FindMemberByPhoneAsync(Guid companyId, string mobilePhone, CancellationToken cancellationToken = default);

    /// <summary>Üyenin sitedeki aktif, yurt içi teslimat adresleri; en son eklenen önce.</summary>
    Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetMemberAddressesAsync(Guid companyId, string externalCustomerId, CancellationToken cancellationToken = default);

    /// <summary>Üyeye adres ekler ve dış sistemdeki kimliğini döner.</summary>
    Task<string> AddAddressAsync(Guid companyId, string externalCustomerId, StorefrontGatewayAddress address, CancellationToken cancellationToken = default);

    /// <summary>Siparişi oluşturur. Sonucu belirsiz hatalarda istisna fırlatır (bkz. <see cref="StorefrontGatewayOrderResult"/>).</summary>
    Task<StorefrontGatewayOrderResult> CreateOrderAsync(Guid companyId, StorefrontGatewayOrder order, CancellationToken cancellationToken = default);

    /// <summary>Siparişin sitedeki güncel ödeme durumu; sipariş bulunamazsa null. Siteye ulaşılamazsa istisna fırlatır.</summary>
    Task<StorefrontGatewayOrderState?> GetOrderStateAsync(Guid companyId, string externalOrderId, CancellationToken cancellationToken = default);
}
