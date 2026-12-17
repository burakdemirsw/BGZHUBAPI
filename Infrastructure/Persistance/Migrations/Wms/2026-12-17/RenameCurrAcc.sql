/*
    Cari hesap adlandırması (Nebim'in terimi CurrAcc) ve iki tablo adı düzeltmesi. 2026-12-17.

    Kullanıcı kararı: firma veritabanında "Customer" yerine CurrAcc; aynı işte raf hareket defteri PickingHeaders ->
    ShelfTransactions, fiyat tipi tabloları ItemBasePriceDesc / ItemBasePriceDescriptions -> BasePrice / BasePriceDesc.
    Veritabanı, API ve panel birlikte değişir: bu betik basıldıktan sonra eski API cari ekranlarını açamaz.

      Tablolar : Customers -> CurrAcc, CustomerDesc -> CurrAccDesc, CustomerAddresses -> CurrAccPostalAddresses,
                 CustomerCommunications -> CurrAccCommunications, CustomerCommunicationTypes -> CommunicationTypes,
                 CustomerDefault -> CurrAccDefault, CustomerAttributes -> CurrAccAttributes,
                 CustomerAttributeType(Desc) -> CurrAccAttributeType(Desc), CustomerType(Desc) -> CurrAccType(Desc),
                 PickingHeaders -> ShelfTransactions, ItemBasePriceDesc -> BasePrice, ItemBasePriceDescriptions -> BasePriceDesc
      Kolonlar : CustomerTypeCode -> CurrAccTypeCode, CustomerCode -> CurrAccCode, CustomerDescription -> CurrAccDescription,
                 CustomerTypeDescription -> CurrAccTypeDescription, ExternalCustomerId -> ExternalCurrAccId,
                 sipariş aktarım ayarında IsNewCustomerPerOrder / IsMatchCustomerBy... -> ...CurrAcc...
      Kısıt ve indeks adları aynı kuralla; sistemin verdiği DEFAULT adları (DF__...) değişmez. Filtresinde eski kolon adı geçen
      iki indeks (UX_WmsCustomers_External, IX_WmsStock_Customer) kolonun adını değiştirmeye izin vermediği için önce
      kaldırılır, kolonlar değişince yeni adlarıyla aynı tanımla yeniden kurulur.
      Görünümler: WmsAllCustomers -> WmsAllCurrAcc; WmsAllOrderHeaders ve WmsAllProcessFlowLines yeni adlarla yeniden kurulur.
      Kod sayacı: SequenceCode 'Customer-<tip>' -> 'CurrAcc-<tip>'.

    Değişmeyenler: sipariş takip tabloları (WmsReturnClaim*: CustomerDescription, CustomerNote, CustomerNo), iade satırının
    CustomerNote kolonu, işlem günlüğü modül kodu CUSTOMER.

    Ana veritabanı için yazıldı (dbo.Wms*); firma veritabanlarına tools/company-db/Update-CompanyDatabases.ps1 ile Wms öneki
    atılarak basılır. İdempotenttir: her adım eski ad varsa ve yeni ad yoksa çalışır.
*/
USE BgzHub;
GO
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

