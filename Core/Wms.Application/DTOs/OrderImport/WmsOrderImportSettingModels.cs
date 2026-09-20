using System;

namespace Wms.Application.DTOs.OrderImport
{
    /// <summary>
    /// Şirket + extension bazlı sipariş aktarım ayarı (dbo.WmsOrderImportSettings).
    /// ExtensionCode boşsa satır şirketin tüm mağazaları için varsayılandır.
    /// </summary>
    public sealed record WmsOrderImportSettingResponse(
        Guid Id,
        Guid CompanyId,
        string? ExtensionCode,
        bool IsActive,
        string? ProcessCode,
        byte? OrderTypeCode,
        string? OfficeCode,
        string? WarehouseCode,
        byte? CustomerTypeCode,
        bool IsNewCustomerPerOrder,
        bool IsMatchCustomerByExternalId,
        bool IsMatchCustomerByEmail,
        string? DefaultCurrencyCode,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    public sealed record CreateWmsOrderImportSettingRequest(
        Guid CompanyId,
        string? ExtensionCode,
        bool IsActive = true,
        string? ProcessCode = null,
        byte? OrderTypeCode = null,
        string? OfficeCode = null,
        string? WarehouseCode = null,
        byte? CustomerTypeCode = null,
        bool IsNewCustomerPerOrder = false,
        bool IsMatchCustomerByExternalId = true,
        bool IsMatchCustomerByEmail = true,
        string? DefaultCurrencyCode = null);

    public sealed record UpdateWmsOrderImportSettingRequest(
        bool IsActive = true,
        string? ProcessCode = null,
        byte? OrderTypeCode = null,
        string? OfficeCode = null,
        string? WarehouseCode = null,
        byte? CustomerTypeCode = null,
        bool IsNewCustomerPerOrder = false,
        bool IsMatchCustomerByExternalId = true,
        bool IsMatchCustomerByEmail = true,
        string? DefaultCurrencyCode = null);

    /// <summary>
    /// Aktarımda kullanılan çözülmüş ayar seti.
    ///
    /// Belge kodları ve müşteri kuralları <c>WmsOrderImportSettings</c>'ten gelir; çözümleme sırası
    /// (CompanyId, ExtensionCode) satırı → (CompanyId, NULL) şirket geneli satırı → appsettings "WmsOrderSync".
    /// KDV oranları, kargo satırı, kod tablosu otomatik açma, aktarım filtreleri ve senkron penceresi
    /// şu an tablo bazında tutulmaz; değerleri appsettings ve sabit varsayılanlardan gelir.
    /// Boş bırakılabilen tek alanlar ofis/depo (boşsa şirketin varsayılan deposu) ve MinOrderDate'tir.
    /// </summary>
    public sealed record WmsResolvedOrderImportSettings(
        Guid CompanyId,
        string? ExtensionCode,
        string ProcessCode,
        byte OrderTypeCode,
        string? OfficeCode,
        string? WarehouseCode,
        string ShipmentMethodCode,
        byte CustomerTypeCode,
        bool IsNewCustomerPerOrder,
        bool IsMatchCustomerByExternalId,
        bool IsMatchCustomerByEmail,
        bool IsMatchCustomerByPhone,
        bool IsUpdateCustomerFromSource,
        string DefaultCurrencyCode,
        decimal DefaultVatRate,
        decimal ShippingFeeVatRate,
        bool IsShippingFeeAsLine,
        string ShippingFeeItemCode,
        string DefaultCountryCode,
        bool IsCreateMissingGeography,
        bool IsCreateMissingItem,
        bool IsCreateMissingMapping,
        byte DefaultOrderStatusCode,
        bool IsUpdateExistingOrders,
        bool IsSkipCancelledOrders,
        DateTime? MinOrderDate,
        int InitialLookbackDays,
        int OverlapMinutes,
        int MaxOrdersPerRun,
        int SyncIntervalMinutes);
}
