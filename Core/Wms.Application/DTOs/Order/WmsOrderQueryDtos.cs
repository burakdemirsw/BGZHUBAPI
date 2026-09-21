using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Order
{
    /// <summary>
    /// Sipariş listeleme isteği. Sayfalama alanları <c>PaginationRequest</c> ile aynıdır; verilmeyen filtre
    /// uygulanmaz. Sıralama verilmezse en yeni sipariş (OrderDate + OrderTime) başa gelir.
    /// SortBy: ordernumber, orderdate, statuscode, customercode, extensioncode, totalnetamount, createddate, updateddate.
    /// </summary>
    public record WmsOrderListRequest(
        Guid CompanyId,
        int PageNumber = 1,
        int PageSize = 20,
        string? SearchTerm = null,
        string? SortBy = null,
        bool SortDescending = false,
        byte? StatusCode = null,
        string? ExtensionCode = null,
        string? ProcessCode = null,
        byte? OrderTypeCode = null,
        string? OfficeCode = null,
        string? WarehouseCode = null,
        string? StoreCode = null,
        byte? CustomerTypeCode = null,
        string? CustomerCode = null,
        string? ItemCode = null,
        bool? IsCancelOrder = null,
        DateOnly? StartDate = null,
        DateOnly? EndDate = null);

    /// <summary>
    /// Sipariş listesi satırı: başlık + müşteri adı + teslimat alıcısı + güncel kargo + ilk ödeme + satır özeti.
    /// Tutarlar belge dövizindedir (<see cref="Doc_CurrencyCode"/>).
    /// </summary>
    public record WmsOrderListItem(
        Guid Id,
        string OrderNumber,
        string DocumentNumber,
        DateOnly OrderDate,
        TimeOnly OrderTime,
        byte OrderTypeCode,
        string? OrderTypeDescription,
        string ProcessCode,
        string? ProcessDescription,
        byte StatusCode,
        string? StatusDescription,
        DateTime? StatusDate,
        bool IsCancelOrder,
        Guid? CustomerId,
        byte CustomerTypeCode,
        string CustomerCode,
        string? CustomerName,
        string? ShippingRecipient,
        string? ShippingCityDescription,
        string? ShippingDistrictDescription,
        string ExtensionCode,
        string? ExtensionName,
        string SourceOrderKey,
        string? ExternalOrderId,
        string? SalesChannel,
        string OfficeCode,
        string WarehouseCode,
        string? WarehouseDescription,
        string? StoreCode,
        int LineCount,
        int TotalQuantity,
        decimal TotalNetAmount,
        string Doc_CurrencyCode,
        string? PaymentMethodCode,
        string? PaymentMethodDescription,
        bool IsCashOnDelivery,
        string? DeliveryCompanyCode,
        string? DeliveryCompanyDescription,
        string? CargoTrackingNumber,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>Sipariş detayı: sipariş ekranının tek istekte ihtiyaç duyduğu tüm bölümler.</summary>
    public record WmsOrderDetailResponse(
        WmsOrderHeaderDetail Header,
        WmsOrderCustomerSummary? Customer,
        WmsOrderAddressDetail? ShippingAddress,
        WmsOrderAddressDetail? BillingAddress,
        List<WmsOrderLineDetail> Lines,
        WmsOrderTotals Totals,
        List<WmsOrderPaymentDetail> Payments,
        List<WmsOrderCargoDetail> Cargos,
        List<WmsOrderInvoiceSummary> Invoices,
        List<WmsOrderClaimSummary> Claims);

    /// <summary>Sipariş başlığı; kodla tutulan her alanın açıklaması yanında döner.</summary>
    public record WmsOrderHeaderDetail(
        Guid Id,
        Guid CompanyId,
        string OrderNumber,
        string DocumentNumber,
        DateOnly OrderDate,
        TimeOnly OrderTime,
        byte OrderTypeCode,
        string? OrderTypeDescription,
        string ProcessCode,
        string? ProcessDescription,
        byte StatusCode,
        string? StatusDescription,
        DateTime? StatusDate,
        bool IsCancelOrder,
        string? Description,
        string? InternalDescription,
        bool IsCommercial,
        string OfficeCode,
        string? OfficeDescription,
        string WarehouseCode,
        string? WarehouseDescription,
        string? StoreCode,
        string? StoreDescription,
        string Doc_CurrencyCode,
        string LocalCurrencyCode,
        decimal ExchangeRate,
        bool IsVatIncluded,
        bool IsSalesViaInternet,
        bool IsCashOnDelivery,
        string? ShipmentMethodCode,
        string? ShipmentMethodDescription,
        string ExtensionCode,
        string? ExtensionName,
        Guid? CompanyExtensionId,
        string SourceOrderKey,
        string? ExternalOrderId,
        string? ExternalPackageId,
        string? SalesChannel,
        byte SyncSource,
        DateTime? SourceLastModifiedDate,
        DateTime LastSyncedDate,
        DateTime? AgreedDeliveryDate,
        bool IsGiftBoxRequested,
        string? GiftMessage,
        Guid CreatedUserId,
        string? CreatedUserName,
        Guid LastUpdatedUserId,
        string? LastUpdatedUserName,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>Siparişin bağlı olduğu müşteri kartının özeti; <see cref="CustomerId"/> müşteri detayına gider.</summary>
    public record WmsOrderCustomerSummary(
        Guid CustomerId,
        byte CustomerTypeCode,
        string? CustomerTypeDescription,
        string CustomerCode,
        string? CustomerName,
        bool IsIndividualAcc,
        string? Email,
        string? Mobile,
        string? TaxOfficeCode,
        string? TaxOfficeDescription,
        string? TaxNumber,
        string? IdentityNum);

    /// <summary>Sipariş anındaki teslimat (1) / fatura (2) adresi; coğrafi kodların açıklamalarıyla.</summary>
    public record WmsOrderAddressDetail(
        Guid Id,
        byte AddressTypeCode,
        string? FirstName,
        string? LastName,
        string? FirstLastName,
        string? CompanyName,
        string? Phone,
        string Address,
        string? CountryCode,
        string? CountryDescription,
        string? StateCode,
        string? StateDescription,
        string? CityCode,
        string? CityDescription,
        string? DistrictCode,
        string? DistrictDescription,
        string? QuarterName,
        string? ZipCode,
        string? TaxOfficeCode,
        string? TaxOfficeDescription,
        string? TaxNumber,
        string? IdentityNum);

    /// <summary>
    /// Sipariş satırı. <see cref="ItemId"/> ürün detayına gider; <see cref="Amounts"/> satırın tüm döviz
    /// kırılımlarını (belge dövizi + yerel para) taşır.
    /// </summary>
    public record WmsOrderLineDetail(
        Guid Id,
        int SortOrder,
        Guid? ItemId,
        string? ItemCode,
        string? ItemDescription,
        string? ColorCode,
        string? ColorDescription,
        string? ItemDim1Code,
        string? ItemDim1Description,
        string? ImageUrl,
        string? UsedBarcode,
        string? StockCode,
        string? ExternalLineId,
        string? ExternalProductId,
        string? LineDescription,
        int Quantity,
        int CancelQuantity,
        int PickedQuantity,
        int ReturnedQuantity,
        int RemainingQuantity,
        DateTime? CancelDate,
        string? CancelReason,
        byte StatusCode,
        string? StatusDescription,
        decimal VatRate,
        decimal? CommissionRate,
        decimal Price,
        string PriceCurrencyCode,
        decimal PriceExchangeRate,
        string Doc_CurrencyCode,
        List<WmsOrderLineAmount> Amounts);

    /// <summary>Satırın tek döviz cinsinden tutarları (Nebim trOrderLineCurrency karşılığı).</summary>
    public record WmsOrderLineAmount(
        string CurrencyCode,
        decimal ExchangeRate,
        string RelationCurrencyCode,
        decimal PriceVI,
        decimal AmountVI,
        decimal Price,
        decimal Amount,
        decimal LDiscount,
        decimal LDiscountVI,
        decimal TDiscount,
        decimal TDiscountVI,
        decimal TaxBase,
        decimal Pct,
        decimal Vat,
        decimal VatDeduction,
        decimal NetAmount);

    /// <summary>Satırların belge dövizindeki toplamları.</summary>
    public record WmsOrderTotals(
        string CurrencyCode,
        int LineCount,
        int TotalQuantity,
        int TotalCancelQuantity,
        int TotalPickedQuantity,
        int TotalReturnedQuantity,
        decimal GrossAmount,
        decimal DiscountAmount,
        decimal TaxBase,
        decimal VatAmount,
        decimal NetAmount);

    public record WmsOrderPaymentDetail(
        Guid Id,
        int SortOrder,
        string PaymentMethodCode,
        string? PaymentMethodDescription,
        string CurrencyCode,
        decimal Amount,
        byte? InstallmentCount,
        DateTime? PaymentDate);

    public record WmsOrderCargoDetail(
        Guid Id,
        string? DeliveryCompanyCode,
        string? DeliveryCompanyDescription,
        string? CargoTrackingNumber,
        string? CargoTrackingLink,
        string? CargoSenderNumber,
        decimal? CargoDeci,
        int PackageCount,
        string? DeliveryType,
        bool IsFastDelivery,
        DateTime? EstimatedDeliveryStartDate,
        DateTime? EstimatedDeliveryEndDate,
        DateTime? ShippedDate,
        DateTime? DeliveredDate,
        bool IsCurrent,
        DateTime CreatedDate);

    /// <summary>Sipariş satırlarından kesilmiş faturalar (WmsInvoiceLines.OrderLineId üzerinden).</summary>
    public record WmsOrderInvoiceSummary(
        Guid Id,
        string InvoiceNumber,
        DateOnly InvoiceDate,
        string ProcessCode,
        bool IsReturn,
        bool IsEInvoice,
        string? EInvoiceNumber,
        string? InvoiceLink,
        bool IsCompleted);

    /// <summary>Siparişe bağlı iadeler (WmsClaims.OrderHeaderId).</summary>
    public record WmsOrderClaimSummary(
        Guid Id,
        string ExternalClaimId,
        DateTime ClaimDate,
        byte StatusCode,
        string? StatusDescription,
        int LineCount,
        int TotalQuantity,
        string? CargoTrackingNumber,
        DateTime? ReceivedDate);
}
