/*
    WMS tanımlarının ana tablodaki eski ad kolonlarını siler (2. adım). 6_MoveNamesToDescTables.sql'in devamıdır.

    SIRA: adı Desc tablosundan okuyan yeni API canlıya çıktıktan SONRA. Önce çalıştırılırsa eski API (kolonu okuyan) bozulur.
    Silmeden önce arada eski API'nin açtığı ve TR adı olmayan kayıtların adını Desc tablosuna kopyalar.

    Firma veritabanlarında ve şablonda çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>
    İdempotenttir: kolon yoksa hiçbir şey yapmaz.

    Sonda AllOrderHeaders ve AllCurrAcc görünümleri yeniden kurulur (CreateWmsViews.sql'deki tanım): ikisi ofis / depo adını
    eski kolondan okuyordu; kolon silinince sp_refreshview "Invalid column name 'OfficeDescription'" verir.
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.WmsWarehouseDesc', N'U') IS NULL
BEGIN
    RAISERROR(N'İptal edildi: önce 6_MoveNamesToDescTables.sql çalıştırılır; bu script firma veritabanına ve şablona basılır.', 16, 1);
    SET NOEXEC ON;
END
GO

IF COL_LENGTH(N'dbo.WmsOffices', N'OfficeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsOfficeDesc (CompanyId, OfficeCode, LangCode, OfficeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CompanyId, m.OfficeCode, N''TR'', LTRIM(RTRIM(m.OfficeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsOffices m WHERE NULLIF(LTRIM(RTRIM(m.OfficeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsOfficeDesc d WHERE d.CompanyId = m.CompanyId AND d.OfficeCode = m.OfficeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsOffices DROP COLUMN OfficeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsWarehouses', N'WarehouseDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsWarehouseDesc (CompanyId, WarehouseCode, LangCode, WarehouseDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CompanyId, m.WarehouseCode, N''TR'', LTRIM(RTRIM(m.WarehouseDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsWarehouses m WHERE NULLIF(LTRIM(RTRIM(m.WarehouseDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsWarehouseDesc d WHERE d.CompanyId = m.CompanyId AND d.WarehouseCode = m.WarehouseCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsWarehouses DROP COLUMN WarehouseDescription;');
GO

IF COL_LENGTH(N'dbo.WmsItemTypes', N'ItemTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsItemTypeDesc (ItemTypeCode, LangCode, ItemTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.ItemTypeCode, N''TR'', LTRIM(RTRIM(m.ItemTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsItemTypes m WHERE NULLIF(LTRIM(RTRIM(m.ItemTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsItemTypeDesc d WHERE d.ItemTypeCode = m.ItemTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsItemTypes DROP COLUMN ItemTypeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsItemBarcodeTypes', N'BarcodeTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsItemBarcodeTypeDesc (BarcodeTypeCode, LangCode, BarcodeTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.BarcodeTypeCode, N''TR'', LTRIM(RTRIM(m.BarcodeTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsItemBarcodeTypes m WHERE NULLIF(LTRIM(RTRIM(m.BarcodeTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsItemBarcodeTypeDesc d WHERE d.BarcodeTypeCode = m.BarcodeTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsItemBarcodeTypes DROP COLUMN BarcodeTypeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsCommunicationTypes', N'CommunicationTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsCommunicationTypeDesc (CommunicationTypeCode, LangCode, CommunicationTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CommunicationTypeCode, N''TR'', LTRIM(RTRIM(m.CommunicationTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsCommunicationTypes m WHERE NULLIF(LTRIM(RTRIM(m.CommunicationTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsCommunicationTypeDesc d WHERE d.CommunicationTypeCode = m.CommunicationTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsCommunicationTypes DROP COLUMN CommunicationTypeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsPaymentTypes', N'PaymentTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsPaymentTypeDesc (PaymentTypeCode, LangCode, PaymentTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.PaymentTypeCode, N''TR'', LTRIM(RTRIM(m.PaymentTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsPaymentTypes m WHERE NULLIF(LTRIM(RTRIM(m.PaymentTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsPaymentTypeDesc d WHERE d.PaymentTypeCode = m.PaymentTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsPaymentTypes DROP COLUMN PaymentTypeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsCreditCardPaymentTypes', N'CreditCardPaymentTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsCreditCardPaymentTypeDesc (CreditCardPaymentTypeCode, LangCode, CreditCardPaymentTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CreditCardPaymentTypeCode, N''TR'', LTRIM(RTRIM(m.CreditCardPaymentTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsCreditCardPaymentTypes m WHERE NULLIF(LTRIM(RTRIM(m.CreditCardPaymentTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsCreditCardPaymentTypeDesc d WHERE d.CreditCardPaymentTypeCode = m.CreditCardPaymentTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsCreditCardPaymentTypes DROP COLUMN CreditCardPaymentTypeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsCashTransTypes', N'CashTransTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsCashTransTypeDesc (CashTransTypeCode, LangCode, CashTransTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CashTransTypeCode, N''TR'', LTRIM(RTRIM(m.CashTransTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsCashTransTypes m WHERE NULLIF(LTRIM(RTRIM(m.CashTransTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsCashTransTypeDesc d WHERE d.CashTransTypeCode = m.CashTransTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsCashTransTypes DROP COLUMN CashTransTypeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsBankTransTypes', N'BankTransTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsBankTransTypeDesc (BankTransTypeCode, LangCode, BankTransTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.BankTransTypeCode, N''TR'', LTRIM(RTRIM(m.BankTransTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsBankTransTypes m WHERE NULLIF(LTRIM(RTRIM(m.BankTransTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsBankTransTypeDesc d WHERE d.BankTransTypeCode = m.BankTransTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsBankTransTypes DROP COLUMN BankTransTypeDescription;');
GO

IF COL_LENGTH(N'dbo.WmsDebitTypes', N'DebitTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsDebitTypeDesc (DebitTypeCode, LangCode, DebitTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.DebitTypeCode, N''TR'', LTRIM(RTRIM(m.DebitTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsDebitTypes m WHERE NULLIF(LTRIM(RTRIM(m.DebitTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsDebitTypeDesc d WHERE d.DebitTypeCode = m.DebitTypeCode AND d.LangCode = N''TR''); ALTER TABLE dbo.WmsDebitTypes DROP COLUMN DebitTypeDescription;');
GO

-- ── Görünümler (CreateWmsViews.sql ile aynı tanım; ofis / depo adı Desc tablolarından) ──

/* ═══════════════════════════════════════════════════════════════════════
   SİPARİŞ BAŞLIKLARI (sipariş başına tek satır; liste ekranları için)
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW dbo.WmsAllOrderHeaders
AS
SELECT
      oh.OrderHeaderId
    , oh.CompanyId
    , oh.OrderNumber
    , oh.DocumentNumber
    , oh.OrderDate
    , oh.OrderTime
    , oh.OrderTypeCode
    , OrderTypeDescription = otd.OrderTypeDescription
    , oh.ProcessCode
    , ProcessDescription = prd.ProcessDescription
    , oh.StatusCode
    , StatusDescription = osd.StatusDescription
    , oh.StatusDate
    , oh.IsCancelOrder
    , oh.Description

    -- ── Cari ──
    , oh.CurrAccTypeCode
    , oh.CurrAccCode
    , CurrAccName = cud.CurrAccDescription
    , CurrAccEmail = eml.CommAddress
    , CurrAccPhone = mbl.CommAddress
    , cu.TaxNumber
    , cu.TaxOfficeCode
    , cu.IdentityNum
    , oh.IsCommercial

    -- ── Teslimat adresi ──
    , ShippingRecipient = LTRIM(RTRIM(ISNULL(shp.FirstName, N'') + N' ' + ISNULL(shp.LastName, N'')))
    , ShippingPhone = shp.Phone
    , ShippingAddress = shp.Address
    , ShippingCityCode = shp.CityCode
    , ShippingDistrictCode = shp.DistrictCode
    , ShippingCountryCode = shp.CountryCode
    , ShippingZipCode = shp.ZipCode

    -- ── Fatura adresi ──
    , BillingRecipient = LTRIM(RTRIM(ISNULL(bil.FirstName, N'') + N' ' + ISNULL(bil.LastName, N'')))
    , BillingCompanyName = bil.CompanyName
    , BillingAddress = bil.Address
    , BillingTaxNumber = bil.TaxNumber
    , BillingTaxOfficeCode = bil.TaxOfficeCode

    -- ── Ofis / depo / mağaza ──
    , oh.OfficeCode
    , OfficeDescription = ofc.OfficeDescription
    , oh.WarehouseCode
    , WarehouseDescription = whs.WarehouseDescription
    , oh.StoreCode
    , StoreDescription = str.StoreDescription

    -- ── Kargo ve ödeme ──
    , DeliveryCompanyCode = cgo.DeliveryCompanyCode
    , DeliveryCompanyDescription = dcd.DeliveryCompanyDescription
    , CargoTrackingNumber = cgo.CargoTrackingNumber
    , CargoTrackingLink = cgo.CargoTrackingLink
    , ShippedDate = cgo.ShippedDate
    , DeliveredDate = cgo.DeliveredDate
    , PaymentMethodCode = pay.PaymentMethodCode
    , PaymentMethodDescription = pmd.PaymentMethodDescription
    , PaymentAmount = pay.Amount
    , oh.IsCashOnDelivery
    , oh.ShipmentMethodCode

    -- ── Satır özeti (tutarlar belge dövizindedir) ──
    , LineCount = sum.LineCount
    , TotalQuantity = sum.TotalQuantity
    , TotalCancelQuantity = sum.TotalCancelQuantity
    , TotalGrossAmount = sum.TotalGrossAmount
    , TotalDiscount = sum.TotalDiscount
    , TotalTaxBase = sum.TotalTaxBase
    , TotalVat = sum.TotalVat
    , TotalNetAmount = sum.TotalNetAmount
    , oh.Doc_CurrencyCode
    , oh.LocalCurrencyCode
    , oh.ExchangeRate

    -- ── Kaynak ──
    , oh.ExtensionCode
    , oh.CompanyExtensionId
    , oh.SourceOrderKey
    , oh.ExternalOrderId
    , oh.ExternalPackageId
    , oh.SalesChannel
    , oh.SyncSource
    , oh.SourceLastModifiedDate
    , oh.LastSyncedDate
    , OrderCreatedDate = oh.CreatedDate
    , OrderUpdatedDate = oh.UpdatedDate
FROM dbo.WmsOrders oh
    LEFT JOIN dbo.WmsCurrAcc cu ON cu.CompanyId = oh.CompanyId AND cu.CurrAccTypeCode = oh.CurrAccTypeCode AND cu.CurrAccCode = oh.CurrAccCode
    LEFT JOIN dbo.WmsCurrAccDesc cud ON cud.CompanyId = oh.CompanyId AND cud.CurrAccTypeCode = oh.CurrAccTypeCode AND cud.CurrAccCode = oh.CurrAccCode AND cud.LangCode = N'TR'
    LEFT JOIN dbo.WmsOrderPostalAddresses shp ON shp.OrderHeaderId = oh.OrderHeaderId AND shp.AddressTypeCode = 1
    LEFT JOIN dbo.WmsOrderPostalAddresses bil ON bil.OrderHeaderId = oh.OrderHeaderId AND bil.AddressTypeCode = 2
    LEFT JOIN dbo.WmsOfficeDesc ofc ON ofc.CompanyId = oh.CompanyId AND ofc.OfficeCode = oh.OfficeCode AND ofc.LangCode = N'TR'
    LEFT JOIN dbo.WmsWarehouseDesc whs ON whs.CompanyId = oh.CompanyId AND whs.WarehouseCode = oh.WarehouseCode AND whs.LangCode = N'TR'
    LEFT JOIN dbo.WmsStores str ON str.CompanyId = oh.CompanyId AND str.StoreCode = oh.StoreCode
    LEFT JOIN dbo.WmsOrderTypeDesc otd ON otd.OrderTypeCode = oh.OrderTypeCode AND otd.LangCode = N'TR'
    LEFT JOIN dbo.WmsProcessDesc prd ON prd.ProcessCode = oh.ProcessCode AND prd.LangCode = N'TR'
    LEFT JOIN dbo.WmsOrderStatusDesc osd ON osd.StatusCode = oh.StatusCode AND osd.LangCode = N'TR'
    -- Carinin varsayılan e-posta / cep telefonu
    OUTER APPLY (
        SELECT TOP 1 cc.CommAddress
        FROM dbo.WmsCurrAccCommunications cc
        WHERE cc.CompanyId = oh.CompanyId AND cc.CurrAccTypeCode = oh.CurrAccTypeCode
          AND cc.CurrAccCode = oh.CurrAccCode AND cc.CommunicationTypeCode = 1
        ORDER BY cc.UpdatedDate DESC
    ) eml
    OUTER APPLY (
        SELECT TOP 1 cc.CommAddress
        FROM dbo.WmsCurrAccCommunications cc
        WHERE cc.CompanyId = oh.CompanyId AND cc.CurrAccTypeCode = oh.CurrAccTypeCode
          AND cc.CurrAccCode = oh.CurrAccCode AND cc.CommunicationTypeCode = 2
        ORDER BY cc.UpdatedDate DESC
    ) mbl
    OUTER APPLY (
        SELECT TOP 1 c.DeliveryCompanyCode, c.CargoTrackingNumber, c.CargoTrackingLink, c.ShippedDate, c.DeliveredDate
        FROM dbo.WmsOrderCargos c
        WHERE c.OrderHeaderId = oh.OrderHeaderId
        ORDER BY c.IsCurrent DESC, c.UpdatedDate DESC
    ) cgo
    OUTER APPLY (
        SELECT TOP 1 p.PaymentMethodCode, p.Amount
        FROM dbo.WmsOrderPayments p
        WHERE p.OrderHeaderId = oh.OrderHeaderId
        ORDER BY p.SortOrder
    ) pay
    OUTER APPLY (
        SELECT LineCount = COUNT(*),
               TotalQuantity = ISNULL(SUM(ol.Quantity), 0),
               TotalCancelQuantity = ISNULL(SUM(ol.CancelQuantity), 0),
               TotalGrossAmount = ISNULL(SUM(lc.AmountVI), 0),
               TotalDiscount = ISNULL(SUM(lc.LDiscountVI + lc.TDiscountVI), 0),
               TotalTaxBase = ISNULL(SUM(lc.TaxBase), 0),
               TotalVat = ISNULL(SUM(lc.Vat), 0),
               TotalNetAmount = ISNULL(SUM(lc.NetAmount), 0)
        FROM dbo.WmsOrderLines ol
            LEFT JOIN dbo.WmsOrderLineCurrencies lc ON lc.OrderLineId = ol.OrderLineId AND lc.CurrencyCode = ol.Doc_CurrencyCode
        WHERE ol.OrderHeaderId = oh.OrderHeaderId
    ) sum
    LEFT JOIN dbo.WmsDeliveryCompanyDesc dcd ON dcd.CompanyId = oh.CompanyId AND dcd.DeliveryCompanyCode = cgo.DeliveryCompanyCode AND dcd.LangCode = N'TR'
    LEFT JOIN dbo.WmsPaymentMethodDesc pmd ON pmd.PaymentMethodCode = pay.PaymentMethodCode AND pmd.LangCode = N'TR';
GO

/* ═══════════════════════════════════════════════════════════════════════
   CARİ HESAPLAR (kart + varsayılanlar + sipariş istatistikleri)
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW dbo.WmsAllCurrAcc
AS
SELECT
      cu.Id AS CurrAccId
    , cu.CompanyId
    , cu.CurrAccTypeCode
    , CurrAccTypeDescription = ctd.CurrAccTypeDescription
    , cu.CurrAccCode
    , CurrAccName = cud.CurrAccDescription
    , cu.FirstName
    , cu.LastName
    , cu.IsIndividualAcc
    , cu.TaxNumber
    , cu.TaxOfficeCode
    , cu.IdentityNum
    , cu.IsSubjectToEInvoice
    , cu.OfficeCode
    , OfficeDescription = ofc.OfficeDescription
    , cu.CurrencyCode
    , cu.DataLanguageCode
    , cu.IsSendAdvertSMS
    , cu.IsSendAdvertMail
    , cu.IsActive

    -- ── Kaynak (pazaryeri / website) ──
    , cu.SourceProvider
    , cu.ExternalCurrAccId

    -- ── Varsayılan iletişim ──
    , Email = eml.CommAddress
    , Mobile = mbl.CommAddress

    -- ── Varsayılan teslimat adresi ──
    , ShippingRecipient = LTRIM(RTRIM(ISNULL(sha.RecipientFirstName, N'') + N' ' + ISNULL(sha.RecipientLastName, N'')))
    , ShippingPhone = sha.RecipientPhone
    , ShippingAddress = sha.Address
    , ShippingCityCode = sha.CityCode
    , ShippingDistrictCode = sha.DistrictCode
    , ShippingCountryCode = sha.CountryCode
    , ShippingZipCode = sha.ZipCode

    -- ── Varsayılan fatura adresi ──
    , BillingCompanyName = bia.RecipientCompanyName
    , BillingAddress = bia.Address
    , BillingTaxNumber = bia.TaxNumber
    , BillingTaxOfficeCode = bia.TaxOfficeCode

    -- ── Sipariş istatistikleri (iptal siparişler hariç) ──
    , OrderCount = ord.OrderCount
    , FirstOrderDate = ord.FirstOrderDate
    , LastOrderDate = ord.LastOrderDate
    , TotalNetAmount = ord.TotalNetAmount

    , CurrAccCreatedDate = cu.CreatedDate
    , CurrAccUpdatedDate = cu.UpdatedDate
FROM dbo.WmsCurrAcc cu
    LEFT JOIN dbo.WmsCurrAccDesc cud ON cud.CompanyId = cu.CompanyId AND cud.CurrAccTypeCode = cu.CurrAccTypeCode AND cud.CurrAccCode = cu.CurrAccCode AND cud.LangCode = N'TR'
    LEFT JOIN dbo.WmsCurrAccTypeDesc ctd ON ctd.CurrAccTypeCode = cu.CurrAccTypeCode AND ctd.LangCode = N'TR'
    LEFT JOIN dbo.WmsOfficeDesc ofc ON ofc.CompanyId = cu.CompanyId AND ofc.OfficeCode = cu.OfficeCode AND ofc.LangCode = N'TR'
    LEFT JOIN dbo.WmsCurrAccDefault cdf ON cdf.CompanyId = cu.CompanyId AND cdf.CurrAccTypeCode = cu.CurrAccTypeCode AND cdf.CurrAccCode = cu.CurrAccCode
    LEFT JOIN dbo.WmsCurrAccPostalAddresses sha ON sha.PostalAddressId = cdf.ShippingAddressId
    LEFT JOIN dbo.WmsCurrAccPostalAddresses bia ON bia.PostalAddressId = cdf.BillingAddressId
    LEFT JOIN dbo.WmsCurrAccCommunications eml ON eml.CommunicationId = cdf.CommunicationId
    LEFT JOIN dbo.WmsCurrAccCommunications mbl ON mbl.CommunicationId = cdf.PersonalMobileId
    OUTER APPLY (
        SELECT OrderCount = COUNT(*),
               FirstOrderDate = MIN(o.OrderDate),
               LastOrderDate = MAX(o.OrderDate),
               TotalNetAmount = ISNULL(SUM(t.NetAmount), 0)
        FROM dbo.WmsOrders o
            OUTER APPLY (
                SELECT NetAmount = SUM(lc.NetAmount)
                FROM dbo.WmsOrderLines ol
                    LEFT JOIN dbo.WmsOrderLineCurrencies lc ON lc.OrderLineId = ol.OrderLineId AND lc.CurrencyCode = ol.Doc_CurrencyCode
                WHERE ol.OrderHeaderId = o.OrderHeaderId
            ) t
        WHERE o.CompanyId = cu.CompanyId
          AND o.CurrAccTypeCode = cu.CurrAccTypeCode
          AND o.CurrAccCode = cu.CurrAccCode
          AND o.IsCancelOrder = 0
    ) ord;
GO