-- ── Tablolar ─────────────────────────────────────────────────────────────────
IF OBJECT_ID(N'dbo.WmsCustomers', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAcc', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomers', N'WmsCurrAcc';
IF OBJECT_ID(N'dbo.WmsCustomerDesc', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccDesc', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerDesc', N'WmsCurrAccDesc';
IF OBJECT_ID(N'dbo.WmsCustomerAddresses', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccPostalAddresses', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerAddresses', N'WmsCurrAccPostalAddresses';
IF OBJECT_ID(N'dbo.WmsCustomerCommunications', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccCommunications', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerCommunications', N'WmsCurrAccCommunications';
IF OBJECT_ID(N'dbo.WmsCustomerCommunicationTypes', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCommunicationTypes', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerCommunicationTypes', N'WmsCommunicationTypes';
IF OBJECT_ID(N'dbo.WmsCustomerDefault', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccDefault', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerDefault', N'WmsCurrAccDefault';
IF OBJECT_ID(N'dbo.WmsCustomerAttributes', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccAttributes', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerAttributes', N'WmsCurrAccAttributes';
IF OBJECT_ID(N'dbo.WmsCustomerAttributeType', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccAttributeType', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerAttributeType', N'WmsCurrAccAttributeType';
IF OBJECT_ID(N'dbo.WmsCustomerAttributeTypeDesc', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccAttributeTypeDesc', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerAttributeTypeDesc', N'WmsCurrAccAttributeTypeDesc';
IF OBJECT_ID(N'dbo.WmsCustomerType', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccType', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerType', N'WmsCurrAccType';
IF OBJECT_ID(N'dbo.WmsCustomerTypeDesc', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsCurrAccTypeDesc', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsCustomerTypeDesc', N'WmsCurrAccTypeDesc';
IF OBJECT_ID(N'dbo.WmsPickingHeaders', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsShelfTransactions', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsPickingHeaders', N'WmsShelfTransactions';
IF OBJECT_ID(N'dbo.WmsItemBasePriceDesc', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsBasePrice', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsItemBasePriceDesc', N'WmsBasePrice';
IF OBJECT_ID(N'dbo.WmsItemBasePriceDescriptions', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsBasePriceDesc', N'U') IS NULL
    EXEC sp_rename N'dbo.WmsItemBasePriceDescriptions', N'WmsBasePriceDesc';
GO

-- ── Filtreli indeksler: filtresindeki kolonun adı değişemez, önce kaldırılır (aşağıda yeni adlarla kurulur) ──
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'ExternalCustomerId') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAcc') AND name = N'UX_WmsCustomers_External')
    DROP INDEX UX_WmsCustomers_External ON dbo.WmsCurrAcc;
IF COL_LENGTH(N'dbo.WmsStock', N'CustomerCode') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsStock') AND name = N'IX_WmsStock_Customer')
    DROP INDEX IX_WmsStock_Customer ON dbo.WmsStock;
GO

-- ── Kolonlar ─────────────────────────────────────────────────────────────────
IF COL_LENGTH(N'dbo.WmsClaims', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsClaims', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsClaims.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsClaims', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsClaims', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsClaims.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAcc', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAcc.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAcc', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAcc.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'ExternalCustomerId') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAcc', N'ExternalCurrAccId') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAcc.ExternalCustomerId', N'ExternalCurrAccId', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccAttributeType', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccAttributeType', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccAttributeType.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccAttributeTypeDesc', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccAttributeTypeDesc', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccAttributeTypeDesc.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccAttributes', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccAttributes', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccAttributes.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccAttributes', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccAttributes', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccAttributes.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccCommunications', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccCommunications', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccCommunications.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccCommunications', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccCommunications', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccCommunications.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccDefault', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccDefault', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccDefault.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccDefault', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccDefault', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccDefault.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccDesc', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccDesc', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccDesc.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccDesc', N'CustomerDescription') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccDesc', N'CurrAccDescription') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccDesc.CustomerDescription', N'CurrAccDescription', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccDesc', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccDesc', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccDesc.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccPostalAddresses', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccPostalAddresses', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccPostalAddresses.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccPostalAddresses', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccPostalAddresses', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccPostalAddresses.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccType', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccType', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccType.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccTypeDesc', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccTypeDesc', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccTypeDesc.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsCurrAccTypeDesc', N'CustomerTypeDescription') IS NOT NULL AND COL_LENGTH(N'dbo.WmsCurrAccTypeDesc', N'CurrAccTypeDescription') IS NULL
    EXEC sp_rename N'dbo.WmsCurrAccTypeDesc.CustomerTypeDescription', N'CurrAccTypeDescription', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsDeliveryCompany', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsDeliveryCompany', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsDeliveryCompany.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsDeliveryCompany', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsDeliveryCompany', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsDeliveryCompany.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsInnerHeaders', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsInnerHeaders', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsInnerHeaders.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsInnerHeaders', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsInnerHeaders', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsInnerHeaders.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsInvoices', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsInvoices', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsInvoices.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsInvoices', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsInvoices', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsInvoices.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsOrderImportSettings', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsOrderImportSettings', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsOrderImportSettings.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsOrderImportSettings', N'IsMatchCustomerByEmail') IS NOT NULL AND COL_LENGTH(N'dbo.WmsOrderImportSettings', N'IsMatchCurrAccByEmail') IS NULL
    EXEC sp_rename N'dbo.WmsOrderImportSettings.IsMatchCustomerByEmail', N'IsMatchCurrAccByEmail', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsOrderImportSettings', N'IsMatchCustomerByExternalId') IS NOT NULL AND COL_LENGTH(N'dbo.WmsOrderImportSettings', N'IsMatchCurrAccByExternalId') IS NULL
    EXEC sp_rename N'dbo.WmsOrderImportSettings.IsMatchCustomerByExternalId', N'IsMatchCurrAccByExternalId', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsOrderImportSettings', N'IsNewCustomerPerOrder') IS NOT NULL AND COL_LENGTH(N'dbo.WmsOrderImportSettings', N'IsNewCurrAccPerOrder') IS NULL
    EXEC sp_rename N'dbo.WmsOrderImportSettings.IsNewCustomerPerOrder', N'IsNewCurrAccPerOrder', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsOrders', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsOrders', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsOrders.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsOrders', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsOrders', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsOrders.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsStock', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsStock', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsStock.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsStock', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsStock', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsStock.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsStores', N'CustomerCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsStores', N'CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.WmsStores.CustomerCode', N'CurrAccCode', N'COLUMN';
IF COL_LENGTH(N'dbo.WmsStores', N'CustomerTypeCode') IS NOT NULL AND COL_LENGTH(N'dbo.WmsStores', N'CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.WmsStores.CustomerTypeCode', N'CurrAccTypeCode', N'COLUMN';
GO

-- ── Birincil / tekil / yabancı anahtar ve CHECK kısıtları ─────────────────────
IF OBJECT_ID(N'dbo.CK_WmsPickingHeaders_Shelf') IS NOT NULL AND OBJECT_ID(N'dbo.CK_WmsShelfTransactions_Shelf') IS NULL
    EXEC sp_rename N'dbo.CK_WmsPickingHeaders_Shelf', N'CK_WmsShelfTransactions_Shelf', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsClaims_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsClaims_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsClaims_Customers', N'FK_WmsClaims_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_City') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_City') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_City', N'FK_WmsCurrAccPostalAddresses_City', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_Companies', N'FK_WmsCurrAccPostalAddresses_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_Country') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_Country') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_Country', N'FK_WmsCurrAccPostalAddresses_Country', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_CreatedUser', N'FK_WmsCurrAccPostalAddresses_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_Customers', N'FK_WmsCurrAccPostalAddresses_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_District') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_District') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_District', N'FK_WmsCurrAccPostalAddresses_District', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_LastUpdatedUser', N'FK_WmsCurrAccPostalAddresses_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_State') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_State') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_State', N'FK_WmsCurrAccPostalAddresses_State', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAddresses_TaxOffice') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccPostalAddresses_TaxOffice') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAddresses_TaxOffice', N'FK_WmsCurrAccPostalAddresses_TaxOffice', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeTypeDesc_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeTypeDesc_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeTypeDesc_Companies', N'FK_WmsCurrAccAttributeTypeDesc_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeTypeDesc_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeTypeDesc_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeTypeDesc_CreatedUser', N'FK_WmsCurrAccAttributeTypeDesc_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeTypeDesc_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeTypeDesc_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeTypeDesc_LastUpdatedUser', N'FK_WmsCurrAccAttributeTypeDesc_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeTypeDesc_Type') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeTypeDesc_Type') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeTypeDesc_Type', N'FK_WmsCurrAccAttributeTypeDesc_Type', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeType_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeType_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeType_Companies', N'FK_WmsCurrAccAttributeType_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeType_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeType_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeType_CreatedUser', N'FK_WmsCurrAccAttributeType_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeType_CustomerType') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeType_CurrAccType') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeType_CustomerType', N'FK_WmsCurrAccAttributeType_CurrAccType', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributeType_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeType_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributeType_LastUpdatedUser', N'FK_WmsCurrAccAttributeType_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributes_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributes_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributes_Companies', N'FK_WmsCurrAccAttributes_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributes_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributes_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributes_CreatedUser', N'FK_WmsCurrAccAttributes_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributes_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributes_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributes_Customers', N'FK_WmsCurrAccAttributes_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributes_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributes_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributes_LastUpdatedUser', N'FK_WmsCurrAccAttributes_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerAttributes_Type') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccAttributes_Type') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerAttributes_Type', N'FK_WmsCurrAccAttributes_Type', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerCommunicationTypes_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCommunicationTypes_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerCommunicationTypes_CreatedUser', N'FK_WmsCommunicationTypes_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerCommunicationTypes_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCommunicationTypes_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerCommunicationTypes_LastUpdatedUser', N'FK_WmsCommunicationTypes_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerCommunications_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccCommunications_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerCommunications_Companies', N'FK_WmsCurrAccCommunications_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerCommunications_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccCommunications_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerCommunications_CreatedUser', N'FK_WmsCurrAccCommunications_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerCommunications_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccCommunications_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerCommunications_Customers', N'FK_WmsCurrAccCommunications_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerCommunications_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccCommunications_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerCommunications_LastUpdatedUser', N'FK_WmsCurrAccCommunications_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerCommunications_Types') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccCommunications_Types') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerCommunications_Types', N'FK_WmsCurrAccCommunications_Types', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_BillingAddress') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_BillingAddress') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_BillingAddress', N'FK_WmsCurrAccDefault_BillingAddress', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_Communication') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_Communication') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_Communication', N'FK_WmsCurrAccDefault_Communication', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_Companies', N'FK_WmsCurrAccDefault_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_CreatedUser', N'FK_WmsCurrAccDefault_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_Customers', N'FK_WmsCurrAccDefault_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_EArchiveEMail') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_EArchiveEMail') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_EArchiveEMail', N'FK_WmsCurrAccDefault_EArchiveEMail', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_EArchiveMobile') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_EArchiveMobile') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_EArchiveMobile', N'FK_WmsCurrAccDefault_EArchiveMobile', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_LastUpdatedUser', N'FK_WmsCurrAccDefault_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_PersonalMobile') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_PersonalMobile') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_PersonalMobile', N'FK_WmsCurrAccDefault_PersonalMobile', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_PostalAddress') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_PostalAddress') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_PostalAddress', N'FK_WmsCurrAccDefault_PostalAddress', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDefault_ShippingAddress') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDefault_ShippingAddress') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDefault_ShippingAddress', N'FK_WmsCurrAccDefault_ShippingAddress', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDesc_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDesc_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDesc_Companies', N'FK_WmsCurrAccDesc_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDesc_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDesc_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDesc_CreatedUser', N'FK_WmsCurrAccDesc_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDesc_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDesc_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDesc_Customers', N'FK_WmsCurrAccDesc_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerDesc_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccDesc_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerDesc_LastUpdatedUser', N'FK_WmsCurrAccDesc_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerTypeDesc_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccTypeDesc_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerTypeDesc_CreatedUser', N'FK_WmsCurrAccTypeDesc_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerTypeDesc_CustomerType') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccTypeDesc_CurrAccType') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerTypeDesc_CustomerType', N'FK_WmsCurrAccTypeDesc_CurrAccType', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerTypeDesc_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccTypeDesc_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerTypeDesc_LastUpdatedUser', N'FK_WmsCurrAccTypeDesc_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerType_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccType_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerType_CreatedUser', N'FK_WmsCurrAccType_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomerType_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAccType_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomerType_LastUpdatedUser', N'FK_WmsCurrAccType_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_BasePrice') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_BasePrice') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_BasePrice', N'FK_WmsCurrAcc_BasePrice', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_Companies', N'FK_WmsCurrAcc_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_CreatedUser', N'FK_WmsCurrAcc_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_CurrencyCode') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_CurrencyCode') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_CurrencyCode', N'FK_WmsCurrAcc_CurrencyCode', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_CustomerType') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_CurrAccType') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_CustomerType', N'FK_WmsCurrAcc_CurrAccType', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_LastUpdatedUser', N'FK_WmsCurrAcc_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_Offices') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_Offices') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_Offices', N'FK_WmsCurrAcc_Offices', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsCustomers_TaxOffice') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsCurrAcc_TaxOffice') IS NULL
    EXEC sp_rename N'dbo.FK_WmsCustomers_TaxOffice', N'FK_WmsCurrAcc_TaxOffice', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsDeliveryCompany_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsDeliveryCompany_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsDeliveryCompany_Customers', N'FK_WmsDeliveryCompany_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsInnerHeaders_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsInnerHeaders_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsInnerHeaders_Customers', N'FK_WmsInnerHeaders_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsInvoices_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsInvoices_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsInvoices_Customers', N'FK_WmsInvoices_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsItemBasePriceDesc_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsBasePrice_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsItemBasePriceDesc_CreatedUser', N'FK_WmsBasePrice_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsItemBasePriceDesc_CurrencyCode') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsBasePrice_CurrencyCode') IS NULL
    EXEC sp_rename N'dbo.FK_WmsItemBasePriceDesc_CurrencyCode', N'FK_WmsBasePrice_CurrencyCode', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsItemBasePriceDesc_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsBasePrice_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsItemBasePriceDesc_LastUpdatedUser', N'FK_WmsBasePrice_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsItemBasePriceDescriptions_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsBasePriceDesc_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsItemBasePriceDescriptions_CreatedUser', N'FK_WmsBasePriceDesc_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsItemBasePriceDescriptions_Desc') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsBasePriceDesc_BasePrice') IS NULL
    EXEC sp_rename N'dbo.FK_WmsItemBasePriceDescriptions_Desc', N'FK_WmsBasePriceDesc_BasePrice', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsItemBasePriceDescriptions_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsBasePriceDesc_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsItemBasePriceDescriptions_LastUpdatedUser', N'FK_WmsBasePriceDesc_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsItemBasePrices_Desc') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsItemBasePrices_BasePrice') IS NULL
    EXEC sp_rename N'dbo.FK_WmsItemBasePrices_Desc', N'FK_WmsItemBasePrices_BasePrice', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsOrderImportSettings_CustomerType') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsOrderImportSettings_CurrAccType') IS NULL
    EXEC sp_rename N'dbo.FK_WmsOrderImportSettings_CustomerType', N'FK_WmsOrderImportSettings_CurrAccType', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsOrders_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsOrders_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsOrders_Customers', N'FK_WmsOrders_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_Baskets') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_Baskets') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_Baskets', N'FK_WmsShelfTransactions_Baskets', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_Batch') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_Batch') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_Batch', N'FK_WmsShelfTransactions_Batch', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_Color') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_Color') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_Color', N'FK_WmsShelfTransactions_Color', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_Companies') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_Companies') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_Companies', N'FK_WmsShelfTransactions_Companies', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_CreatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_CreatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_CreatedUser', N'FK_WmsShelfTransactions_CreatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_FromShelf') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_FromShelf') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_FromShelf', N'FK_WmsShelfTransactions_FromShelf', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_ItemDim1') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_ItemDim1') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_ItemDim1', N'FK_WmsShelfTransactions_ItemDim1', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_Items') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_Items') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_Items', N'FK_WmsShelfTransactions_Items', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_LastUpdatedUser') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_LastUpdatedUser') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_LastUpdatedUser', N'FK_WmsShelfTransactions_LastUpdatedUser', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_PickingLines') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_PickingLines') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_PickingLines', N'FK_WmsShelfTransactions_PickingLines', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_Pickings') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_Pickings') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_Pickings', N'FK_WmsShelfTransactions_Pickings', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_ToShelf') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_ToShelf') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_ToShelf', N'FK_WmsShelfTransactions_ToShelf', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_User') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_User') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_User', N'FK_WmsShelfTransactions_User', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsPickingHeaders_Warehouses') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsShelfTransactions_Warehouses') IS NULL
    EXEC sp_rename N'dbo.FK_WmsPickingHeaders_Warehouses', N'FK_WmsShelfTransactions_Warehouses', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsStock_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsStock_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsStock_Customers', N'FK_WmsStock_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsStores_CustomerType') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsStores_CurrAccType') IS NULL
    EXEC sp_rename N'dbo.FK_WmsStores_CustomerType', N'FK_WmsStores_CurrAccType', N'OBJECT';
