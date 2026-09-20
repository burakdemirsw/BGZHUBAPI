namespace Wms.Domain.Enums
{
    /// <summary>
    /// WmsOrders.Status / WmsOrderLines.Status değerleri (CreateWmsDatabase.sql ile aynı).
    /// Sağlayıcının ham durumu SourceStatus'ta kalır; buraya WmsOrderStatusMappings ile çevrilir.
    /// </summary>
    public enum WmsOrderStatus : byte
    {
        New = 0,
        Approved = 1,
        Picking = 2,
        Picked = 3,
        Packed = 4,
        Shipped = 5,
        Delivered = 6,
        Cancelled = 7,
        Returned = 8
    }

    /// <summary>WmsOrders.SyncSource / WmsIntegrationInbox.SyncSource.</summary>
    public enum WmsSyncSource : byte
    {
        Service = 1,
        Webhook = 2,
        Manual = 3
    }

    /// <summary>WmsIntegrationInbox.EntityType / WmsSyncStates.EntityType.</summary>
    public enum WmsIntegrationEntityType : byte
    {
        Order = 1,
        Claim = 2,
        Product = 3,
        Customer = 4
    }

    /// <summary>WmsIntegrationInbox.Status.</summary>
    public enum WmsInboxStatus : byte
    {
        Pending = 0,
        Processed = 1,
        Error = 2,
        Ignored = 3
    }

    /// <summary>WmsSyncStates.LastRunStatus.</summary>
    public enum WmsSyncRunStatus : byte
    {
        Success = 1,
        Error = 2
    }

    /// <summary>WmsCustomerAddresses / WmsOrderPostalAddresses.AddressTypeCode.</summary>
    public enum WmsAddressType : byte
    {
        Shipping = 1,
        Billing = 2
    }

    /// <summary>WmsCustomerCommunicationTypes seed kodları.</summary>
    public enum WmsCommunicationType : byte
    {
        Email = 1,
        Mobile = 2,
        Landline = 3,
        Fax = 4,
        Website = 5
    }

    /// <summary>WmsCurrAccType seed kodları (Nebim bsCurrAccType).</summary>
    public enum WmsCurrAccTypeCode : byte
    {
        Supplier = 1,
        Prospect = 2,
        WholesaleCustomer = 3,
        RetailCustomer = 4,
        Store = 5,
        BankAccount = 6,
        Cash = 7,
        Employee = 8,
        JobApplication = 9
    }

    /// <summary>WmsItemTypes seed kodları.</summary>
    public enum WmsItemTypeCode : byte
    {
        Product = 1,
        Material = 2,
        MixedBox = 3,
        Service = 4
    }

    /// <summary>
    /// Kod tabloları için sabitler: dil, para birimi ve sevk yöntemi varsayılanları.
    /// </summary>
    public static class WmsDefaults
    {
        public const string LangCode = "TR";
        public const string LocalCurrencyCode = "TRY";

        /// <summary>WmsShipmentMethod seed'inde "Kargo Şirketi İle".</summary>
        public const string ShipmentMethodCargo = "2";

        /// <summary>Barkodu sağlayıcıdan gelen, tipi bilinmeyen ürünler için WmsItemBarcodeTypes kodu.</summary>
        public const string MarketplaceBarcodeType = "MARKET";

        /// <summary>Kargo ücretinin hizmet satırı olarak yazıldığı ürün kodu (ItemTypeCode = 4).</summary>
        public const string ShippingFeeItemCode = "KARGO";
    }
}
