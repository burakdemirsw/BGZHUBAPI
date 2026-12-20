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
    /// <remarks>WmsSyncStates.TransferModeCode da budur: mağazanın aktarımının tek yolu (RAFTAKİP → Ayarlar).</remarks>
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

    /// <summary>WmsItemTransfers.StatusCode: ürün kartının son aktarımının sonucu.</summary>
    public enum WmsItemTransferStatus : byte
    {
        Succeeded = 1,
        Warning = 2,
        Failed = 3
    }

    /// <summary>WmsItemTransferRuns.RunTypeCode.</summary>
    public enum WmsItemTransferRunType : byte
    {
        /// <summary>Mağazanın bütün ürünlerinin ilk aktarımı.</summary>
        FirstTransfer = 1,

        /// <summary>İlk aktarımdan sonra yeni ve değişen ürünler.</summary>
        Changes = 2
    }

    /// <summary>WmsItemTransferRuns.StatusCode.</summary>
    public enum WmsItemTransferRunStatus : byte
    {
        Succeeded = 1,

        /// <summary>Mağazadan okundu, bazı ürünler aktarılamadı.</summary>
        PartlyFailed = 2,

        /// <summary>Mağazadan okunamadı ya da çalışma yarıda kesildi.</summary>
        Failed = 3
    }

    /// <summary>WmsCurrAccPostalAddresses / WmsOrderPostalAddresses.AddressTypeCode.</summary>
    public enum WmsAddressType : byte
    {
        Shipping = 1,
        Billing = 2
    }

    /// <summary>WmsCommunicationTypes seed kodları.</summary>
    public enum WmsCommunicationTypeCode : byte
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

    /// <summary>WmsStock.TransTypeCode (Nebim bsTransType).</summary>
    public enum WmsStockTransType : byte
    {
        In = 1,
        Out = 2
    }

    /// <summary>WmsShelfTransactions.MovementType.</summary>
    public enum WmsShelfMovementType : byte
    {
        /// <summary>Rafa giriş (rafa yerleştirme, iade / iptal ürünün rafa dönmesi).</summary>
        In = 1,

        /// <summary>Raftan çıkış (toplama, defolu depoya ayırma).</summary>
        Out = 2,

        /// <summary>Aynı depoda raftan rafa.</summary>
        Transfer = 3,

        /// <summary>Sayım farkı (+ / -).</summary>
        Count = 4
    }

    /// <summary>WmsShelfTransactions.ReferenceType: raf hareketini doğuran iş.</summary>
    public enum WmsShelfReferenceType : byte
    {
        Order = 1,
        Claim = 2,
        Count = 3,
        Manual = 4,

        /// <summary>Raf fişi (RAFTAKİP → Raf Takip; ReferenceId = WmsShelfProcesses.Id).</summary>
        ShelfProcess = 5
    }

    /// <summary>WmsStock.ProcessCode: stok hareketinin türü (CreateWmsDatabase.sql'deki açıklamayla aynı).</summary>
    public static class WmsStockProcessCodes
    {
        /// <summary>Mal kabul (alış irsaliyesi).</summary>
        public const string Purchase = "PUR";

        /// <summary>Sipariş sevki.</summary>
        public const string OrderShipment = "ORD";

        /// <summary>İade kabul.</summary>
        public const string Claim = "CLM";

        /// <summary>Depolar arası transfer.</summary>
        public const string Transfer = "TRF";

        /// <summary>Sayım farkı.</summary>
        public const string Count = "CNT";

        /// <summary>İç fişle stok ekleme / çıkarma (Depo İşlemleri; fişin işlem tipi hareketin InnerProcessCode'undadır).</summary>
        public const string Inner = "INN";
    }

    /// <summary>
    /// WMS ayar anahtarları (dbo.WmsSettingDefinitions; değer şirket başına dbo.WmsCompanySettings). Tanım migration'la eklenir,
    /// kod yalnız okur.
    /// </summary>
    public static class WmsSettingKeys
    {
        /// <summary>İade kabul edilen ürünün gireceği depo.</summary>
        public const string ReturnWarehouseCode = "Stock.ReturnWarehouseCode";

        /// <summary>Defolu ürünün ayrıldığı depo.</summary>
        public const string DefectWarehouseCode = "Stock.DefectWarehouseCode";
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

    /// <summary>WmsOperationLogs.SeverityCode (dbo.WmsLogSeverity kod tablosu ile aynı).</summary>
    public enum WmsLogSeverityCode : byte
    {
        Info = 1,
        Warning = 2,
        Error = 3
    }

    /// <summary>
    /// WmsOperationLogs.ModuleCode değerleri (dbo.WmsOperationModule kod tablosunda tanımlıdır).
    /// Günlük tablosu tüm WMS modülleri için ortaktır; modül bu kodla ayrılır.
    /// </summary>
    public static class WmsLogModules
    {
        public const string OrderImport = "ORDERIMPORT";
        public const string OrderSync = "ORDERSYNC";
        public const string Order = "ORDER";
        public const string Invoice = "INVOICE";
        public const string Stock = "STOCK";
        public const string Claim = "CLAIM";
        public const string Product = "PRODUCT";
        public const string Customer = "CUSTOMER";
        public const string Picking = "PICKING";
        public const string Inner = "INNER";
    }

    /// <summary>WmsOperationLogs.Phase: modül içindeki adım (serbest metin, kod tablosu değildir).</summary>
    public static class WmsLogPhases
    {
        public const string Fetch = "Fetch";
        public const string Settings = "Settings";
        public const string Mapping = "Mapping";
        public const string Geography = "Geography";
        public const string Customer = "Customer";
        public const string Item = "Item";
        public const string Order = "Order";
        public const string Line = "Line";
        public const string Payment = "Payment";
        public const string Cargo = "Cargo";
    }

    /// <summary>WmsOperationLogs.Code: kaydın türü (arama ve raporlama için).</summary>
    public static class WmsLogCodes
    {
        public const string MappingCreated = "MAPPING_CREATED";
        public const string MappingMissing = "MAPPING_MISSING";
        public const string CodeTableRowCreated = "CODE_TABLE_ROW_CREATED";
        public const string ItemMissing = "ITEM_MISSING";
        public const string OrderSkipped = "ORDER_SKIPPED";
        public const string ImportFailed = "IMPORT_FAILED";
        public const string FetchFailed = "FETCH_FAILED";
        public const string OrderStatusFailed = "ORDER_STATUS_FAILED";
        public const string Warning = "WARNING";
    }

    /// <summary>
    /// Bir kaydı doğuran belgenin türü (Nebim ApplicationCode deseni; WmsStock, WmsInvoices,
    /// WmsInnerHeaders ve WmsOperationLogs aynı değerleri kullanır).
    /// </summary>
    public static class WmsApplicationCodes
    {
        public const string Order = "Order";
        public const string Invoice = "Invoice";
        public const string Claim = "Claim";
        public const string Picking = "Picking";
        public const string Inner = "Inner";
        public const string Count = "Count";
        public const string Manual = "Manual";

        /// <summary>Raf fişi (WmsShelfProcesses; RAFTAKİP → Raf Takip).</summary>
        public const string ShelfProcess = "Shelf";
    }
}
