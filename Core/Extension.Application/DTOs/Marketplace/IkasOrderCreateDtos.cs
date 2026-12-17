using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// ikas mağazasının sipariş açmak için gereken bilgileri. CanWriteOrders: bağlantının sipariş yazma izni (WRITE_ORDERS) var;
/// ikas izinleri bildirmediyse null.
/// </summary>
public sealed record IkasOrderSetup(
    bool? CanWriteOrders,
    IReadOnlyList<IkasSalesChannel> Channels,
    IReadOnlyList<IkasPaymentGateway> PaymentGateways);

/// <summary>Satış kanalı. Type: STOREFRONT, ADMIN, POS …; PaymentGatewayIds kanalda açık ödeme yöntemleridir (boş olabilir).</summary>
public sealed record IkasSalesChannel(string Id, string Name, string? Type, IReadOnlyList<string> PaymentGatewayIds)
{
    /// <summary>Mağazanın web sitesi.</summary>
    public const string StorefrontType = "STOREFRONT";
}

/// <summary>Mağazanın ikas'ta tanımlı (silinmemiş, kapatılmamış) ödeme yöntemi.</summary>
public sealed record IkasPaymentGateway(string Id, string? Name, PaymentMethodTypeEnum Type);

/// <summary>ikas'ın il / ilçe kayıtlarındaki karşılık; bulunamayan kısım null'dır (ikas yalnız adı da kabul eder).</summary>
public sealed record IkasAddressRegion(IkasOrderAddressRef Country, IkasOrderAddressRef? State, IkasOrderAddressRef? City, IkasOrderAddressRef? District);

/// <summary>
/// ikas'ta açılacak sipariş (createOrderWithTransactions). Fiyatlar KDV dahildir. CustomerId boşsa müşteri e-postasıyla bulunur
/// ya da ikas tarafından açılır. PaidAmount: sipariş açılırken tahsil edilmiş tutar; ikas bu kadarını ödenmiş sayar, para henüz
/// alınmadıysa (havale, kapıda ödeme) 0'dır.
/// </summary>
public sealed record IkasCreateOrderRequest(
    string SalesChannelId,
    string CurrencyCode,
    string? CustomerId,
    string? CustomerEmail,
    string CustomerFirstName,
    string CustomerLastName,
    IkasCreateOrderAddress Address,
    IReadOnlyList<IkasCreateOrderLine> Lines,
    IReadOnlyList<IkasCreateOrderCharge> ShippingLines,
    IkasCreateOrderCharge? Discount,
    string PaymentGatewayId,
    decimal PaidAmount,
    string? Note);

/// <summary>Teslimat ve fatura adresi. Siparişle birlikte yazılır, müşterinin kayıtlı adresine bağlanmaz (o adres değişmesin).</summary>
public sealed record IkasCreateOrderAddress(
    string FirstName,
    string LastName,
    string? Phone,
    string AddressLine,
    string? PostalCode,
    string CityName,
    string DistrictName,
    IkasAddressRegion Region);

public sealed record IkasCreateOrderLine(string VariantId, int Quantity, decimal UnitPrice);

/// <summary>Siparişin ürün dışı tutarı (kargo, kapıda ödeme ücreti, indirim).</summary>
public sealed record IkasCreateOrderCharge(string Title, decimal Amount);

/// <summary>Açılan sipariş. TotalPrice ikas'ın hesapladığı toplamdır.</summary>
public sealed record IkasCreatedOrder(
    string Id,
    string? OrderNumber,
    string? CustomerId,
    decimal? TotalPrice,
    OrderPaymentStatusEnum? PaymentStatus);

/// <summary>İptal edilecek sipariş satırı. UnitPrice: satırın indirimli birim fiyatı (KDV dahil).</summary>
public sealed record IkasCancelOrderLine(string LineId, int Quantity, decimal UnitPrice);

/// <summary>
/// ikas isteği işlemeden reddetti (hatalı alan, izin yok, oturum geçersiz): hiçbir şey yazılmamıştır, yeniden denenebilir.
/// Zaman aşımı ya da sunucu hatası bu türden değildir; orada işlemin yapılıp yapılmadığı bilinmez.
/// </summary>
public sealed class IkasRequestRejectedException(string message, Exception? innerException = null) : InvalidOperationException(message, innerException);