IF OBJECT_ID(N'dbo.FK_WmsStores_Customers') IS NOT NULL AND OBJECT_ID(N'dbo.FK_WmsStores_CurrAcc') IS NULL
    EXEC sp_rename N'dbo.FK_WmsStores_Customers', N'FK_WmsStores_CurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerAddresses') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccPostalAddresses') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerAddresses', N'PK_WmsCurrAccPostalAddresses', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerAttributeType') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccAttributeType') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerAttributeType', N'PK_WmsCurrAccAttributeType', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerAttributeTypeDesc') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccAttributeTypeDesc') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerAttributeTypeDesc', N'PK_WmsCurrAccAttributeTypeDesc', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerAttributes') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccAttributes') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerAttributes', N'PK_WmsCurrAccAttributes', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerCommunicationTypes') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCommunicationTypes') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerCommunicationTypes', N'PK_WmsCommunicationTypes', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerCommunications') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccCommunications') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerCommunications', N'PK_WmsCurrAccCommunications', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerDefault') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccDefault') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerDefault', N'PK_WmsCurrAccDefault', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerDesc') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccDesc') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerDesc', N'PK_WmsCurrAccDesc', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerType') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccType') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerType', N'PK_WmsCurrAccType', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomerTypeDesc') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAccTypeDesc') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomerTypeDesc', N'PK_WmsCurrAccTypeDesc', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsCustomers') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsCurrAcc') IS NULL
    EXEC sp_rename N'dbo.PK_WmsCustomers', N'PK_WmsCurrAcc', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsItemBasePriceDesc') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsBasePrice') IS NULL
    EXEC sp_rename N'dbo.PK_WmsItemBasePriceDesc', N'PK_WmsBasePrice', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsItemBasePriceDescriptions') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsBasePriceDesc') IS NULL
    EXEC sp_rename N'dbo.PK_WmsItemBasePriceDescriptions', N'PK_WmsBasePriceDesc', N'OBJECT';
