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

    /// <summary>Firma kaynak seçmediyse siparişin siteye yazılan kaynağı.</summary>
    string DefaultOrderSource { get; }

    /// <summary>
    /// Firma "Sohbetten sipariş al" ayarına hiç dokunmadıysa açık mı? Siparişin siteye nasıl düştüğü mağazada bir deneme
    /// siparişiyle görülmesi gereken platformda kapalı başlar.
    /// </summary>
    bool IsEnabledByDefault { get; }

    /// <summary>
    /// Panelde ödeme yöntemine ve kargoya platformun sayısal kodu girilebilir (Ticimax). False ise ödeme yöntemi platformda
    /// kendi türüyle bulunur; <see cref="GetDefaultPaymentType"/>'ın null döndüğü yöntem o platformda hiç sunulmaz.
    /// </summary>
    bool UsesPlatformCodes { get; }

    /// <summary>
    /// Üyenin sitedeki siparişleri telefonuyla okunabiliyor. False ise ziyaretçi siparişini sormak için numarasını yazar ve
    /// sitede verdiği sipariş sepet hatırlatmasından önce görülemez.
    /// </summary>
    bool CanReadMemberOrders { get; }

    /// <summary>
    /// Kartla ödeme sunulabilir: sohbetteki sepet, ziyaretçinin tarayıcısında sitenin kendi sepetine taşınıp sitenin ödeme sayfası
    /// açılabiliyor. Taşımayı widget yapar (widget.js → SITE_CARTS); platform oraya da eklenir.
    /// </summary>
    bool SupportsSiteCheckout { get; }

    /// <summary>
    /// Mağaza ödeme ayarını kaydetmediyse yalnız sitenin ödeme sayfası açıktır; siteye sipariş yazan yöntemleri (havale, kapıda
    /// ödeme) mağaza kendisi açar. Sipariş yazma sonradan eklenen platformda (Shopify) açık sohbetlerin yöntemleri değişmesin diye.
    /// </summary>
    bool PrefersSiteCheckout => false;

    /// <summary>
    /// Siparişin kaynağına sitede hiç kullanılmamış bir ad da yazılabilir. False ise kaynak yalnız sitenin kendi listesinden
    /// (<see cref="GetOrderSourcesAsync"/>) seçilir; listede olmayan ad yok sayılır.
    /// </summary>
    bool AcceptsNewOrderSource { get; }

    /// <summary>
    /// Sohbetten sipariş almak açılırken: siteye bu yöntemlerle sipariş yazılabilir mi? Yazılamıyorsa nedenini ve ne yapılacağını
    /// söyleyen hatayı fırlatır.
    /// </summary>
    Task EnsureReadyAsync(Guid companyId, IReadOnlyCollection<StorefrontGatewayPaymentMethod> paymentMethods, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <summary>
    /// Sitenin son siparişlerinde görülen sipariş kaynaklarının adları, en çok kullanılan önce; pazaryeri siparişleri
    /// sayılmaz. Siteye ulaşılamazsa istisna fırlatır.
    /// </summary>
    Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ödeme yönteminin platformdaki varsayılan kodu (eklenti için ayrı eşleme girilmemişse kullanılır); platform
    /// yöntemi desteklemiyorsa null.
    /// </summary>
    int? GetDefaultPaymentType(string paymentMethodCode);

    /// <summary>
    /// Üyeyi bulur ya da açar ve dış sistemdeki kimliğini döner. knownExternalId verilirse yeniden aranmaz.
    /// Önce telefon / e-postayla aranır; yoksa yeni üye açılır (şifreyi platform üretir). Üyeyi sipariş kaydıyla birlikte açan
    /// platformda null döner; kimlik siparişin sonucundadır (<see cref="StorefrontGatewayOrderResult.ExternalCustomerId"/>).
    /// </summary>
    Task<string?> EnsureCustomerAsync(Guid companyId, StorefrontGatewayCustomer customer, string? knownExternalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cep telefonu (5XXXXXXXXX) bu numara olan üyeyi bulur; yoksa null. Yalnız telefonu birebir aynı olan üye döner
    /// (e-postayla eşleşme kabul edilmez). Numarayla birden çok üyelik varsa kayıtlı adresi olan, en son giriş yapılan üye
    /// seçilir. Site <paramref name="timeout"/> (verilmezse kısa bir süre) içinde cevap vermezse istisna fırlatır.
    /// </summary>
    Task<StorefrontGatewayMember?> FindMemberByPhoneAsync(Guid companyId, string mobilePhone, CancellationToken cancellationToken = default, TimeSpan? timeout = null);

    /// <summary>Üye aktif mi ve sitedeki telefonu bu numara mı? Üye kimliğiyle okunduğu için numarayla aramadan hızlıdır.</summary>
    Task<bool> IsMemberPhoneAsync(Guid companyId, string externalCustomerId, string mobilePhone, CancellationToken cancellationToken = default);

    /// <summary>Üyenin sitedeki aktif, yurt içi teslimat adresleri; en son eklenen önce.</summary>
    Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetMemberAddressesAsync(Guid companyId, string externalCustomerId, CancellationToken cancellationToken = default);

    /// <summary>Üyeye adres ekler ve dış sistemdeki kimliğini döner; adresi yalnız siparişle birlikte alan platformda null.</summary>
    Task<string?> AddAddressAsync(Guid companyId, string externalCustomerId, StorefrontGatewayAddress address, CancellationToken cancellationToken = default);

    /// <summary>Siparişi oluşturur. Sonucu belirsiz hatalarda istisna fırlatır (bkz. <see cref="StorefrontGatewayOrderResult"/>).</summary>
    Task<StorefrontGatewayOrderResult> CreateOrderAsync(Guid companyId, StorefrontGatewayOrder order, CancellationToken cancellationToken = default);

    /// <summary>Siparişin sitedeki güncel ödeme durumu; sipariş bulunamazsa null. Siteye ulaşılamazsa istisna fırlatır.</summary>
    Task<StorefrontGatewayOrderState?> GetOrderStateAsync(Guid companyId, string externalOrderId, CancellationToken cancellationToken = default);
}

/// <summary>Sohbetten sipariş iptalini destekleyen platformun sipariş uyarlayıcısı bunu da uygular.</summary>
public interface IStorefrontOrderCancelGateway
{
    /// <summary>Mağazanın ayarda seçebildiği sipariş durumları, siparişin ilerleyiş sırasıyla.</summary>
    IReadOnlyList<StorefrontCancelStatus> CancelStatuses { get; }

    /// <summary>
    /// Sitede "iptal talebi" durumu var; talep siparişin sitedeki durumuna yazılır (Ticimax). False ise sitedeki sipariş değişmez:
    /// talep yalnız kaydedilir ve mağazaya bildirilir, siparişi mağaza kendi panelinden iptal eder.
    /// </summary>
    bool HasCancelRequestStatus { get; }

    /// <summary>
    /// Sipariş durumunun (<c>OrderTrackingProviderOrder.ResolvedStatusKey</c>) iptal açısından aşaması; mağazanın seçimine
    /// bakılmaz. Yalnız gösterim içindir; iptalde sipariş siteden yeniden okunur (bkz. <see cref="CancelOrderAsync"/>).
    /// </summary>
    StorefrontOrderCancelStage GetCancelStage(string statusKey, bool hasTrackingNumber);

    /// <summary>
    /// Durumların sitede müşteriye gösterilen adları (durum kodu → ad), son siparişlerden okunur. Mağaza durumların adını
    /// değiştiremiyorsa boş döner. Siteye ulaşılamazsa istisna fırlatır.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> GetCancelStatusSiteNamesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

    /// <summary>
    /// Sohbetten iptal açılırken: bağlantının sitede sipariş iptal etme izni var mı? Yoksa nedenini ve ne yapılacağını söyleyen
    /// hatayı fırlatır.
    /// </summary>
    Task EnsureCancelReadyAsync(Guid companyId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Siparişi siteden yeniden okur; mağazanın izin verdiği durumdaysa iptal eder ya da iptal talebi açar. Durumu uygun değilse
    /// siteye yazılmaz. Sipariş yoksa null. Siteye ulaşılamazsa ya da iptalin yapıldığı doğrulanamazsa istisna fırlatır; yeniden
    /// denemek güvenlidir.
    /// </summary>
    Task<StorefrontGatewayCancelResult?> CancelOrderAsync(Guid companyId, StorefrontGatewayCancelRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Sitenin kendi sepetlerini (sohbeti kullanmayan ziyaretçilerinkiler dahil) okuyabilen platformun sipariş uyarlayıcısı bunu da
/// uygular. Panelde Siparişler → Sitedeki Sepetler buradan okunur; sohbetteki sepetle ilgisi yoktur.
/// </summary>
public interface IStorefrontSiteCartGateway
{
    /// <summary>
    /// Tarihi aralıkta olan ve içinde ürün bulunan sepetler, en yeni önce. Aralık sitenin saatidir (Türkiye): <paramref name="from"/>
    /// dahil, <paramref name="to"/> hariç. Okuma sınırlıdır; fazlası varsa IsTruncated döner. Siteye ulaşılamazsa istisna fırlatır.
    /// </summary>
    Task<StorefrontGatewaySiteCartPage> GetSiteCartsAsync(Guid companyId, DateTime from, DateTime to, CancellationToken cancellationToken = default);
}
