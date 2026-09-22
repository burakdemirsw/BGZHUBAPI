using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.OrderImport
{
    /// <summary>
    /// Sağlayıcıdan bağımsız, WMS'e aktarılacak sipariş. Pazaryeri/website adaptörleri kendi
    /// modellerini bu şekle çevirir; <c>IWmsOrderImportService</c> yalnızca bu modeli tanır.
    /// Tutarlar KDV dahil ve <see cref="CurrencyCode"/> cinsindendir (pazaryerleri böyle döner).
    /// </summary>
    public sealed record WmsOrderImportRequest(
        string SourceProvider,
        Guid? CompanyExtensionId,
        byte SyncSource,
        string SourceOrderKey,
        string DocumentNumber,
        DateTime OrderDate,
        WmsImportCustomer Customer,
        List<WmsImportLine> Lines)
    {
        public string? ExternalOrderId { get; init; }
        public string? ExternalPackageId { get; init; }
        public string? SourceStatus { get; init; }
        public DateTime? SourceLastModifiedDate { get; init; }
        public DateTime? AgreedDeliveryDate { get; init; }
        public string? SalesChannel { get; init; }
        public string CurrencyCode { get; init; } = "TRY";
        public string? SourcePaymentMethod { get; init; }
        public bool IsCashOnDelivery { get; init; }
        public bool IsCommercial { get; init; }
        public bool IsGiftBoxRequested { get; init; }
        public string? GiftMessage { get; init; }

        /// <summary>Müşterinin sipariş notu (WmsOrders.Description).</summary>
        public string? CustomerNote { get; init; }

        public WmsImportAddress? ShippingAddress { get; init; }
        public WmsImportAddress? BillingAddress { get; init; }
        public WmsImportCargo? Cargo { get; init; }

        /// <summary>Kargo ücreti (KDV dahil). Sıfırdan büyükse hizmet tipinde ayrı satır açılır.</summary>
        public decimal ShippingFee { get; init; }
        public decimal ShippingFeeVatRate { get; init; }

        /// <summary>Sağlayıcının ham JSON'u; WmsOrders.RawPayload ve gelen kutusu hash'i için.</summary>
        public string? RawPayload { get; init; }
    }

    public sealed record WmsImportCustomer(
        string? ExternalCustomerId,
        string? FirstName,
        string? LastName,
        string? FullName,
        string? Email,
        string? Phone)
    {
        public string? IdentityNumber { get; init; }
        public string? TaxNumber { get; init; }
        public string? TaxOffice { get; init; }
        public string? CompanyName { get; init; }

        /// <summary>Kurumsal fatura / tüzel müşteri.</summary>
        public bool IsCorporate { get; init; }

        /// <summary>Sağlayıcıda pazarlama izni bilgisi varsa (e-posta/SMS).</summary>
        public bool? AcceptsMarketing { get; init; }
        public string? LanguageCode { get; init; }
    }

    public sealed record WmsImportAddress(
        string AddressLine,
        string? FirstName,
        string? LastName,
        string? FullName,
        string? Phone)
    {
        public string? ExternalAddressId { get; init; }
        public string? CompanyName { get; init; }
        public string? CountryCode { get; init; }
        public string? StateName { get; init; }
        public string? CityName { get; init; }
        public string? DistrictName { get; init; }
        public string? QuarterName { get; init; }
        public string? PostalCode { get; init; }
        public string? TaxOffice { get; init; }
        public string? TaxNumber { get; init; }
        public string? IdentityNumber { get; init; }
    }

    /// <summary>
    /// Sipariş satırı. <see cref="UnitPriceGross"/> indirimsiz KDV dahil birim fiyat,
    /// <see cref="UnitDiscount"/> KDV dahil birim indirim, <see cref="OrderDiscountShare"/>
    /// sipariş geneli indirimden bu satıra düşen KDV dahil pay (satır toplamı).
    /// </summary>
    public sealed record WmsImportLine(
        string? ExternalLineId,
        string? Barcode,
        string? StockCode,
        string? ProductName,
        int Quantity,
        decimal UnitPriceGross,
        decimal VatRate)
    {
        public string? ExternalProductId { get; init; }

        /// <summary>Sağlayıcının model kodu; boşsa <see cref="StockCode"/> ürün kodu olarak kullanılır.</summary>
        public string? ModelCode { get; init; }
        public string? ColorName { get; init; }
        public string? ColorCode { get; init; }
        public string? SizeName { get; init; }

        /// <summary>Katalogda satırı kapsayan görsel yoksa WmsItemImages'a (renk seviyesinde) yazılır; satırda saklanmaz.</summary>
        public string? ImageUrl { get; init; }
        public string? Description { get; init; }
        public int CancelledQuantity { get; init; }
        public string? CancelReason { get; init; }
        public decimal UnitDiscount { get; init; }
        public decimal OrderDiscountShare { get; init; }
        public decimal? CommissionRate { get; init; }
        public string? SourceStatus { get; init; }
        public string? CurrencyCode { get; init; }

        /// <summary>Kargo ücreti gibi stok düşmeyen hizmet satırı.</summary>
        public bool IsServiceLine { get; init; }
    }

    public sealed record WmsImportCargo(
        string? ProviderName,
        string? TrackingNumber,
        string? TrackingLink)
    {
        public string? SenderNumber { get; init; }
        public decimal? Deci { get; init; }
        public int PackageCount { get; init; } = 1;
        public string? DeliveryType { get; init; }
        public bool IsFastDelivery { get; init; }
        public DateTime? EstimatedDeliveryStartDate { get; init; }
        public DateTime? EstimatedDeliveryEndDate { get; init; }
        public DateTime? ShippedDate { get; init; }
        public DateTime? DeliveredDate { get; init; }
    }

    /// <summary>Tek bir siparişin aktarım sonucu.</summary>
    public sealed record WmsOrderImportResult(
        Guid OrderHeaderId,
        string OrderNumber,
        string SourceProvider,
        string SourceOrderKey,
        bool IsCreated,
        bool IsSkipped,
        string? CustomerCode,
        int LineCount,
        List<string> Warnings);
}