IF OBJECT_ID(N'dbo.PK_WmsPickingHeaders') IS NOT NULL AND OBJECT_ID(N'dbo.PK_WmsShelfTransactions') IS NULL
    EXEC sp_rename N'dbo.PK_WmsPickingHeaders', N'PK_WmsShelfTransactions', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerAttributeType') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAccAttributeType') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerAttributeType', N'UQ_WmsCurrAccAttributeType', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerAttributeTypeDesc') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAccAttributeTypeDesc') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerAttributeTypeDesc', N'UQ_WmsCurrAccAttributeTypeDesc', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerAttributes') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAccAttributes') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerAttributes', N'UQ_WmsCurrAccAttributes', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerCommunicationTypes_Code') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCommunicationTypes_Code') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerCommunicationTypes_Code', N'UQ_WmsCommunicationTypes_Code', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerDefault') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAccDefault') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerDefault', N'UQ_WmsCurrAccDefault', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerDesc') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAccDesc') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerDesc', N'UQ_WmsCurrAccDesc', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerTypeDesc') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAccTypeDesc') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerTypeDesc', N'UQ_WmsCurrAccTypeDesc', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomerType_CustomerTypeCode') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAccType_CurrAccTypeCode') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomerType_CustomerTypeCode', N'UQ_WmsCurrAccType_CurrAccTypeCode', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsCustomers_CustomerCode') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsCurrAcc_CurrAccCode') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsCustomers_CustomerCode', N'UQ_WmsCurrAcc_CurrAccCode', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsItemBasePriceDesc_BasePriceCode') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsBasePrice_BasePriceCode') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsItemBasePriceDesc_BasePriceCode', N'UQ_WmsBasePrice_BasePriceCode', N'OBJECT';
