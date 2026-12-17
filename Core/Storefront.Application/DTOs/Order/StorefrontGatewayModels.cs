using System.Collections.Generic;

namespace Storefront.Application.DTOs.Order;

/// <summary>E-ticaret sitesinde açılacak / bulunacak üye.</summary>
public sealed record StorefrontGatewayCustomer(
    string FirstName,
    string LastName,
    string MobilePhone,
    string? Email);

/// <summary>Sitede telefonla bulunan üye; ad ve e-posta sitede boş olabilir.</summary>
public sealed record StorefrontGatewayMember(
    string ExternalId,
    string? FirstName,
    string? LastName,
    string? Email);

/// <summary>Üyenin sitede kayıtlı teslimat adresi (sitedeki yazımıyla).</summary>
public sealed record StorefrontGatewaySavedAddress(
    string ExternalId,
    string? Title,
    string? RecipientName,
    string? RecipientPhone,
    string City,
    string District,
    string AddressLine,
    string? ZipCode);

/// <summary>Üyenin adresi (il / ilçe metin olarak).</summary>
public sealed record StorefrontGatewayAddress(
    string Title,
    string RecipientName,
    string RecipientPhone,
    string CountryName,
    string City,
    string District,
    string AddressLine,
    string? ZipCode);

/// <summary>
/// Siparişin ödeme bilgisi; dış sistem kodları (Ticimax: OdemeTipi, OdemeSecenekID, HavaleHesapID). Fee kapıda ödeme ücretidir ve
/// siparişin GrandTotal'ine dahildir.
/// </summary>
public sealed record StorefrontGatewayPayment(
    string MethodCode,
    int ExternalPaymentType,
    int? ExternalPaymentOptionId,
    int? ExternalBankAccountId,
    bool IsCashOnDelivery,
    decimal Fee);

/// <summary>Sipariş satırı; birim fiyat KDV dahildir.</summary>
public sealed record StorefrontGatewayOrderLine(
    string ExternalProductId,
    string ExternalVariantId,
    int Quantity,
    decimal UnitPrice,
    decimal VatRate);

/// <summary>
/// Dış sisteme gönderilecek sipariş. SourceName: siparişin sitedeki kaynağı; boşsa platformun varsayılanı yazılır. DiscountTotal:
/// CouponCode kuponunun indirimi (KDV dahil); ProductTotal indirimsizdir, GrandTotal'den düşülmüştür. ShippingTotal: kargo ücreti
/// (KDV dahil), GrandTotal'e dahildir. Üyenin ve adreslerin kimliği, onları siparişle birlikte açan platformda boştur.
/// </summary>
public sealed record StorefrontGatewayOrder(
    string? ExternalCustomerId,
    StorefrontGatewayCustomer Customer,
    string? ShippingAddressExternalId,
    string? BillingAddressExternalId,
    StorefrontGatewayAddress ShippingAddress,
    StorefrontGatewayPayment Payment,
    int? ShippingCompanyExternalId,
    string CurrencyCode,
    IReadOnlyList<StorefrontGatewayOrderLine> Lines,
    decimal ProductTotal,
    decimal GrandTotal,
    string? Note,
    string? SourceName = null,
    decimal DiscountTotal = 0m,
    string? CouponCode = null,
    decimal ShippingTotal = 0m);

/// <summary>
/// Sipariş gönderiminin sonucu. Succeeded false ise dış sistem siparişi açıkça reddetmiştir (tekrar denenebilir).
/// Bağlantı hatası gibi sonucu belirsiz durumlarda istisna fırlatılır; çağıran siparişi tekrar göndermez.
/// ExternalCustomerId: platformun siparişle birlikte bulduğu / açtığı üye. Warning: sipariş açıldı ama sitede mağazanın
/// düzeltmesi gereken bir fark var (tutar, ödeme durumu).
/// </summary>
public sealed record StorefrontGatewayOrderResult(
    bool Succeeded,
    string? ExternalOrderId,
    string? ExternalOrderNumber,
    string? ErrorMessage,
    string? ExternalCustomerId = null,
    string? Warning = null);

/// <summary>Sohbette sunulan ödeme yöntemi (kodu ve görünen adı).</summary>
public sealed record StorefrontGatewayPaymentMethod(string Code, string Name);

/// <summary>
/// Siparişin sitedeki ödeme durumu. IsPaid: mağaza ödemeyi onayladı. IsClosed: sipariş iptal / iade edildi ya da silindi.
/// IsAwaitingPayment: sipariş hâlâ ödeme ya da onay bekliyor; mağaza hazırlamaya başladıysa (ödeme işaretlenmemiş olsa da) false.
/// </summary>
public sealed record StorefrontGatewayOrderState(bool IsPaid, bool IsClosed, bool IsAwaitingPayment);

/// <summary>Siparişin iptal açısından aşaması.</summary>
public enum StorefrontOrderCancelStage
{
    /// <summary>Kargoda, teslim edildi, iade sürecinde ya da mağaza bu durumdaki siparişin iptaline izin vermiyor.</summary>
    NotCancellable,
    /// <summary>Kargoya verilmedi ve mağaza bu durumdaki siparişin iptaline izin veriyor.</summary>
    Cancellable,
    /// <summary>İptal talebi mağazada bekliyor.</summary>
    CancelRequested,
    Cancelled,
}

/// <summary>
/// Platformda sohbetten iptali seçilebilen sipariş durumu (kargoya verilmiş siparişin durumları listede yoktur). Code: platformun
/// durum kodu (Ticimax "0", ikas "UNFULFILLED"). IsRecommended: mağaza seçim yapmadıysa bu durumdaki sipariş iptal edilebilir.
/// Note: mağazanın seçerken bilmesi gereken kısıt; yoksa null.
/// </summary>
public sealed record StorefrontCancelStatus(string Code, string Name, bool IsRecommended, string? Note = null);

/// <summary>
/// Sipariş iptali. IsRequestOnly: sipariş iptal edilmez, iptal talebi olur. AllowedStatuses: mağazanın iptaline izin verdiği durum
/// kodları (<see cref="StorefrontCancelStatus.Code"/>).
/// </summary>
public sealed record StorefrontGatewayCancelRequest(string OrderNumber, bool IsRequestOnly, IReadOnlySet<string> AllowedStatuses)
{
    /// <summary>Siteden okunan aşama; mağaza bu durumdaki siparişin iptaline izin vermiyorsa iptal edilemez.</summary>
    public StorefrontOrderCancelStage Restrict(string statusKey, StorefrontOrderCancelStage stage)
        => stage == StorefrontOrderCancelStage.Cancellable && !AllowedStatuses.Contains(statusKey)
            ? StorefrontOrderCancelStage.NotCancellable
            : stage;
}

/// <summary>
/// İptalin sonucu. Stage siparişin işlemden sonraki aşaması; IsChanged: iptali ya da talebi bu işlem açtı (false ise sipariş zaten
/// iptaldi ya da durumu uygun değildi). IsPaid: tutar mağazaya ödenmişti (kapıda ödeme sayılmaz), iadesi gerekir. IsExported:
/// sipariş başka bir programa (ERP) aktarılmış, orada da iptal edilmesi gerekebilir.
/// </summary>
public sealed record StorefrontGatewayCancelResult(StorefrontOrderCancelStage Stage, bool IsChanged, bool IsPaid, bool IsExported);
