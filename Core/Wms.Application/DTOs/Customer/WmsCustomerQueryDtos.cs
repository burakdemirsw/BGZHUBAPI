using System;
using System.Collections.Generic;
using Wms.Application.DTOs.Order;

namespace Wms.Application.DTOs.Customer
{
    /// <summary>
    /// Müşteri listeleme isteği. Sıralama verilmezse en yeni kart başa gelir.
    /// SortBy: customercode, customername, customertypecode, ordercount, lastorderdate, createddate, updateddate.
    /// </summary>
    public record WmsCustomerListRequest(
        Guid CompanyId,
        int PageNumber = 1,
        int PageSize = 20,
        string? SearchTerm = null,
        string? SortBy = null,
        bool SortDescending = false,
        byte? CustomerTypeCode = null,
        string? SourceProvider = null,
        bool? IsActive = null,
        bool? IsIndividualAcc = null);

    /// <summary>Müşteri listesi satırı: kart + son e-posta/cep + varsayılan teslimat şehri + sipariş özeti.</summary>
    public record WmsCustomerListItem(
        Guid Id,
        byte CustomerTypeCode,
        string? CustomerTypeDescription,
        string CustomerCode,
        string? CustomerName,
        string? FirstName,
        string? LastName,
        bool IsIndividualAcc,
        string? TaxNumber,
        string? IdentityNum,
        string? Email,
        string? Mobile,
        string? CityDescription,
        string OfficeCode,
        string SourceProvider,
        string? ExternalCustomerId,
        bool IsActive,
        int OrderCount,
        DateOnly? LastOrderDate,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>Müşteri detayı: kart, iletişim, adresler, öznitelikler, sipariş istatistikleri ve son siparişler.</summary>
    public record WmsCustomerDetailResponse(
        WmsCustomerCardDetail Card,
        List<WmsCustomerCommunicationDetail> Communications,
        List<WmsCustomerAddressDetail> Addresses,
        List<WmsCustomerAttributeDetail> Attributes,
        WmsCustomerOrderStats OrderStats,
        List<WmsOrderListItem> RecentOrders);

    public record WmsCustomerCardDetail(
        Guid Id,
        Guid CompanyId,
        byte CustomerTypeCode,
        string? CustomerTypeDescription,
        string CustomerCode,
        string? CustomerName,
        string? FirstName,
        string? LastName,
        string? FirstLastName,
        bool IsIndividualAcc,
        string? TaxOfficeCode,
        string? TaxOfficeDescription,
        string? TaxNumber,
        string? IdentityNum,
        bool IsSubjectToEInvoice,
        string OfficeCode,
        string? OfficeDescription,
        string DataLanguageCode,
        string CurrencyCode,
        string? CurrencyDescription,
        bool IsSendAdvertSMS,
        bool IsSendAdvertMail,
        string SourceProvider,
        string? ExternalCustomerId,
        bool IsActive,
        Guid CreatedUserId,
        string? CreatedUserName,
        Guid LastUpdatedUserId,
        string? LastUpdatedUserName,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>İletişim kaydı. IsDefault, WmsCustomerDefault'taki iletişim/cep/e-arşiv alanlarından birine bağlıysa true'dur.</summary>
    public record WmsCustomerCommunicationDetail(
        Guid Id,
        byte CommunicationTypeCode,
        string? CommunicationTypeDescription,
        string CommAddress,
        bool CanSendAdvert,
        bool IsConfirmed,
        bool IsDefault,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    public record WmsCustomerAddressDetail(
        Guid Id,
        byte AddressTypeCode,
        string? ExternalAddressId,
        string? RecipientFirstName,
        string? RecipientLastName,
        string? RecipientCompanyName,
        string? RecipientPhone,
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
        bool IsDefaultShipping,
        bool IsDefaultBilling,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    public record WmsCustomerAttributeDetail(
        Guid Id,
        string AttributeTypeCode,
        string? AttributeTypeDescription,
        string? AttributeCode,
        string AttributeValue);

    /// <summary>Sipariş istatistikleri. Tutar iptal siparişler hariç, belge dövizine göre ayrı ayrı toplanır.</summary>
    public record WmsCustomerOrderStats(
        int OrderCount,
        int CancelledOrderCount,
        DateOnly? FirstOrderDate,
        DateOnly? LastOrderDate,
        List<WmsCurrencyAmount> TotalNetAmounts);

    public record WmsCurrencyAmount(string CurrencyCode, decimal Amount);
}