IF OBJECT_ID(N'dbo.UQ_WmsItemBasePriceDescriptions') IS NOT NULL AND OBJECT_ID(N'dbo.UQ_WmsBasePriceDesc') IS NULL
    EXEC sp_rename N'dbo.UQ_WmsItemBasePriceDescriptions', N'UQ_WmsBasePriceDesc', N'OBJECT';
GO

-- ── İndeksler ────────────────────────────────────────────────────────────────
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAcc') AND name = N'IX_WmsCustomers_FirstLastName')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAcc') AND name = N'IX_WmsCurrAcc_FirstLastName')
    EXEC sp_rename N'dbo.WmsCurrAcc.IX_WmsCustomers_FirstLastName', N'IX_WmsCurrAcc_FirstLastName', N'INDEX';
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'ExternalCurrAccId') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAcc') AND name = N'UX_WmsCurrAcc_External')
    CREATE UNIQUE INDEX UX_WmsCurrAcc_External ON dbo.WmsCurrAcc (CompanyId, SourceProvider, ExternalCurrAccId)
        WHERE ExternalCurrAccId IS NOT NULL;
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAccCommunications') AND name = N'IX_WmsCustomerCommunications_CommAddress')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAccCommunications') AND name = N'IX_WmsCurrAccCommunications_CommAddress')
    EXEC sp_rename N'dbo.WmsCurrAccCommunications.IX_WmsCustomerCommunications_CommAddress', N'IX_WmsCurrAccCommunications_CommAddress', N'INDEX';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAccCommunications') AND name = N'UX_WmsCustomerCommunications')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAccCommunications') AND name = N'UX_WmsCurrAccCommunications')
    EXEC sp_rename N'dbo.WmsCurrAccCommunications.UX_WmsCustomerCommunications', N'UX_WmsCurrAccCommunications', N'INDEX';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAccPostalAddresses') AND name = N'UX_WmsCustomerAddresses_Hash')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsCurrAccPostalAddresses') AND name = N'UX_WmsCurrAccPostalAddresses_Hash')
    EXEC sp_rename N'dbo.WmsCurrAccPostalAddresses.UX_WmsCustomerAddresses_Hash', N'UX_WmsCurrAccPostalAddresses_Hash', N'INDEX';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsInvoices') AND name = N'IX_WmsInvoices_Customer')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsInvoices') AND name = N'IX_WmsInvoices_CurrAcc')
    EXEC sp_rename N'dbo.WmsInvoices.IX_WmsInvoices_Customer', N'IX_WmsInvoices_CurrAcc', N'INDEX';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsOrders') AND name = N'IX_WmsOrders_Customer')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsOrders') AND name = N'IX_WmsOrders_CurrAcc')
    EXEC sp_rename N'dbo.WmsOrders.IX_WmsOrders_Customer', N'IX_WmsOrders_CurrAcc', N'INDEX';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsShelfTransactions') AND name = N'IX_WmsPickingHeaders_Item')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsShelfTransactions') AND name = N'IX_WmsShelfTransactions_Item')
    EXEC sp_rename N'dbo.WmsShelfTransactions.IX_WmsPickingHeaders_Item', N'IX_WmsShelfTransactions_Item', N'INDEX';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsShelfTransactions') AND name = N'IX_WmsPickingHeaders_Picking')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsShelfTransactions') AND name = N'IX_WmsShelfTransactions_Picking')
    EXEC sp_rename N'dbo.WmsShelfTransactions.IX_WmsPickingHeaders_Picking', N'IX_WmsShelfTransactions_Picking', N'INDEX';
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsShelfTransactions') AND name = N'IX_WmsPickingHeaders_Reference')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsShelfTransactions') AND name = N'IX_WmsShelfTransactions_Reference')
    EXEC sp_rename N'dbo.WmsShelfTransactions.IX_WmsPickingHeaders_Reference', N'IX_WmsShelfTransactions_Reference', N'INDEX';
