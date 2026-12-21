using System;
using System.Collections.Generic;
using Wms.Application.DTOs.Order;

namespace Wms.Application.DTOs.CurrAcc
{
    /// <summary>
    /// Cari hesap listeleme isteği. Sıralama verilmezse en yeni kart başa gelir.
    /// SortBy: curracccode, curraccname, curracctypecode, ordercount, lastorderdate, createddate, updateddate.
    /// </summary>
    public record WmsCurrAccListRequest(
        Guid CompanyId,
        int PageNumber = 1,
        int PageSize = 20,
        string? SearchTerm = null,
        string? SortBy = null,
        bool SortDescending = false,
        byte? CurrAccTypeCode = null,
        string? SourceProvider = null,
        bool? IsActive = null,
        bool? IsIndividualAcc = null);

    /// <summary>Cari hesap listesi satırı: kart + son e-posta/cep + varsayılan teslimat şehri + sipariş özeti.</summary>
    public record WmsCurrAccListItem(
        Guid Id,
        byte CurrAccTypeCode,
        string? CurrAccTypeDescription,
        string CurrAccCode,
        string? CurrAccName,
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
        string? ExternalCurrAccId,
        bool IsActive,
        int OrderCount,
        DateOnly? LastOrderDate,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>Cari hesap detayı: kart, iletişim, adresler, öznitelikler, sipariş istatistikleri ve son siparişler.</summary>
    public record WmsCurrAccDetailResponse(
        WmsCurrAccCardDetail Card,
        List<WmsCurrAccCommunicationDetail> Communications,
        List<WmsCurrAccPostalAddressDetail> Addresses,
        List<WmsCurrAccAttributeDetail> Attributes,
        WmsCurrAccOrderStats OrderStats,
        List<WmsOrderListItem> RecentOrders);

    public record WmsCurrAccCardDetail(
        Guid Id,
        Guid CompanyId,
        byte CurrAccTypeCode,
        string? CurrAccTypeDescription,
        string CurrAccCode,
        string? CurrAccName,
        string? FirstName,
        string? LastName,
        string? FirstLastName,
        bool IsIndividualAcc,
        string? TaxOfficeCode,
        string? TaxOfficeDescription,
        string? TaxNumber,
        string? IdentityNum,
        bool IsSubjectToEInvoice,
        bool IsSubjectToEShipment,
        string? MersisNum,
        bool IsVIP,
        string? IBAN,
        string OfficeCode,
        string? OfficeDescription,
        string DataLanguageCode,
        string CurrencyCode,
        string? CurrencyDescription,
        bool IsSendAdvertSMS,
        bool IsSendAdvertMail,
        string SourceProvider,
        string? ExternalCurrAccId,
        bool IsActive,
        Guid CreatedUserId,
        string? CreatedUserName,
        Guid LastUpdatedUserId,
        string? LastUpdatedUserName,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>İletişim kaydı. IsDefault, WmsCurrAccDefault'taki iletişim/cep/e-arşiv alanlarından birine bağlıysa true'dur.</summary>
    public record WmsCurrAccCommunicationDetail(
        Guid Id,
        byte CommunicationTypeCode,
        string? CommunicationTypeDescription,
        string CommAddress,
        bool CanSendAdvert,
        bool IsConfirmed,
        bool IsDefault,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    public record WmsCurrAccPostalAddressDetail(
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

    public record WmsCurrAccAttributeDetail(
        Guid Id,
        string AttributeTypeCode,
        string? AttributeTypeDescription,
        string? AttributeCode,
        string AttributeValue);

    /// <summary>Sipariş istatistikleri. Tutar iptal siparişler hariç, belge dövizine göre ayrı ayrı toplanır.</summary>
    public record WmsCurrAccOrderStats(
        int OrderCount,
        int CancelledOrderCount,
        DateOnly? FirstOrderDate,
        DateOnly? LastOrderDate,
        List<WmsCurrencyAmount> TotalNetAmounts);

    public record WmsCurrencyAmount(string CurrencyCode, decimal Amount);
}