IF COL_LENGTH(N'dbo.WmsStock', N'CurrAccCode') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsStock') AND name = N'IX_WmsStock_CurrAcc')
    CREATE INDEX IX_WmsStock_CurrAcc ON dbo.WmsStock (CompanyId, CurrAccTypeCode, CurrAccCode, OperationDate) WHERE CurrAccCode IS NOT NULL;
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsStores') AND name = N'IX_WmsStores_Customer')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsStores') AND name = N'IX_WmsStores_CurrAcc')
    EXEC sp_rename N'dbo.WmsStores.IX_WmsStores_Customer', N'IX_WmsStores_CurrAcc', N'INDEX';
GO

-- ── Kod sayacı ───────────────────────────────────────────────────────────────
UPDATE s SET SequenceCode = N'CurrAcc-' + SUBSTRING(s.SequenceCode, 10, 50)
FROM dbo.WmsCodeSequences s
WHERE s.SequenceCode LIKE N'Customer-%'
  AND NOT EXISTS (SELECT 1 FROM dbo.WmsCodeSequences x
                  WHERE x.CompanyId = s.CompanyId AND x.SequenceCode = N'CurrAcc-' + SUBSTRING(s.SequenceCode, 10, 50));
GO

-- ── Görünümler ───────────────────────────────────────────────────────────────
DROP VIEW IF EXISTS dbo.WmsAllCustomers;
GO
/* ═══════════════════════════════════════════════════════════════════════
   CARİ HESAPLAR (kart + varsayılanlar + sipariş istatistikleri)
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW [dbo].[WmsAllCurrAcc]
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
    LEFT JOIN dbo.WmsOffices ofc ON ofc.CompanyId = cu.CompanyId AND ofc.OfficeCode = cu.OfficeCode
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

/* ═══════════════════════════════════════════════════════════════════════
   SİPARİŞ BAŞLIKLARI (sipariş başına tek satır; liste ekranları için)
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW [dbo].[WmsAllOrderHeaders]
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

    -- ── Müşteri ──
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
    LEFT JOIN dbo.WmsOffices ofc ON ofc.CompanyId = oh.CompanyId AND ofc.OfficeCode = oh.OfficeCode
    LEFT JOIN dbo.WmsWarehouses whs ON whs.CompanyId = oh.CompanyId AND whs.WarehouseCode = oh.WarehouseCode
    LEFT JOIN dbo.WmsStores str ON str.CompanyId = oh.CompanyId AND str.StoreCode = oh.StoreCode
    LEFT JOIN dbo.WmsOrderTypeDesc otd ON otd.OrderTypeCode = oh.OrderTypeCode AND otd.LangCode = N'TR'
    LEFT JOIN dbo.WmsProcessDesc prd ON prd.ProcessCode = oh.ProcessCode AND prd.LangCode = N'TR'
    LEFT JOIN dbo.WmsOrderStatusDesc osd ON osd.StatusCode = oh.StatusCode AND osd.LangCode = N'TR'
    -- Müşterinin varsayılan e-posta / cep telefonu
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
   KALAN MİKTARLAR (Nebim AllProcessFlowLines, stOrder, stShipment karşılığı)

   Sipariş satırı başına zincirin her adımında kaç adet olduğu; siparişsiz irsaliye satırları ayrıca gelir. Miktar ayrı tabloda
   tutulmaz, belgelerden hesaplanır. İade belgeleri sayılmaz (iade irsaliyesi kalan miktarı açmaz).
   İrsaliyesiz akışta (e-ticaret, peşin satış: sipariş → toplama → fatura) siparişten doğrudan kesilen fatura irsaliye yerine
   geçer: o satır sevk edilmiş de sayılır.
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW dbo.WmsAllProcessFlowLines
AS
SELECT
      ol.CompanyId
    , SourceCode = CAST(N'Order' AS NVARCHAR(10))
    , oh.ProcessCode
    , oh.OrderHeaderId
    , oh.OrderNumber
    , ol.OrderLineId
    , ShipmentHeaderId = CAST(NULL AS UNIQUEIDENTIFIER)
    , ShipmentNumber = CAST(NULL AS NVARCHAR(30))
    , ShipmentLineId = CAST(NULL AS UNIQUEIDENTIFIER)
    , oh.OfficeCode
    , oh.WarehouseCode
    , CurrAccTypeCode = oh.CurrAccTypeCode
    , CurrAccCode = oh.CurrAccCode
    , ol.ItemCode
    , ol.ColorCode
    , ol.ItemDim1Code
    , OrderQuantity = q.OrderQuantity
    , ReservedQuantity = q.ReservedQuantity
    , PickedQuantity = q.PickedQuantity
    , ShippedQuantity = q.ShippedQuantity
    , InvoicedQuantity = q.InvoicedQuantity
      -- Toplanmadan sevk / fatura edilen satır artık toplanmaz.
    , RemainingPickingQuantity = IIF(q.OrderQuantity > IIF(q.PickedQuantity > q.ShippedQuantity, q.PickedQuantity, q.ShippedQuantity),
                                     q.OrderQuantity - IIF(q.PickedQuantity > q.ShippedQuantity, q.PickedQuantity, q.ShippedQuantity), 0)
    , RemainingShipmentQuantity = IIF(q.OrderQuantity > q.ShippedQuantity, q.OrderQuantity - q.ShippedQuantity, 0)
    , RemainingInvoiceQuantity = IIF(q.OrderQuantity > q.InvoicedQuantity, q.OrderQuantity - q.InvoicedQuantity, 0)
    , ShippedNotInvoicedQuantity = IIF(q.ShippedQuantity > q.InvoicedQuantity, q.ShippedQuantity - q.InvoicedQuantity, 0)
FROM dbo.WmsOrderLines ol
INNER JOIN dbo.WmsOrders oh ON oh.OrderHeaderId = ol.OrderHeaderId
CROSS APPLY
(
    SELECT
          OrderQuantity = ol.Quantity - ol.CancelQuantity
        , ReservedQuantity = ISNULL((SELECT SUM(rl.Quantity - rl.CancelQuantity) FROM dbo.WmsReserveLines rl WHERE rl.OrderLineId = ol.OrderLineId), 0)
        , PickedQuantity = ISNULL((SELECT SUM(pl.PickedQuantity)
                                   FROM dbo.WmsPickingLines pl
                                   INNER JOIN dbo.WmsPickings pk ON pk.Id = pl.PickingId
                                   WHERE pl.OrderLineId = ol.OrderLineId AND pk.Status <> 9), 0)
        , ShippedQuantity = ISNULL((SELECT SUM(sl.Quantity)
                                    FROM dbo.WmsShipmentLines sl
                                    INNER JOIN dbo.WmsShipments sh ON sh.ShipmentHeaderId = sl.ShipmentHeaderId
                                    WHERE sl.OrderLineId = ol.OrderLineId AND sh.IsReturn = 0), 0)
                          + ISNULL((SELECT SUM(il.Quantity)
                                    FROM dbo.WmsInvoiceLines il
                                    INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                    WHERE il.OrderLineId = ol.OrderLineId AND il.ShipmentLineId IS NULL AND ih.IsReturn = 0), 0)
          -- Fatura satırı siparişe doğrudan ya da irsaliye satırı üzerinden bağlıdır; ikisi birden doluysa bir kez sayılır.
        , InvoicedQuantity = ISNULL((SELECT SUM(il.Quantity)
                                     FROM dbo.WmsInvoiceLines il
                                     INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                     WHERE il.OrderLineId = ol.OrderLineId AND ih.IsReturn = 0), 0)
                           + ISNULL((SELECT SUM(il.Quantity)
                                     FROM dbo.WmsShipmentLines sl
                                     INNER JOIN dbo.WmsInvoiceLines il ON il.ShipmentLineId = sl.ShipmentLineId AND il.OrderLineId IS NULL
                                     INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                     WHERE sl.OrderLineId = ol.OrderLineId AND ih.IsReturn = 0), 0)
) q

UNION ALL

SELECT
      sl.CompanyId
    , SourceCode = CAST(N'Shipment' AS NVARCHAR(10))
    , sh.ProcessCode
    , OrderHeaderId = CAST(NULL AS UNIQUEIDENTIFIER)
    , OrderNumber = CAST(NULL AS NVARCHAR(30))
    , OrderLineId = CAST(NULL AS UNIQUEIDENTIFIER)
    , sh.ShipmentHeaderId
    , sh.ShipmentNumber
    , sl.ShipmentLineId
    , sh.OfficeCode
    , sh.WarehouseCode
    , sh.CurrAccTypeCode
    , sh.CurrAccCode
    , sl.ItemCode
    , sl.ColorCode
    , sl.ItemDim1Code
    , OrderQuantity = 0
    , ReservedQuantity = 0
    , PickedQuantity = 0
    , ShippedQuantity = sl.Quantity
    , InvoicedQuantity = i.InvoicedQuantity
    , RemainingPickingQuantity = 0
    , RemainingShipmentQuantity = 0
    , RemainingInvoiceQuantity = IIF(sl.Quantity > i.InvoicedQuantity, sl.Quantity - i.InvoicedQuantity, 0)
    , ShippedNotInvoicedQuantity = IIF(sl.Quantity > i.InvoicedQuantity, sl.Quantity - i.InvoicedQuantity, 0)
FROM dbo.WmsShipmentLines sl
INNER JOIN dbo.WmsShipments sh ON sh.ShipmentHeaderId = sl.ShipmentHeaderId
CROSS APPLY
(
    SELECT InvoicedQuantity = ISNULL((SELECT SUM(il.Quantity)
                                      FROM dbo.WmsInvoiceLines il
                                      INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                      WHERE il.ShipmentLineId = sl.ShipmentLineId AND ih.IsReturn = 0), 0)
) i
WHERE sl.OrderLineId IS NULL AND sh.IsReturn = 0;
GO
