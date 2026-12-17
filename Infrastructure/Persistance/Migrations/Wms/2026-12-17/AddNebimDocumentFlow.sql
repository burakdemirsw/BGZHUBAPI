/*
    Nebim yapısındaki eksik WMS tabloları ve kolonları: irsaliye, süreç akışı kuralları, depo bakiyesi, rezervasyon, ürün kartı
    tanımları, kullanıcının deposu, ofis / depo / mağaza ayarları, cari hareket ve tahsilat.

    Nerede çalışır: ana veritabanında (BgzHub) bu hâliyle; açık firma veritabanlarında tools/company-db/Update-CompanyDatabases.ps1
    aynı script'i "Wms" önekini atarak çalıştırır. İki yerde de aynı şema olmalıdır: yeni firma veritabanı ana veritabanındaki
    tablolardan kurulur.

    - Yalnız ekler: var olan kolon, tablo ve kayıt değişmez. İdempotenttir.
    - Yeni tablolardan dbo.Users / dbo.Companies'e yabancı anahtar kurulmaz (API CLAUDE.md 5.8: WMS tablolarından ana veritabanı
      tablolarına yeni yabancı anahtar eklenmez).
    - Yeni tablolarda cari kolonları baştan CurrAccTypeCode / CurrAccCode adıyla açılır; o gün WmsCustomers'a bağlandı,
      tablo adları RenameCurrAcc.sql ile CurrAcc oldu.
    - Önkoşul: CreateWmsDatabase.sql.
*/
USE BgzHub;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO
-- RenameCurrAcc.sql basılmışsa (WmsCurrAcc varsa) bu script çalıştırılmaz: eski adları (WmsCustomers) arar, içerdiği her şey
-- o scriptten önce basılmıştır. Sondaki SET NOEXEC OFF bağlantıyı yeniden açar. Eski kolon adlarını okuyan görünüm, derlemede
-- hata vermesin diye EXEC içindedir.
IF OBJECT_ID(N'dbo.WmsCurrAcc', N'U') IS NOT NULL SET NOEXEC ON;
GO

/* ═══════════════════════════════════════════════════════════════════════
   VAR OLAN TABLOLARA EKLENEN KOLONLAR

   Zorunlu olanların varsayılanı vardır; eski kayıtlar ve bu kolonları bilmeyen kod etkilenmez.
   ═══════════════════════════════════════════════════════════════════════ */

-- WmsItems
IF COL_LENGTH(N'dbo.WmsItems', N'UnitOfMeasureCode1') IS NULL ALTER TABLE dbo.WmsItems ADD UnitOfMeasureCode1 NVARCHAR(10) NULL;  -- ölçü birimi
IF COL_LENGTH(N'dbo.WmsItems', N'UnitOfMeasureCode2') IS NULL ALTER TABLE dbo.WmsItems ADD UnitOfMeasureCode2 NVARCHAR(10) NULL;  -- ikinci birim (koli, düzine)
IF COL_LENGTH(N'dbo.WmsItems', N'UnitConvertRate') IS NULL ALTER TABLE dbo.WmsItems ADD UnitConvertRate DECIMAL(18,6) NULL;  -- bir ikinci birimde kaç birinci birim var
IF COL_LENGTH(N'dbo.WmsItems', N'ItemTaxGrCode') IS NULL ALTER TABLE dbo.WmsItems ADD ItemTaxGrCode NVARCHAR(10) NULL;  -- KDV grubu
IF COL_LENGTH(N'dbo.WmsItems', N'ProductTypeCode') IS NULL ALTER TABLE dbo.WmsItems ADD ProductTypeCode TINYINT NULL;  -- ürün türü
IF COL_LENGTH(N'dbo.WmsItems', N'ItemDimTypeCode') IS NULL ALTER TABLE dbo.WmsItems ADD ItemDimTypeCode TINYINT NULL;  -- varyant yapısı
IF COL_LENGTH(N'dbo.WmsItems', N'ProductHierarchyId') IS NULL ALTER TABLE dbo.WmsItems ADD ProductHierarchyId INT NULL;  -- hiyerarşi dalı
IF COL_LENGTH(N'dbo.WmsItems', N'UsePOS') IS NULL ALTER TABLE dbo.WmsItems ADD UsePOS BIT NOT NULL DEFAULT 1;  -- kasada satılır
IF COL_LENGTH(N'dbo.WmsItems', N'UseStore') IS NULL ALTER TABLE dbo.WmsItems ADD UseStore BIT NOT NULL DEFAULT 1;  -- mağazada kullanılır
IF COL_LENGTH(N'dbo.WmsItems', N'UseInternet') IS NULL ALTER TABLE dbo.WmsItems ADD UseInternet BIT NOT NULL DEFAULT 1;  -- internette satılır
IF COL_LENGTH(N'dbo.WmsItems', N'UseSerialNumber') IS NULL ALTER TABLE dbo.WmsItems ADD UseSerialNumber BIT NOT NULL DEFAULT 0;  -- seri numarası takibi
IF COL_LENGTH(N'dbo.WmsItems', N'UseBatch') IS NULL ALTER TABLE dbo.WmsItems ADD UseBatch BIT NOT NULL DEFAULT 0;  -- parti takibi
GO

-- WmsItemVariants
IF COL_LENGTH(N'dbo.WmsItemVariants', N'IsSalesOrderClosed') IS NULL ALTER TABLE dbo.WmsItemVariants ADD IsSalesOrderClosed BIT NOT NULL DEFAULT 0;  -- satış siparişine kapalı
IF COL_LENGTH(N'dbo.WmsItemVariants', N'IsPurchaseOrderClosed') IS NULL ALTER TABLE dbo.WmsItemVariants ADD IsPurchaseOrderClosed BIT NOT NULL DEFAULT 0;  -- alış siparişine kapalı
GO

-- WmsItemBarcodes
IF COL_LENGTH(N'dbo.WmsItemBarcodes', N'UnitOfMeasureCode') IS NULL ALTER TABLE dbo.WmsItemBarcodes ADD UnitOfMeasureCode NVARCHAR(10) NULL;  -- barkodun birimi (adet / koli barkodu)
GO

-- WmsItemAttributeType
IF COL_LENGTH(N'dbo.WmsItemAttributeType', N'ItemTypeCode') IS NULL ALTER TABLE dbo.WmsItemAttributeType ADD ItemTypeCode TINYINT NULL;  -- özellik hangi ürün tipinin; boşsa hepsinin
IF COL_LENGTH(N'dbo.WmsItemAttributeType', N'IsRequired') IS NULL ALTER TABLE dbo.WmsItemAttributeType ADD IsRequired BIT NOT NULL DEFAULT 0;  -- ürün kartında zorunlu mu
GO

-- WmsCustomers
IF COL_LENGTH(N'dbo.WmsCustomers', N'PaymentTerm') IS NULL ALTER TABLE dbo.WmsCustomers ADD PaymentTerm SMALLINT NULL;  -- varsayılan vade (gün)
IF COL_LENGTH(N'dbo.WmsCustomers', N'CreditLimit') IS NULL ALTER TABLE dbo.WmsCustomers ADD CreditLimit MONEY NULL;  -- kredi limiti; boşsa sınır yok
IF COL_LENGTH(N'dbo.WmsCustomers', N'BasePriceCode') IS NULL ALTER TABLE dbo.WmsCustomers ADD BasePriceCode NVARCHAR(30) NULL;  -- cariye uygulanan fiyat tipi
GO

-- WmsWarehouses
IF COL_LENGTH(N'dbo.WmsWarehouses', N'UseShelf') IS NULL ALTER TABLE dbo.WmsWarehouses ADD UseShelf BIT NOT NULL DEFAULT 1;  -- raf takibi var mı
IF COL_LENGTH(N'dbo.WmsWarehouses', N'PermitNegativeStock') IS NULL ALTER TABLE dbo.WmsWarehouses ADD PermitNegativeStock BIT NOT NULL DEFAULT 0;  -- eksi stoğa izin ver
GO

-- WmsOrders
IF COL_LENGTH(N'dbo.WmsOrders', N'PaymentTerm') IS NULL ALTER TABLE dbo.WmsOrders ADD PaymentTerm SMALLINT NULL;  -- vade (gün)
IF COL_LENGTH(N'dbo.WmsOrders', N'AverageDueDate') IS NULL ALTER TABLE dbo.WmsOrders ADD AverageDueDate DATE NULL;  -- ortalama vade tarihi
IF COL_LENGTH(N'dbo.WmsOrders', N'SalesUrl') IS NULL ALTER TABLE dbo.WmsOrders ADD SalesUrl NVARCHAR(200) NULL;  -- satışın yapıldığı site adresi
IF COL_LENGTH(N'dbo.WmsOrders', N'PaymentAgent') IS NULL ALTER TABLE dbo.WmsOrders ADD PaymentAgent NVARCHAR(100) NULL;  -- ödeme aracısı (sanal POS, ödeme kuruluşu)
IF COL_LENGTH(N'dbo.WmsOrders', N'SendDate') IS NULL ALTER TABLE dbo.WmsOrders ADD SendDate DATE NULL;  -- gönderim tarihi
GO

-- WmsInvoices
IF COL_LENGTH(N'dbo.WmsInvoices', N'PaymentTerm') IS NULL ALTER TABLE dbo.WmsInvoices ADD PaymentTerm SMALLINT NULL;  -- vade (gün)
IF COL_LENGTH(N'dbo.WmsInvoices', N'AverageDueDate') IS NULL ALTER TABLE dbo.WmsInvoices ADD AverageDueDate DATE NULL;  -- ortalama vade tarihi
IF COL_LENGTH(N'dbo.WmsInvoices', N'SalesUrl') IS NULL ALTER TABLE dbo.WmsInvoices ADD SalesUrl NVARCHAR(200) NULL;  -- satışın yapıldığı site adresi
IF COL_LENGTH(N'dbo.WmsInvoices', N'PaymentAgent') IS NULL ALTER TABLE dbo.WmsInvoices ADD PaymentAgent NVARCHAR(100) NULL;  -- ödeme aracısı (sanal POS, ödeme kuruluşu)
IF COL_LENGTH(N'dbo.WmsInvoices', N'PaymentDate') IS NULL ALTER TABLE dbo.WmsInvoices ADD PaymentDate DATE NULL;  -- ödeme tarihi
IF COL_LENGTH(N'dbo.WmsInvoices', N'SendDate') IS NULL ALTER TABLE dbo.WmsInvoices ADD SendDate DATE NULL;  -- gönderim tarihi
IF COL_LENGTH(N'dbo.WmsInvoices', N'IsShipmentBase') IS NULL ALTER TABLE dbo.WmsInvoices ADD IsShipmentBase BIT NOT NULL DEFAULT 0;  -- irsaliyeden mi kesildi; 1 ise depo stoğunu değiştirmez
GO

-- WmsOrderPayments
IF COL_LENGTH(N'dbo.WmsOrderPayments', N'DueDate') IS NULL ALTER TABLE dbo.WmsOrderPayments ADD DueDate DATE NULL;  -- vade
IF COL_LENGTH(N'dbo.WmsOrderPayments', N'PaidAmount') IS NULL ALTER TABLE dbo.WmsOrderPayments ADD PaidAmount DECIMAL(18,4) NOT NULL DEFAULT 0;  -- ödenen
IF COL_LENGTH(N'dbo.WmsOrderPayments', N'CanceledAmount') IS NULL ALTER TABLE dbo.WmsOrderPayments ADD CanceledAmount DECIMAL(18,4) NOT NULL DEFAULT 0;  -- iptal edilen
GO

-- WmsOrderLines
IF COL_LENGTH(N'dbo.WmsOrderLines', N'ItemTypeCode') IS NULL ALTER TABLE dbo.WmsOrderLines ADD ItemTypeCode TINYINT NULL;  -- ürün tipi
GO

-- WmsInvoiceLines
IF COL_LENGTH(N'dbo.WmsInvoiceLines', N'ItemTypeCode') IS NULL ALTER TABLE dbo.WmsInvoiceLines ADD ItemTypeCode TINYINT NULL;  -- ürün tipi
IF COL_LENGTH(N'dbo.WmsInvoiceLines', N'ShipmentLineId') IS NULL ALTER TABLE dbo.WmsInvoiceLines ADD ShipmentLineId UNIQUEIDENTIFIER NULL;  -- hangi irsaliye satırından
GO

-- WmsStock
IF COL_LENGTH(N'dbo.WmsStock', N'ItemTypeCode') IS NULL ALTER TABLE dbo.WmsStock ADD ItemTypeCode TINYINT NULL;  -- ürün tipi
IF COL_LENGTH(N'dbo.WmsStock', N'InnerProcessCode') IS NULL ALTER TABLE dbo.WmsStock ADD InnerProcessCode NVARCHAR(10) NULL;  -- hareketi iç fiş yazdıysa iç fiş kodu
IF COL_LENGTH(N'dbo.WmsStock', N'FromStoreCode') IS NULL ALTER TABLE dbo.WmsStock ADD FromStoreCode NVARCHAR(30) NULL;  -- transferde çıkış mağazası
GO

-- WmsInnerHeaders
IF COL_LENGTH(N'dbo.WmsInnerHeaders', N'Series') IS NULL ALTER TABLE dbo.WmsInnerHeaders ADD Series NVARCHAR(5) NULL;  -- belge serisi
IF COL_LENGTH(N'dbo.WmsInnerHeaders', N'SeriesNumber') IS NULL ALTER TABLE dbo.WmsInnerHeaders ADD SeriesNumber NUMERIC(19,0) NULL;  -- seri sıra numarası
IF COL_LENGTH(N'dbo.WmsInnerHeaders', N'ToStoreCode') IS NULL ALTER TABLE dbo.WmsInnerHeaders ADD ToStoreCode NVARCHAR(30) NULL;  -- transferde alıcı mağaza
IF COL_LENGTH(N'dbo.WmsInnerHeaders', N'IsInnerOrderBase') IS NULL ALTER TABLE dbo.WmsInnerHeaders ADD IsInnerOrderBase BIT NOT NULL DEFAULT 0;  -- iç siparişten (ihtiyaç talebi) mi
GO

-- WmsInnerLines
IF COL_LENGTH(N'dbo.WmsInnerLines', N'ScrapReasonCode') IS NULL ALTER TABLE dbo.WmsInnerLines ADD ScrapReasonCode NVARCHAR(10) NULL;  -- ıskarta nedeni
IF COL_LENGTH(N'dbo.WmsInnerLines', N'InnerOrderLineId') IS NULL ALTER TABLE dbo.WmsInnerLines ADD InnerOrderLineId UNIQUEIDENTIFIER NULL;  -- iç sipariş satırı; tablosu sonraki aşamada
GO

/* ═══════════════════════════════════════════════════════════════════════
   ÜRÜN KARTI TANIMLARI

   Nebim cdUnitOfMeasure, cdItemTaxGr, bsProductType, bsItemDimType, dfProductHierarchy ve cdProductHierarchyLevel karşılığı.
   Ürün türü ve varyant yapısı bütün şirketlerde aynıdır (CompanyId yok); ölçü birimi, KDV grubu ve hiyerarşi şirketindir.
   ═══════════════════════════════════════════════════════════════════════ */

-- Ölçü birimi (Nebim cdUnitOfMeasure).
IF OBJECT_ID(N'dbo.WmsUnitOfMeasure', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsUnitOfMeasure
    (
        Id                               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsUnitOfMeasure PRIMARY KEY DEFAULT NEWID(),
        CompanyId                        UNIQUEIDENTIFIER NOT NULL,
        UnitOfMeasureCode                NVARCHAR(10)     NOT NULL,
        RoundDigit                       TINYINT          NOT NULL DEFAULT 0,  -- miktarın ondalık basamağı
        InternationalUnitOfMeasureCode   NVARCHAR(10)     NULL,  -- e-Fatura birim kodu (UN/ECE): C62 adet, KGM kilogram
        IsActive                         BIT              NOT NULL DEFAULT 1,
        CreatedUserId                    UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                      DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                      DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsUnitOfMeasure_UnitOfMeasureCode UNIQUE (CompanyId, UnitOfMeasureCode)
    );
END
GO

-- Ölçü birimi adı (dil başına).
IF OBJECT_ID(N'dbo.WmsUnitOfMeasureDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsUnitOfMeasureDesc
    (
        Id                         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsUnitOfMeasureDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                  UNIQUEIDENTIFIER NOT NULL,
        UnitOfMeasureCode          NVARCHAR(10)     NOT NULL,
        LangCode                   NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        UnitOfMeasureDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId              UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId          UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsUnitOfMeasureDesc UNIQUE (CompanyId, UnitOfMeasureCode, LangCode),
        CONSTRAINT FK_WmsUnitOfMeasureDesc_UnitOfMeasure FOREIGN KEY (CompanyId, UnitOfMeasureCode) REFERENCES dbo.WmsUnitOfMeasure (CompanyId, UnitOfMeasureCode) ON DELETE CASCADE
    );
END
GO

-- KDV grubu (Nebim cdItemTaxGr + prItemTaxGrAtt). Oran üründe değil grupta durur: oran değişince ürünler tek tek güncellenmez.
IF OBJECT_ID(N'dbo.WmsItemTaxGr', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTaxGr
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTaxGr PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemTaxGrCode       NVARCHAR(10)     NOT NULL,
        PurchaseVatRate     DECIMAL(5,2)     NOT NULL DEFAULT 0,  -- alışta uygulanan KDV (Nebim prItemTaxGrAtt.PurcVatCode)
        SellVatRate         DECIMAL(5,2)     NOT NULL DEFAULT 0,  -- satışta uygulanan KDV (SellVatCode)
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTaxGr_ItemTaxGrCode UNIQUE (CompanyId, ItemTaxGrCode),
        CONSTRAINT CK_WmsItemTaxGr_Rates CHECK (PurchaseVatRate BETWEEN 0 AND 100 AND SellVatRate BETWEEN 0 AND 100)
    );
END
GO

-- KDV grubu adı (dil başına).
IF OBJECT_ID(N'dbo.WmsItemTaxGrDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTaxGrDesc
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTaxGrDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId              UNIQUEIDENTIFIER NOT NULL,
        ItemTaxGrCode          NVARCHAR(10)     NOT NULL,
        LangCode               NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemTaxGrDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTaxGrDesc UNIQUE (CompanyId, ItemTaxGrCode, LangCode),
        CONSTRAINT FK_WmsItemTaxGrDesc_ItemTaxGr FOREIGN KEY (CompanyId, ItemTaxGrCode) REFERENCES dbo.WmsItemTaxGr (CompanyId, ItemTaxGrCode) ON DELETE CASCADE
    );
END
GO

-- Ürün türü: ürün, set, hediye kartı, numune ... (Nebim bsProductType, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsProductType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProductType
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProductType PRIMARY KEY DEFAULT NEWID(),
        ProductTypeCode     TINYINT          NOT NULL,
        ItemTypeCode        TINYINT          NOT NULL DEFAULT 1,  -- hangi ürün tipine ait
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProductType_ProductTypeCode UNIQUE (ProductTypeCode),
        CONSTRAINT FK_WmsProductType_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode)
    );
END
GO

-- Ürün türü adı (dil başına).
IF OBJECT_ID(N'dbo.WmsProductTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProductTypeDesc
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProductTypeDesc PRIMARY KEY DEFAULT NEWID(),
        ProductTypeCode          TINYINT          NOT NULL,
        LangCode                 NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ProductTypeDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId            UNIQUEIDENTIFIER NOT NULL,
        CreatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId        UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProductTypeDesc UNIQUE (ProductTypeCode, LangCode),
        CONSTRAINT FK_WmsProductTypeDesc_ProductType FOREIGN KEY (ProductTypeCode) REFERENCES dbo.WmsProductType (ProductTypeCode) ON DELETE CASCADE
    );
END
GO

-- Varyant yapısı: varyantsız, renk, renk + beden (Nebim bsItemDimType, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsItemDimType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemDimType
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemDimType PRIMARY KEY DEFAULT NEWID(),
        ItemDimTypeCode     TINYINT          NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemDimType_ItemDimTypeCode UNIQUE (ItemDimTypeCode)
    );
END
GO

-- Varyant yapısı adı (dil başına).
IF OBJECT_ID(N'dbo.WmsItemDimTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemDimTypeDesc
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemDimTypeDesc PRIMARY KEY DEFAULT NEWID(),
        ItemDimTypeCode          TINYINT          NOT NULL,
        LangCode                 NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemDimTypeDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId            UNIQUEIDENTIFIER NOT NULL,
        CreatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId        UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemDimTypeDesc UNIQUE (ItemDimTypeCode, LangCode),
        CONSTRAINT FK_WmsItemDimTypeDesc_ItemDimType FOREIGN KEY (ItemDimTypeCode) REFERENCES dbo.WmsItemDimType (ItemDimTypeCode) ON DELETE CASCADE
    );
END
GO

-- Hiyerarşi seviyelerinin adı: 1 Ana Kategori, 2 1. Alt Kategori ... (Nebim dfProductHierarchyLevelNames).
IF OBJECT_ID(N'dbo.WmsProductHierarchyLevelNames', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProductHierarchyLevelNames
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProductHierarchyLevelNames PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        LevelNumber         TINYINT          NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        LevelName           NVARCHAR(50)     NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProductHierarchyLevelNames UNIQUE (CompanyId, LevelNumber, LangCode),
        CONSTRAINT CK_WmsProductHierarchyLevelNames_LevelNumber CHECK (LevelNumber BETWEEN 1 AND 10)
    );
END
GO

-- Hiyerarşi değeri: Kadın, Elbise, Triko ... (Nebim cdProductHierarchyLevel).
IF OBJECT_ID(N'dbo.WmsProductHierarchyLevel', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProductHierarchyLevel
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProductHierarchyLevel PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ProductHierarchyLevelCode   INT              NOT NULL,
        LevelNumber                 TINYINT          NOT NULL,  -- kaçıncı seviyede kullanılır (1-10)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProductHierarchyLevel_ProductHierarchyLevelCode UNIQUE (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT CK_WmsProductHierarchyLevel_LevelNumber CHECK (LevelNumber BETWEEN 1 AND 10)
    );
END
GO

-- Hiyerarşi değerinin adı (dil başına).
IF OBJECT_ID(N'dbo.WmsProductHierarchyLevelDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProductHierarchyLevelDesc
    (
        Id                                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProductHierarchyLevelDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                          UNIQUEIDENTIFIER NOT NULL,
        ProductHierarchyLevelCode          INT              NOT NULL,
        LangCode                           NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ProductHierarchyLevelDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId                      UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                  UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProductHierarchyLevelDesc UNIQUE (CompanyId, ProductHierarchyLevelCode, LangCode),
        CONSTRAINT FK_WmsProductHierarchyLevelDesc_ProductHierarchyLevel FOREIGN KEY (CompanyId, ProductHierarchyLevelCode) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode) ON DELETE CASCADE
    );
END
GO

-- Hiyerarşi dalı: seviyelerin birleşimi (Nebim dfProductHierarchy). Örnek: 1 Kadın > 2 Üst Giyim > 3 Triko.
IF OBJECT_ID(N'dbo.WmsProductHierarchy', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProductHierarchy
    (
        Id                            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProductHierarchy PRIMARY KEY DEFAULT NEWID(),
        CompanyId                     UNIQUEIDENTIFIER NOT NULL,
        ProductHierarchyId            INT              NOT NULL,  -- dalın numarası; ürün kartı buna bağlanır
        ProductHierarchyLevelCode01   INT              NOT NULL,
        ProductHierarchyLevelCode02   INT              NULL,
        ProductHierarchyLevelCode03   INT              NULL,
        ProductHierarchyLevelCode04   INT              NULL,
        ProductHierarchyLevelCode05   INT              NULL,
        ProductHierarchyLevelCode06   INT              NULL,
        ProductHierarchyLevelCode07   INT              NULL,
        ProductHierarchyLevelCode08   INT              NULL,
        ProductHierarchyLevelCode09   INT              NULL,
        ProductHierarchyLevelCode10   INT              NULL,
        IsActive                      BIT              NOT NULL DEFAULT 1,
        CreatedUserId                 UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                   DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId             UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                   DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProductHierarchy_ProductHierarchyId UNIQUE (CompanyId, ProductHierarchyId),
        CONSTRAINT FK_WmsProductHierarchy_Level01 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode01) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level02 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode02) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level03 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode03) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level04 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode04) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level05 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode05) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level06 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode06) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level07 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode07) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level08 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode08) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level09 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode09) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode),
        CONSTRAINT FK_WmsProductHierarchy_Level10 FOREIGN KEY (CompanyId, ProductHierarchyLevelCode10) REFERENCES dbo.WmsProductHierarchyLevel (CompanyId, ProductHierarchyLevelCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   SÜREÇ AKIŞI VE İŞLEM KURALLARI

   Nebim bsProcessFlow, prProcessFlowRules, prWarehouseProcessFlowRules, prProcessInfo ve dfUserPosition karşılığı.
   Belge zinciri koda gömülmez: işlem kodu başına hangi adımların kullanılacağı (sipariş, toplama, irsaliye, fatura) tanımdır.
   ═══════════════════════════════════════════════════════════════════════ */

-- Süreç adımları (Nebim bsProcessFlow, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsProcessFlow', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProcessFlow
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProcessFlow PRIMARY KEY DEFAULT NEWID(),
        ProcessFlowCode     TINYINT          NOT NULL,  -- 1 Fiyatlandırma, 2 Sipariş, 3 Rezervasyon, 4 Sevk Emri, 5 Mal Toplama, 6 Sevk İrsaliyesi, 7 Fatura, 10 Teklif, 99 ASN
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProcessFlow_ProcessFlowCode UNIQUE (ProcessFlowCode)
    );
END
GO

-- Süreç adımının adı (dil başına).
IF OBJECT_ID(N'dbo.WmsProcessFlowDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProcessFlowDesc
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProcessFlowDesc PRIMARY KEY DEFAULT NEWID(),
        ProcessFlowCode          TINYINT          NOT NULL,
        LangCode                 NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ProcessFlowDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId            UNIQUEIDENTIFIER NOT NULL,
        CreatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId        UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProcessFlowDesc UNIQUE (ProcessFlowCode, LangCode),
        CONSTRAINT FK_WmsProcessFlowDesc_ProcessFlow FOREIGN KEY (ProcessFlowCode) REFERENCES dbo.WmsProcessFlow (ProcessFlowCode) ON DELETE CASCADE
    );
END
GO

-- İşlem kodunun belge zinciri, şirket geneli (Nebim prProcessFlowRules).
IF OBJECT_ID(N'dbo.WmsProcessFlowRules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProcessFlowRules
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProcessFlowRules PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ProcessCode         NVARCHAR(10)     NOT NULL,
        ProcessFlowOrder    NVARCHAR(20)     NOT NULL,  -- adımlar sırasıyla: '2,5,6,7' = sipariş, toplama, irsaliye, fatura
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProcessFlowRules UNIQUE (CompanyId, ProcessCode),
        CONSTRAINT CK_WmsProcessFlowRules_ProcessFlowOrder CHECK (ProcessFlowOrder LIKE N'[0-9]%' AND ProcessFlowOrder NOT LIKE N'%[^0-9,]%'),
        CONSTRAINT FK_WmsProcessFlowRules_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode)
    );
END
GO

-- Depoya özel belge zinciri; satır varsa şirket geneli kuralın yerine geçer (Nebim prWarehouseProcessFlowRules).
IF OBJECT_ID(N'dbo.WmsWarehouseProcessFlowRules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsWarehouseProcessFlowRules
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsWarehouseProcessFlowRules PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ProcessCode         NVARCHAR(10)     NOT NULL,
        ProcessFlowOrder    NVARCHAR(20)     NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsWarehouseProcessFlowRules UNIQUE (CompanyId, WarehouseCode, ProcessCode),
        CONSTRAINT CK_WmsWarehouseProcessFlowRules_ProcessFlowOrder CHECK (ProcessFlowOrder LIKE N'[0-9]%' AND ProcessFlowOrder NOT LIKE N'%[^0-9,]%'),
        CONSTRAINT FK_WmsWarehouseProcessFlowRules_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsWarehouseProcessFlowRules_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode)
    );
END
GO

-- İşlem kodunun kuralları (Nebim prProcessInfo; 178 alanından yalnız kullanılacak olanlar). Satır yoksa kolon varsayılanları geçerlidir.
IF OBJECT_ID(N'dbo.WmsProcessInfo', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProcessInfo
    (
        Id                                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProcessInfo PRIMARY KEY DEFAULT NEWID(),
        CompanyId                           UNIQUEIDENTIFIER NOT NULL,
        ProcessCode                         NVARCHAR(10)     NOT NULL,
        IsVatIncluded                       BIT              NOT NULL DEFAULT 0,  -- fiyatlar KDV dahil mi girilir
        UseApproval                         BIT              NOT NULL DEFAULT 0,  -- belge onay bekler mi
        DaysDiffInvoiceAndShipment          TINYINT          NOT NULL DEFAULT 0,  -- irsaliye ile fatura arası en çok kaç gün; 0 = sınır yok
        MustBeSameMonthInvoiceAndShipment   BIT              NOT NULL DEFAULT 0,  -- irsaliye ile fatura aynı ayda mı olmalı
        AllowZeroAmountInvoice              BIT              NOT NULL DEFAULT 0,
        AllowCreditLimitExceeded            BIT              NOT NULL DEFAULT 0,  -- carinin kredi limiti aşılabilir mi
        CreditLimitExceedanceRate           DECIMAL(5,2)     NOT NULL DEFAULT 0,  -- aşılabiliyorsa en çok yüzde kaç
        IsReturnReasonRequired              BIT              NOT NULL DEFAULT 0,
        OrderLeadTime                       INT              NOT NULL DEFAULT 0,  -- siparişin varsayılan teslim süresi (gün)
        CreatedUserId                       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProcessInfo UNIQUE (CompanyId, ProcessCode),
        CONSTRAINT FK_WmsProcessInfo_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode)
    );
END
GO

-- Kullanıcının çalıştığı ofis, depo ve mağaza; belge ve toplama ekranları bununla açılır (Nebim dfUserPosition).
IF OBJECT_ID(N'dbo.WmsUserPositions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsUserPositions
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsUserPositions PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        UserId              UNIQUEIDENTIFIER NOT NULL,  -- ana veritabanındaki kullanıcı; yabancı anahtar kurulmaz
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NULL,
        StoreCode           NVARCHAR(30)     NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsUserPositions_UserId UNIQUE (CompanyId, UserId),
        CONSTRAINT FK_WmsUserPositions_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsUserPositions_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsUserPositions_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode)
    );
END
GO

-- Ofise, depoya ya da mağazaya özel ayar değeri (Nebim dfOfficeDefault, dfStoreDefault). Öncelik: depo / mağaza satırı, ofis satırı,
-- WmsCompanySettings, tanımdaki varsayılan.
IF OBJECT_ID(N'dbo.WmsLocationSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsLocationSettings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsLocationSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SettingKey          NVARCHAR(100)    NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NULL,
        StoreCode           NVARCHAR(30)     NULL,
        Value               NVARCHAR(4000)   NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsLocationSettings UNIQUE (CompanyId, SettingKey, OfficeCode, WarehouseCode, StoreCode),
        CONSTRAINT FK_WmsLocationSettings_Definition FOREIGN KEY (SettingKey) REFERENCES dbo.WmsSettingDefinitions (SettingKey),
        CONSTRAINT FK_WmsLocationSettings_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsLocationSettings_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsLocationSettings_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   DEPO BAKİYESİ VE REZERVASYON

   Depo stoğunun defteri WmsStock, bakiyesi WmsWarehouseStock'tır. Raf stoğu (WmsShelfStock) ayrıdır; rafların toplamı depo
   bakiyesini geçemez, aradaki fark rafa yerleşmemiş üründür.
   ═══════════════════════════════════════════════════════════════════════ */

-- Depo + ürün + renk + beden + parti başına tek satır bakiye. Yalnız WmsStock'a yazan stok servisi günceller, elle değiştirilmez.
IF OBJECT_ID(N'dbo.WmsWarehouseStock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsWarehouseStock
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsWarehouseStock PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ItemTypeCode        TINYINT          NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        In_Quantity         INT              NOT NULL DEFAULT 0,  -- depoya giren toplam miktar
        Out_Quantity        INT              NOT NULL DEFAULT 0,  -- depodan çıkan toplam miktar
        LastMovementDate    DATETIME2        NULL,
        RowVersion          ROWVERSION       NOT NULL,  -- eşzamanlı belgelerde stok yarışını önlemek için
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsWarehouseStock_Quantity CHECK (In_Quantity >= 0 AND Out_Quantity >= 0),
        CONSTRAINT FK_WmsWarehouseStock_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsWarehouseStock_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode),
        CONSTRAINT FK_WmsWarehouseStock_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsWarehouseStock_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsWarehouseStock_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsWarehouseStock_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode)
    );
    CREATE UNIQUE INDEX UX_WmsWarehouseStock ON dbo.WmsWarehouseStock (CompanyId, WarehouseCode, ItemCode, ColorCode, ItemDim1Code, BatchCode);
    CREATE INDEX IX_WmsWarehouseStock_Item ON dbo.WmsWarehouseStock (CompanyId, ItemCode, ColorCode, ItemDim1Code) INCLUDE (In_Quantity, Out_Quantity);
END
GO

-- Rezervasyon başlığı: siparişe stok ayırma (Nebim trReserveHeader).
IF OBJECT_ID(N'dbo.WmsReserves', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReserves
    (
        ReserveHeaderId       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReserves PRIMARY KEY DEFAULT NEWID(),
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        ProcessCode           NVARCHAR(10)     NOT NULL,
        ReserveNumber         NVARCHAR(30)     NOT NULL,
        ReserveDate           DATE             NOT NULL,
        ReserveTime           TIME             NOT NULL DEFAULT '00:00:00',
        Description           NVARCHAR(MAX)    NULL,
        InternalDescription   NVARCHAR(MAX)    NULL,
        CurrAccTypeCode       TINYINT          NOT NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode           NVARCHAR(30)     NOT NULL,
        OfficeCode            NVARCHAR(30)     NOT NULL,
        WarehouseCode         NVARCHAR(30)     NOT NULL,
        StoreCode             NVARCHAR(30)     NULL,
        IsCompleted           BIT              NOT NULL DEFAULT 0,
        IsPrinted             BIT              NOT NULL DEFAULT 0,
        IsLocked              BIT              NOT NULL DEFAULT 0,
        ApplicationCode       NVARCHAR(10)     NULL,  -- belgeyi doğuran kayıt: Order, Invoice, Picking, Manual ...
        ApplicationId         UNIQUEIDENTIFIER NULL,
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReserves_ReserveNumber UNIQUE (CompanyId, ReserveNumber),
        CONSTRAINT FK_WmsReserves_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode),
        CONSTRAINT FK_WmsReserves_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsReserves_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsReserves_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsReserves_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode)
    );
    CREATE INDEX IX_WmsReserves_Date ON dbo.WmsReserves (CompanyId, ReserveDate);
END
GO

-- Rezervasyon satırı: hangi sipariş satırı için kaç adet ayrıldı (Nebim trReserveLine).
IF OBJECT_ID(N'dbo.WmsReserveLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReserveLines
    (
        ReserveLineId       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReserveLines PRIMARY KEY DEFAULT NEWID(),
        ReserveHeaderId     UNIQUEIDENTIFIER NOT NULL,
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SortOrder           INT              NOT NULL,
        OrderLineId         UNIQUEIDENTIFIER NOT NULL,  -- ürün, renk ve beden sipariş satırından okunur
        BatchCode           NVARCHAR(20)     NULL,
        Quantity            INT              NOT NULL,
        CancelQuantity      INT              NOT NULL DEFAULT 0,  -- bırakılan miktar
        LineDescription     NVARCHAR(MAX)    NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReserveLines_SortOrder UNIQUE (ReserveHeaderId, SortOrder),
        CONSTRAINT CK_WmsReserveLines_Quantity CHECK (Quantity > 0 AND CancelQuantity >= 0 AND CancelQuantity <= Quantity),
        CONSTRAINT FK_WmsReserveLines_Reserves FOREIGN KEY (ReserveHeaderId) REFERENCES dbo.WmsReserves (ReserveHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsReserveLines_OrderLines FOREIGN KEY (OrderLineId) REFERENCES dbo.WmsOrderLines (OrderLineId),
        CONSTRAINT FK_WmsReserveLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode)
    );
    CREATE INDEX IX_WmsReserveLines_OrderLine ON dbo.WmsReserveLines (OrderLineId);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   İRSALİYE

   Nebim trShipmentHeader / trShipmentLine karşılığı. Satış, alış, mağazaya transfer ve iade irsaliyesi aynı tablodadır; türünü işlem
   kodu (ProcessCode), hareket tipi (TransTypeCode) ve iade işareti (IsReturn) belirler. İrsaliye varsa depo stoğunu irsaliye değiştirir.
   ═══════════════════════════════════════════════════════════════════════ */

-- İrsaliye başlığı (Nebim trShipmentHeader).
IF OBJECT_ID(N'dbo.WmsShipments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShipments
    (
        ShipmentHeaderId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShipments PRIMARY KEY DEFAULT NEWID(),
        CompanyId                  UNIQUEIDENTIFIER NOT NULL,
        TransTypeCode              TINYINT          NOT NULL,  -- 1 Giriş (alış), 2 Çıkış (satış), 3 Transfer
        ProcessCode                NVARCHAR(10)     NOT NULL,
        ShipmentNumber             NVARCHAR(30)     NOT NULL,
        IsReturn                   BIT              NOT NULL DEFAULT 0,
        ShipmentDate               DATE             NOT NULL,
        ShipmentTime               TIME             NOT NULL DEFAULT '00:00:00',
        OperationDate              DATE             NOT NULL,  -- fiili sevk tarihi
        OperationTime              TIME             NOT NULL DEFAULT '00:00:00',
        Series                     NVARCHAR(5)      NULL,
        SeriesNumber               NUMERIC(19,0)    NULL,
        DocumentNumber             NVARCHAR(100)    NULL,  -- alış irsaliyesinde tedarikçinin irsaliye numarası
        Description                NVARCHAR(MAX)    NULL,
        InternalDescription        NVARCHAR(MAX)    NULL,
        CurrAccTypeCode            TINYINT          NOT NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode                NVARCHAR(30)     NOT NULL,
        ShippingPostalAddressId    UNIQUEIDENTIFIER NULL,
        BillingPostalAddressId     UNIQUEIDENTIFIER NULL,
        ShipmentMethodCode         NVARCHAR(10)     NULL,
        DeliveryCompanyCode        NVARCHAR(10)     NULL,
        LogisticsCompanyBOL        NVARCHAR(30)     NULL,  -- taşıyıcının sevk belgesi numarası
        OfficeCode                 NVARCHAR(30)     NOT NULL,
        WarehouseCode              NVARCHAR(30)     NOT NULL,
        StoreCode                  NVARCHAR(30)     NULL,
        ToOfficeCode               NVARCHAR(30)     NULL,  -- transferde alıcı taraf
        ToWarehouseCode            NVARCHAR(30)     NULL,
        ToStoreCode                NVARCHAR(30)     NULL,
        IsOrderBase                BIT              NOT NULL DEFAULT 0,  -- siparişten mi kesildi
        IsCompleted                BIT              NOT NULL DEFAULT 0,
        IsPrinted                  BIT              NOT NULL DEFAULT 0,
        IsLocked                   BIT              NOT NULL DEFAULT 0,
        CompletedDate              DATETIME2        NULL,
        IsTransferApproved         BIT              NOT NULL DEFAULT 0,  -- transferde alıcı teslim aldı mı
        TransferApprovedDate       DATETIME2        NULL,
        TransferApprovedByUserId   UNIQUEIDENTIFIER NULL,
        ApplicationCode            NVARCHAR(10)     NULL,  -- belgeyi doğuran kayıt: Order, Invoice, Picking, Manual ...
        ApplicationId              UNIQUEIDENTIFIER NULL,
        CreatedUserId              UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId          UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShipments_ShipmentNumber UNIQUE (CompanyId, ShipmentNumber),
        CONSTRAINT CK_WmsShipments_TransType CHECK (TransTypeCode IN (1, 2, 3)),
        CONSTRAINT CK_WmsShipments_Transfer CHECK (TransTypeCode <> 3 OR ToWarehouseCode IS NOT NULL),
        CONSTRAINT FK_WmsShipments_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode),
        CONSTRAINT FK_WmsShipments_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsShipments_ShippingPostalAddress FOREIGN KEY (ShippingPostalAddressId) REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
        CONSTRAINT FK_WmsShipments_BillingPostalAddress FOREIGN KEY (BillingPostalAddressId) REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
        CONSTRAINT FK_WmsShipments_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WmsShipmentMethod (ShipmentMethodCode),
        CONSTRAINT FK_WmsShipments_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsShipments_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsShipments_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsShipments_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode),
        CONSTRAINT FK_WmsShipments_ToOffices FOREIGN KEY (CompanyId, ToOfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsShipments_ToWarehouses FOREIGN KEY (CompanyId, ToOfficeCode, ToWarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsShipments_ToStores FOREIGN KEY (CompanyId, ToStoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode)
    );
    CREATE INDEX IX_WmsShipments_CurrAcc ON dbo.WmsShipments (CompanyId, CurrAccTypeCode, CurrAccCode, ShipmentDate);
    CREATE INDEX IX_WmsShipments_ShipmentDate ON dbo.WmsShipments (CompanyId, ShipmentDate);
    CREATE INDEX IX_WmsShipments_Application ON dbo.WmsShipments (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
END
GO

-- İrsaliye satırı (Nebim trShipmentLine). Belge bağı satırdadır: bir irsaliye birkaç siparişi toplayabilir.
IF OBJECT_ID(N'dbo.WmsShipmentLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShipmentLines
    (
        ShipmentLineId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShipmentLines PRIMARY KEY DEFAULT NEWID(),
        ShipmentHeaderId         UNIQUEIDENTIFIER NOT NULL,
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        SortOrder                INT              NOT NULL,
        ItemTypeCode             TINYINT          NULL,
        ItemCode                 NVARCHAR(100)    NOT NULL,
        ColorCode                NVARCHAR(30)     NULL,
        ItemDim1Code             NVARCHAR(30)     NULL,
        BatchCode                NVARCHAR(20)     NULL,
        UsedBarcode              NVARCHAR(100)    NULL,
        SerialNumber             NVARCHAR(100)    NULL,
        ManufactureDate          DATE             NULL,
        ExpiryDate               DATE             NULL,
        Quantity                 INT              NOT NULL,
        PriceCurrencyCode        NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        Price                    MONEY            NOT NULL DEFAULT 0,
        LineDescription          NVARCHAR(MAX)    NULL,
        ReturnReasonCode         NVARCHAR(10)     NULL,
        DeliveryCompanyBarcode   NVARCHAR(30)     NULL,
        LogisticsPackageNumber   NVARCHAR(30)     NULL,  -- koli numarası
        OrderLineId              UNIQUEIDENTIFIER NULL,  -- hangi sipariş satırından
        ReserveLineId            UNIQUEIDENTIFIER NULL,
        PickingLineId            UNIQUEIDENTIFIER NULL,
        IsInvoiced               BIT              NOT NULL DEFAULT 0,  -- faturalanan satır değiştirilemez ve silinemez
        CreatedUserId            UNIQUEIDENTIFIER NOT NULL,
        CreatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId        UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShipmentLines_SortOrder UNIQUE (ShipmentHeaderId, SortOrder),
        CONSTRAINT CK_WmsShipmentLines_Quantity CHECK (Quantity > 0),
        CONSTRAINT FK_WmsShipmentLines_Shipments FOREIGN KEY (ShipmentHeaderId) REFERENCES dbo.WmsShipments (ShipmentHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsShipmentLines_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode),
        CONSTRAINT FK_WmsShipmentLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsShipmentLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsShipmentLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsShipmentLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsShipmentLines_PriceCurrencyCode FOREIGN KEY (PriceCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsShipmentLines_OrderLines FOREIGN KEY (OrderLineId) REFERENCES dbo.WmsOrderLines (OrderLineId),
        CONSTRAINT FK_WmsShipmentLines_ReserveLines FOREIGN KEY (ReserveLineId) REFERENCES dbo.WmsReserveLines (ReserveLineId),
        CONSTRAINT FK_WmsShipmentLines_PickingLines FOREIGN KEY (PickingLineId) REFERENCES dbo.WmsPickingLines (PickingLineId)
    );
    CREATE INDEX IX_WmsShipmentLines_OrderLine ON dbo.WmsShipmentLines (OrderLineId) WHERE OrderLineId IS NOT NULL;
    CREATE INDEX IX_WmsShipmentLines_Item ON dbo.WmsShipmentLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
END
GO

-- İrsaliyenin kesildiği andaki sevk adresi; cari adresi sonradan değişse de belge değişmez.
IF OBJECT_ID(N'dbo.WmsShipmentPostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShipmentPostalAddresses
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShipmentPostalAddresses PRIMARY KEY DEFAULT NEWID(),
        ShipmentHeaderId    UNIQUEIDENTIFIER NOT NULL,
        FirstName           NVARCHAR(60)     NULL,
        LastName            NVARCHAR(60)     NULL,
        CompanyName         NVARCHAR(200)    NULL,
        Phone               NVARCHAR(50)     NULL,
        Address             NVARCHAR(1000)   NOT NULL,
        CountryCode         NVARCHAR(10)     NULL,
        StateCode           NVARCHAR(10)     NULL,
        CityCode            NVARCHAR(10)     NULL,
        DistrictCode        NVARCHAR(30)     NULL,
        QuarterName         NVARCHAR(200)    NULL,
        ZipCode             NVARCHAR(20)     NULL,
        TaxOfficeCode       NVARCHAR(20)     NULL,
        TaxNumber           NVARCHAR(20)     NULL,
        IdentityNum         NVARCHAR(20)     NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShipmentPostalAddresses_ShipmentHeaderId UNIQUE (ShipmentHeaderId),
        CONSTRAINT FK_WmsShipmentPostalAddresses_Shipments FOREIGN KEY (ShipmentHeaderId) REFERENCES dbo.WmsShipments (ShipmentHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsShipmentPostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsShipmentPostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsShipmentPostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsShipmentPostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode),
        CONSTRAINT FK_WmsShipmentPostalAddresses_TaxOffice FOREIGN KEY (TaxOfficeCode) REFERENCES dbo.WmsTaxOffice (TaxOfficeCode)
    );
END
GO

-- İade irsaliyesi satırını asıl irsaliye satırına bağlar (Nebim tpShipmentReturn).
IF OBJECT_ID(N'dbo.WmsShipmentReturns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShipmentReturns
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShipmentReturns PRIMARY KEY DEFAULT NEWID(),
        CompanyId              UNIQUEIDENTIFIER NOT NULL,
        ShipmentLineId         UNIQUEIDENTIFIER NOT NULL,  -- asıl irsaliye satırı
        ReturnShipmentLineId   UNIQUEIDENTIFIER NOT NULL,  -- iade irsaliyesi satırı
        ReturnQuantity         INT              NOT NULL,
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShipmentReturns UNIQUE (ShipmentLineId, ReturnShipmentLineId),
        CONSTRAINT CK_WmsShipmentReturns_Quantity CHECK (ReturnQuantity > 0),
        CONSTRAINT FK_WmsShipmentReturns_ShipmentLines FOREIGN KEY (ShipmentLineId) REFERENCES dbo.WmsShipmentLines (ShipmentLineId),
        CONSTRAINT FK_WmsShipmentReturns_ReturnShipmentLines FOREIGN KEY (ReturnShipmentLineId) REFERENCES dbo.WmsShipmentLines (ShipmentLineId)
    );
    CREATE INDEX IX_WmsShipmentReturns_ReturnShipmentLine ON dbo.WmsShipmentReturns (ReturnShipmentLineId);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   ISKARTA NEDENİ

   İç fiş satırında ürünün neden ıskartaya ayrıldığı (Nebim cdScrapReason).
   ═══════════════════════════════════════════════════════════════════════ */

-- Iskarta nedeni; şirket tanımlar.
IF OBJECT_ID(N'dbo.WmsScrapReason', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsScrapReason
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsScrapReason PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ScrapReasonCode     NVARCHAR(10)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsScrapReason_ScrapReasonCode UNIQUE (CompanyId, ScrapReasonCode)
    );
END
GO

-- Iskarta nedeni adı (dil başına).
IF OBJECT_ID(N'dbo.WmsScrapReasonDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsScrapReasonDesc
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsScrapReasonDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        ScrapReasonCode          NVARCHAR(10)     NOT NULL,
        LangCode                 NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ScrapReasonDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId            UNIQUEIDENTIFIER NOT NULL,
        CreatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId        UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsScrapReasonDesc UNIQUE (CompanyId, ScrapReasonCode, LangCode),
        CONSTRAINT FK_WmsScrapReasonDesc_ScrapReason FOREIGN KEY (CompanyId, ScrapReasonCode) REFERENCES dbo.WmsScrapReason (CompanyId, ScrapReasonCode) ON DELETE CASCADE
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   CARİ HAREKET VE TAHSİLAT

   Nebim trCurrAccBook (cari defteri) ile deftere yazan belgeler: tahsilat (trPayment...), kredi kartı (trCreditCardPayment...), kasa
   (trCash...), banka (trBank...) ve dekont (trDebit...). Banka hesabı ve kasa ayrı tablo değildir: cari tipi 6 Banka Hesabı ve
   7 Nakit Kasa olan cari kartlarıdır. Her satırın tutarı para birimi başına ayrı tabloda durur (belge ve yerel para birimi).
   ═══════════════════════════════════════════════════════════════════════ */

-- Ödeme tipi: nakit, kredi kartı, havale ... (Nebim bsPaymentType, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsPaymentTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentTypes
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentTypes PRIMARY KEY DEFAULT NEWID(),
        PaymentTypeCode          TINYINT          NOT NULL,
        PaymentTypeDescription   NVARCHAR(200)    NOT NULL,
        IsActive                 BIT              NOT NULL DEFAULT 1,
        CreatedUserId            UNIQUEIDENTIFIER NOT NULL,
        CreatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId        UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentTypes_PaymentTypeCode UNIQUE (PaymentTypeCode)
    );
END
GO

-- Kredi kartı işlem tipi (Nebim bsCreditCardPaymentType, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsCreditCardPaymentTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCreditCardPaymentTypes
    (
        Id                                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCreditCardPaymentTypes PRIMARY KEY DEFAULT NEWID(),
        CreditCardPaymentTypeCode          TINYINT          NOT NULL,
        CreditCardPaymentTypeDescription   NVARCHAR(200)    NOT NULL,
        IsActive                           BIT              NOT NULL DEFAULT 1,
        CreatedUserId                      UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                  UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCreditCardPaymentTypes_CreditCardPaymentTypeCode UNIQUE (CreditCardPaymentTypeCode)
    );
END
GO

-- Kasa işlem tipi (Nebim bsCashTransType, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsCashTransTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCashTransTypes
    (
        Id                         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCashTransTypes PRIMARY KEY DEFAULT NEWID(),
        CashTransTypeCode          TINYINT          NOT NULL,
        CashTransTypeDescription   NVARCHAR(200)    NOT NULL,
        IsActive                   BIT              NOT NULL DEFAULT 1,
        CreatedUserId              UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId          UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCashTransTypes_CashTransTypeCode UNIQUE (CashTransTypeCode)
    );
END
GO

-- Banka işlem tipi (Nebim bsBankTransType, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsBankTransTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBankTransTypes
    (
        Id                         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBankTransTypes PRIMARY KEY DEFAULT NEWID(),
        BankTransTypeCode          TINYINT          NOT NULL,
        BankTransTypeDescription   NVARCHAR(200)    NOT NULL,
        IsActive                   BIT              NOT NULL DEFAULT 1,
        CreatedUserId              UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId          UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBankTransTypes_BankTransTypeCode UNIQUE (BankTransTypeCode)
    );
END
GO

-- Dekont tipi (Nebim bsDebitType, kodlar aynı).
IF OBJECT_ID(N'dbo.WmsDebitTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDebitTypes
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDebitTypes PRIMARY KEY DEFAULT NEWID(),
        DebitTypeCode          TINYINT          NOT NULL,
        DebitTypeDescription   NVARCHAR(200)    NOT NULL,
        IsActive               BIT              NOT NULL DEFAULT 1,
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDebitTypes_DebitTypeCode UNIQUE (DebitTypeCode)
    );
END
GO

-- Kredi kartı tahsilatı / iadesi başlığı (Nebim trCreditCardPaymentHeader).
IF OBJECT_ID(N'dbo.WmsCreditCardPayments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCreditCardPayments
    (
        CreditCardPaymentHeaderId   UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCreditCardPayments PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CreditCardPaymentTypeCode   TINYINT          NOT NULL,
        CreditCardPaymentNumber     NVARCHAR(30)     NOT NULL,
        PaymentDate                 DATE             NOT NULL,
        PaymentTime                 TIME             NOT NULL DEFAULT '00:00:00',
        DocumentNumber              NVARCHAR(100)    NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        Description                 NVARCHAR(500)    NULL,
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        StoreCode                   NVARCHAR(30)     NULL,
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        IsCompleted                 BIT              NOT NULL DEFAULT 0,
        IsPrinted                   BIT              NOT NULL DEFAULT 0,
        IsLocked                    BIT              NOT NULL DEFAULT 0,
        ApplicationCode             NVARCHAR(10)     NULL,  -- belgeyi doğuran kayıt: Order, Invoice, Picking, Manual ...
        ApplicationId               UNIQUEIDENTIFIER NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCreditCardPayments_CreditCardPaymentNumber UNIQUE (CompanyId, CreditCardPaymentNumber),
        CONSTRAINT FK_WmsCreditCardPayments_Types FOREIGN KEY (CreditCardPaymentTypeCode) REFERENCES dbo.WmsCreditCardPaymentTypes (CreditCardPaymentTypeCode),
        CONSTRAINT FK_WmsCreditCardPayments_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsCreditCardPayments_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsCreditCardPayments_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode),
        CONSTRAINT FK_WmsCreditCardPayments_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCreditCardPayments_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
    CREATE INDEX IX_WmsCreditCardPayments_CurrAcc ON dbo.WmsCreditCardPayments (CompanyId, CurrAccTypeCode, CurrAccCode, PaymentDate);
    CREATE INDEX IX_WmsCreditCardPayments_Application ON dbo.WmsCreditCardPayments (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
END
GO

-- Kredi kartı satırı (Nebim trCreditCardPaymentLine).
IF OBJECT_ID(N'dbo.WmsCreditCardPaymentLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCreditCardPaymentLines
    (
        CreditCardPaymentLineId      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCreditCardPaymentLines PRIMARY KEY DEFAULT NEWID(),
        CreditCardPaymentHeaderId    UNIQUEIDENTIFIER NOT NULL,
        CompanyId                    UNIQUEIDENTIFIER NOT NULL,
        SortOrder                    INT              NOT NULL,
        BankCurrAccTypeCode          TINYINT          NULL,  -- paranın yatacağı banka hesabı (cari tipi 6)
        BankCurrAccCode              NVARCHAR(30)     NULL,
        PaymentProviderCode          NVARCHAR(20)     NULL,  -- sanal POS / ödeme kuruluşu
        MaskedCardNumber             NVARCHAR(30)     NULL,  -- yalnız maskeli numara; açık kart numarası yazılmaz
        CreditCardInstallmentCount   TINYINT          NOT NULL DEFAULT 1,
        InstallmentStartDate         DATE             NULL,
        ProvisionNumber              NVARCHAR(50)     NULL,  -- bankanın onay numarası
        LineDescription              NVARCHAR(500)    NULL,
        Doc_CurrencyCode             NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        CurrAccCurrencyCode          NVARCHAR(10)     NOT NULL DEFAULT N'TRY',  -- carinin para birimi
        CurrAccExchangeRate          DECIMAL(18,6)    NOT NULL DEFAULT 1,
        CurrAccAmount                MONEY            NOT NULL DEFAULT 0,  -- tutarın carinin para birimindeki karşılığı
        CreatedUserId                UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                  DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId            UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                  DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCreditCardPaymentLines_SortOrder UNIQUE (CreditCardPaymentHeaderId, SortOrder),
        CONSTRAINT FK_WmsCreditCardPaymentLines_CreditCardPayments FOREIGN KEY (CreditCardPaymentHeaderId) REFERENCES dbo.WmsCreditCardPayments (CreditCardPaymentHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCreditCardPaymentLines_BankCurrAcc FOREIGN KEY (CompanyId, BankCurrAccTypeCode, BankCurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsCreditCardPaymentLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCreditCardPaymentLines_CurrAccCurrencyCode FOREIGN KEY (CurrAccCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Kredi kartı satırının tutarı, para birimi başına (Nebim trCreditCardPaymentLineCurrency).
IF OBJECT_ID(N'dbo.WmsCreditCardPaymentLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCreditCardPaymentLineCurrencies
    (
        Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCreditCardPaymentLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        CreditCardPaymentLineId   UNIQUEIDENTIFIER NOT NULL,
        CurrencyCode              NVARCHAR(10)     NOT NULL,
        ExchangeRate              DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode      NVARCHAR(10)     NOT NULL,
        Amount                    MONEY            NOT NULL DEFAULT 0,
        CreatedUserId             UNIQUEIDENTIFIER NOT NULL,
        CreatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId         UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCreditCardPaymentLineCurrencies UNIQUE (CreditCardPaymentLineId, CurrencyCode),
        CONSTRAINT FK_WmsCreditCardPaymentLineCurrencies_CreditCardPaymentLines FOREIGN KEY (CreditCardPaymentLineId) REFERENCES dbo.WmsCreditCardPaymentLines (CreditCardPaymentLineId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCreditCardPaymentLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCreditCardPaymentLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Kasa fişi başlığı (Nebim trCashHeader).
IF OBJECT_ID(N'dbo.WmsCashTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCashTransactions
    (
        CashHeaderId          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCashTransactions PRIMARY KEY DEFAULT NEWID(),
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        CashTransTypeCode     TINYINT          NOT NULL,
        CashTransNumber       NVARCHAR(30)     NOT NULL,
        DocumentDate          DATE             NOT NULL,
        DocumentTime          TIME             NOT NULL DEFAULT '00:00:00',
        DocumentNumber        NVARCHAR(100)    NULL,
        CashCurrAccTypeCode   TINYINT          NOT NULL DEFAULT 7,  -- kasa kartı (cari tipi 7)
        CashCurrAccCode       NVARCHAR(30)     NOT NULL,
        Description           NVARCHAR(500)    NULL,
        OfficeCode            NVARCHAR(30)     NOT NULL,
        StoreCode             NVARCHAR(30)     NULL,
        Doc_CurrencyCode      NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode     NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate          DECIMAL(18,6)    NOT NULL DEFAULT 1,
        IsCompleted           BIT              NOT NULL DEFAULT 0,
        IsPrinted             BIT              NOT NULL DEFAULT 0,
        IsLocked              BIT              NOT NULL DEFAULT 0,
        ApplicationCode       NVARCHAR(10)     NULL,  -- belgeyi doğuran kayıt: Order, Invoice, Picking, Manual ...
        ApplicationId         UNIQUEIDENTIFIER NULL,
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCashTransactions_CashTransNumber UNIQUE (CompanyId, CashTransNumber),
        CONSTRAINT FK_WmsCashTransactions_Types FOREIGN KEY (CashTransTypeCode) REFERENCES dbo.WmsCashTransTypes (CashTransTypeCode),
        CONSTRAINT FK_WmsCashTransactions_CashCurrAcc FOREIGN KEY (CompanyId, CashCurrAccTypeCode, CashCurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsCashTransactions_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsCashTransactions_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode),
        CONSTRAINT FK_WmsCashTransactions_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCashTransactions_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
    CREATE INDEX IX_WmsCashTransactions_CashCurrAcc ON dbo.WmsCashTransactions (CompanyId, CashCurrAccCode, DocumentDate);
    CREATE INDEX IX_WmsCashTransactions_Application ON dbo.WmsCashTransactions (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
END
GO

-- Kasa fişi satırı: kimden alındı / kime ödendi (Nebim trCashLine).
IF OBJECT_ID(N'dbo.WmsCashTransactionLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCashTransactionLines
    (
        CashLineId            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCashTransactionLines PRIMARY KEY DEFAULT NEWID(),
        CashHeaderId          UNIQUEIDENTIFIER NOT NULL,
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        SortOrder             INT              NOT NULL,
        CurrAccTypeCode       TINYINT          NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode           NVARCHAR(30)     NULL,
        LineDescription       NVARCHAR(500)    NULL,
        Doc_CurrencyCode      NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        CurrAccCurrencyCode   NVARCHAR(10)     NOT NULL DEFAULT N'TRY',  -- carinin para birimi
        CurrAccExchangeRate   DECIMAL(18,6)    NOT NULL DEFAULT 1,
        CurrAccAmount         MONEY            NOT NULL DEFAULT 0,  -- tutarın carinin para birimindeki karşılığı
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCashTransactionLines_SortOrder UNIQUE (CashHeaderId, SortOrder),
        CONSTRAINT FK_WmsCashTransactionLines_CashTransactions FOREIGN KEY (CashHeaderId) REFERENCES dbo.WmsCashTransactions (CashHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCashTransactionLines_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsCashTransactionLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCashTransactionLines_CurrAccCurrencyCode FOREIGN KEY (CurrAccCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Kasa satırının tutarı, para birimi başına (Nebim trCashLineCurrency).
IF OBJECT_ID(N'dbo.WmsCashTransactionLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCashTransactionLineCurrencies
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCashTransactionLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        CashLineId             UNIQUEIDENTIFIER NOT NULL,
        CurrencyCode           NVARCHAR(10)     NOT NULL,
        ExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode   NVARCHAR(10)     NOT NULL,
        Debit                  MONEY            NOT NULL DEFAULT 0,  -- borç
        Credit                 MONEY            NOT NULL DEFAULT 0,  -- alacak
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCashTransactionLineCurrencies UNIQUE (CashLineId, CurrencyCode),
        CONSTRAINT FK_WmsCashTransactionLineCurrencies_CashTransactionLines FOREIGN KEY (CashLineId) REFERENCES dbo.WmsCashTransactionLines (CashLineId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCashTransactionLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCashTransactionLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Banka fişi başlığı: gelen / giden havale, para yatırma, virman (Nebim trBankHeader).
IF OBJECT_ID(N'dbo.WmsBankTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBankTransactions
    (
        BankHeaderId        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBankTransactions PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BankTransTypeCode   TINYINT          NOT NULL,
        BankTransNumber     NVARCHAR(30)     NOT NULL,
        DocumentDate        DATE             NOT NULL,
        DocumentTime        TIME             NOT NULL DEFAULT '00:00:00',
        DocumentNumber      NVARCHAR(100)    NULL,
        Description         NVARCHAR(500)    NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        StoreCode           NVARCHAR(30)     NULL,
        Doc_CurrencyCode    NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode   NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate        DECIMAL(18,6)    NOT NULL DEFAULT 1,
        IsCompleted         BIT              NOT NULL DEFAULT 0,
        IsPrinted           BIT              NOT NULL DEFAULT 0,
        IsLocked            BIT              NOT NULL DEFAULT 0,
        ApplicationCode     NVARCHAR(10)     NULL,  -- belgeyi doğuran kayıt: Order, Invoice, Picking, Manual ...
        ApplicationId       UNIQUEIDENTIFIER NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBankTransactions_BankTransNumber UNIQUE (CompanyId, BankTransNumber),
        CONSTRAINT FK_WmsBankTransactions_Types FOREIGN KEY (BankTransTypeCode) REFERENCES dbo.WmsBankTransTypes (BankTransTypeCode),
        CONSTRAINT FK_WmsBankTransactions_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsBankTransactions_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode),
        CONSTRAINT FK_WmsBankTransactions_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsBankTransactions_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
    CREATE INDEX IX_WmsBankTransactions_DocumentDate ON dbo.WmsBankTransactions (CompanyId, DocumentDate);
    CREATE INDEX IX_WmsBankTransactions_Application ON dbo.WmsBankTransactions (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
END
GO

-- Banka fişi satırı (Nebim trBankLine).
IF OBJECT_ID(N'dbo.WmsBankTransactionLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBankTransactionLines
    (
        BankLineId            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBankTransactionLines PRIMARY KEY DEFAULT NEWID(),
        BankHeaderId          UNIQUEIDENTIFIER NOT NULL,
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        SortOrder             INT              NOT NULL,
        BankCurrAccTypeCode   TINYINT          NOT NULL DEFAULT 6,  -- banka hesabı kartı (cari tipi 6)
        BankCurrAccCode       NVARCHAR(30)     NOT NULL,
        IsBankDebited         BIT              NOT NULL DEFAULT 0,  -- 1: hesaba para girdi, 0: hesaptan çıktı
        CurrAccTypeCode       TINYINT          NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode           NVARCHAR(30)     NULL,
        DueDate               DATE             NULL,
        DocumentNumber        NVARCHAR(100)    NULL,
        LineDescription       NVARCHAR(500)    NULL,
        BankReferenceNumber   NVARCHAR(50)     NULL,
        RelatedIban           NVARCHAR(34)     NULL,  -- karşı tarafın IBAN numarası
        Doc_CurrencyCode      NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        CurrAccCurrencyCode   NVARCHAR(10)     NOT NULL DEFAULT N'TRY',  -- carinin para birimi
        CurrAccExchangeRate   DECIMAL(18,6)    NOT NULL DEFAULT 1,
        CurrAccAmount         MONEY            NOT NULL DEFAULT 0,  -- tutarın carinin para birimindeki karşılığı
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBankTransactionLines_SortOrder UNIQUE (BankHeaderId, SortOrder),
        CONSTRAINT FK_WmsBankTransactionLines_BankTransactions FOREIGN KEY (BankHeaderId) REFERENCES dbo.WmsBankTransactions (BankHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsBankTransactionLines_BankCurrAcc FOREIGN KEY (CompanyId, BankCurrAccTypeCode, BankCurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsBankTransactionLines_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsBankTransactionLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsBankTransactionLines_CurrAccCurrencyCode FOREIGN KEY (CurrAccCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
    CREATE INDEX IX_WmsBankTransactionLines_BankCurrAcc ON dbo.WmsBankTransactionLines (CompanyId, BankCurrAccCode);
END
GO

-- Banka satırının tutarı, para birimi başına (Nebim trBankLineCurrency).
IF OBJECT_ID(N'dbo.WmsBankTransactionLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBankTransactionLineCurrencies
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBankTransactionLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        BankLineId             UNIQUEIDENTIFIER NOT NULL,
        CurrencyCode           NVARCHAR(10)     NOT NULL,
        ExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode   NVARCHAR(10)     NOT NULL,
        Amount                 MONEY            NOT NULL DEFAULT 0,
        TransferCharges        MONEY            NOT NULL DEFAULT 0,  -- havale masrafı
        TaxAmount              MONEY            NOT NULL DEFAULT 0,  -- BSMV ve benzeri vergiler
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBankTransactionLineCurrencies UNIQUE (BankLineId, CurrencyCode),
        CONSTRAINT FK_WmsBankTransactionLineCurrencies_BankTransactionLines FOREIGN KEY (BankLineId) REFERENCES dbo.WmsBankTransactionLines (BankLineId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsBankTransactionLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsBankTransactionLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Borç / alacak dekontu başlığı (Nebim trDebitHeader).
IF OBJECT_ID(N'dbo.WmsDebits', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDebits
    (
        DebitHeaderId       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDebits PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        DebitTypeCode       TINYINT          NOT NULL,
        DebitNumber         NVARCHAR(30)     NOT NULL,
        DocumentDate        DATE             NOT NULL,
        DocumentTime        TIME             NOT NULL DEFAULT '00:00:00',
        DocumentNumber      NVARCHAR(100)    NULL,
        CurrAccTypeCode     TINYINT          NOT NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode         NVARCHAR(30)     NOT NULL,
        Description         NVARCHAR(500)    NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        StoreCode           NVARCHAR(30)     NULL,
        Doc_CurrencyCode    NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode   NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate        DECIMAL(18,6)    NOT NULL DEFAULT 1,
        IsCompleted         BIT              NOT NULL DEFAULT 0,
        IsPrinted           BIT              NOT NULL DEFAULT 0,
        IsLocked            BIT              NOT NULL DEFAULT 0,
        ApplicationCode     NVARCHAR(10)     NULL,  -- belgeyi doğuran kayıt: Order, Invoice, Picking, Manual ...
        ApplicationId       UNIQUEIDENTIFIER NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDebits_DebitNumber UNIQUE (CompanyId, DebitNumber),
        CONSTRAINT FK_WmsDebits_Types FOREIGN KEY (DebitTypeCode) REFERENCES dbo.WmsDebitTypes (DebitTypeCode),
        CONSTRAINT FK_WmsDebits_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsDebits_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsDebits_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode),
        CONSTRAINT FK_WmsDebits_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsDebits_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
    CREATE INDEX IX_WmsDebits_CurrAcc ON dbo.WmsDebits (CompanyId, CurrAccTypeCode, CurrAccCode, DocumentDate);
    CREATE INDEX IX_WmsDebits_Application ON dbo.WmsDebits (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
END
GO

-- Dekont satırı (Nebim trDebitLine).
IF OBJECT_ID(N'dbo.WmsDebitLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDebitLines
    (
        DebitLineId         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDebitLines PRIMARY KEY DEFAULT NEWID(),
        DebitHeaderId       UNIQUEIDENTIFIER NOT NULL,
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SortOrder           INT              NOT NULL,
        DueDate             DATE             NOT NULL,  -- vade
        LineDescription     NVARCHAR(500)    NULL,
        Doc_CurrencyCode    NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDebitLines_SortOrder UNIQUE (DebitHeaderId, SortOrder),
        CONSTRAINT FK_WmsDebitLines_Debits FOREIGN KEY (DebitHeaderId) REFERENCES dbo.WmsDebits (DebitHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDebitLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Dekont satırının tutarı, para birimi başına (Nebim trDebitLineCurrency).
IF OBJECT_ID(N'dbo.WmsDebitLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDebitLineCurrencies
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDebitLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        DebitLineId            UNIQUEIDENTIFIER NOT NULL,
        CurrencyCode           NVARCHAR(10)     NOT NULL,
        ExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode   NVARCHAR(10)     NOT NULL,
        Debit                  MONEY            NOT NULL DEFAULT 0,  -- borç
        Credit                 MONEY            NOT NULL DEFAULT 0,  -- alacak
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDebitLineCurrencies UNIQUE (DebitLineId, CurrencyCode),
        CONSTRAINT FK_WmsDebitLineCurrencies_DebitLines FOREIGN KEY (DebitLineId) REFERENCES dbo.WmsDebitLines (DebitLineId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDebitLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsDebitLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Tahsilat / ödeme başlığı: faturanın ya da siparişin nasıl kapandığı (Nebim trPaymentHeader).
IF OBJECT_ID(N'dbo.WmsPayments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPayments
    (
        PaymentHeaderId     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPayments PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        PaymentNumber       NVARCHAR(30)     NOT NULL,
        DocumentDate        DATE             NOT NULL,
        DocumentTime        TIME             NOT NULL DEFAULT '00:00:00',
        DocumentNumber      NVARCHAR(100)    NULL,
        DueDate             DATE             NULL,
        CurrAccTypeCode     TINYINT          NOT NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode         NVARCHAR(30)     NOT NULL,
        Description         NVARCHAR(500)    NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        StoreCode           NVARCHAR(30)     NULL,
        Doc_CurrencyCode    NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode   NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate        DECIMAL(18,6)    NOT NULL DEFAULT 1,
        IsCompleted         BIT              NOT NULL DEFAULT 0,
        IsPrinted           BIT              NOT NULL DEFAULT 0,
        IsLocked            BIT              NOT NULL DEFAULT 0,
        ApplicationCode     NVARCHAR(10)     NULL,  -- belgeyi doğuran kayıt: Order, Invoice, Picking, Manual ...
        ApplicationId       UNIQUEIDENTIFIER NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPayments_PaymentNumber UNIQUE (CompanyId, PaymentNumber),
        CONSTRAINT FK_WmsPayments_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsPayments_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsPayments_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode),
        CONSTRAINT FK_WmsPayments_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsPayments_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
    CREATE INDEX IX_WmsPayments_CurrAcc ON dbo.WmsPayments (CompanyId, CurrAccTypeCode, CurrAccCode, DocumentDate);
    CREATE INDEX IX_WmsPayments_Application ON dbo.WmsPayments (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
END
GO

-- Tahsilat / ödeme satırı (Nebim trPaymentLine).
IF OBJECT_ID(N'dbo.WmsPaymentLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentLines
    (
        PaymentLineId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentLines PRIMARY KEY DEFAULT NEWID(),
        PaymentHeaderId           UNIQUEIDENTIFIER NOT NULL,
        CompanyId                 UNIQUEIDENTIFIER NOT NULL,
        SortOrder                 INT              NOT NULL,
        PaymentTypeCode           TINYINT          NOT NULL,
        LineDescription           NVARCHAR(500)    NULL,
        Doc_CurrencyCode          NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        CreditCardPaymentLineId   UNIQUEIDENTIFIER NULL,  -- ödemenin asıl belgesi: ödeme tipine göre yalnız biri dolar
        CashLineId                UNIQUEIDENTIFIER NULL,
        BankLineId                UNIQUEIDENTIFIER NULL,
        DebitLineId               UNIQUEIDENTIFIER NULL,
        OrderPaymentId            UNIQUEIDENTIFIER NULL,  -- siparişin ödeme planı satırı (WmsOrderPayments)
        CreatedUserId             UNIQUEIDENTIFIER NOT NULL,
        CreatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId         UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentLines_SortOrder UNIQUE (PaymentHeaderId, SortOrder),
        CONSTRAINT FK_WmsPaymentLines_Payments FOREIGN KEY (PaymentHeaderId) REFERENCES dbo.WmsPayments (PaymentHeaderId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsPaymentLines_Types FOREIGN KEY (PaymentTypeCode) REFERENCES dbo.WmsPaymentTypes (PaymentTypeCode),
        CONSTRAINT FK_WmsPaymentLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsPaymentLines_CreditCardPaymentLines FOREIGN KEY (CreditCardPaymentLineId) REFERENCES dbo.WmsCreditCardPaymentLines (CreditCardPaymentLineId),
        CONSTRAINT FK_WmsPaymentLines_CashTransactionLines FOREIGN KEY (CashLineId) REFERENCES dbo.WmsCashTransactionLines (CashLineId),
        CONSTRAINT FK_WmsPaymentLines_BankTransactionLines FOREIGN KEY (BankLineId) REFERENCES dbo.WmsBankTransactionLines (BankLineId),
        CONSTRAINT FK_WmsPaymentLines_DebitLines FOREIGN KEY (DebitLineId) REFERENCES dbo.WmsDebitLines (DebitLineId),
        CONSTRAINT FK_WmsPaymentLines_OrderPayments FOREIGN KEY (OrderPaymentId) REFERENCES dbo.WmsOrderPayments (Id)
    );
    CREATE INDEX IX_WmsPaymentLines_OrderPayment ON dbo.WmsPaymentLines (OrderPaymentId) WHERE OrderPaymentId IS NOT NULL;
END
GO

-- Tahsilat satırının tutarı, para birimi başına (Nebim trPaymentLineCurrency).
IF OBJECT_ID(N'dbo.WmsPaymentLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentLineCurrencies
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        PaymentLineId          UNIQUEIDENTIFIER NOT NULL,
        CurrencyCode           NVARCHAR(10)     NOT NULL,
        ExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode   NVARCHAR(10)     NOT NULL,
        Amount                 MONEY            NOT NULL DEFAULT 0,
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentLineCurrencies UNIQUE (PaymentLineId, CurrencyCode),
        CONSTRAINT FK_WmsPaymentLineCurrencies_PaymentLines FOREIGN KEY (PaymentLineId) REFERENCES dbo.WmsPaymentLines (PaymentLineId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsPaymentLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsPaymentLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

-- Cari hareket defteri (Nebim trCurrAccBook). Bakiye ve ekstre buradan okunur; satır silinmez, ters kayıtla düzeltilir.
IF OBJECT_ID(N'dbo.WmsCurrAccBook', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccBook
    (
        CurrAccBookId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccBook PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 1,
        CurrAccTypeCode             TINYINT          NOT NULL,  -- cari tipi: 1 Tedarikçi, 3 Toptan Müşteri, 4 Perakende Müşteri, 5 Mağaza ...
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        DocumentDate                DATE             NOT NULL,
        DocumentTime                TIME             NOT NULL DEFAULT '00:00:00',
        DocumentNumber              NVARCHAR(100)    NULL,
        DueDate                     DATE             NOT NULL,  -- vade
        LineDescription             NVARCHAR(MAX)    NULL,
        RefNumber                   NVARCHAR(30)     NULL,  -- deftere yazan belgenin numarası
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        StoreCode                   NVARCHAR(30)     NULL,
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ApplicationCode             NVARCHAR(10)     NOT NULL,  -- satırı yazan belge: Invoice, Payment, CCPay, Cash, Bank, Debit
        ApplicationId               UNIQUEIDENTIFIER NULL,
        BaseApplicationCode         NVARCHAR(10)     NULL,  -- asıl belge: tahsilatın kapattığı fatura / sipariş
        BaseApplicationId           UNIQUEIDENTIFIER NULL,
        DebitTypeCode               TINYINT          NULL,
        BankTransTypeCode           TINYINT          NULL,
        CashTransTypeCode           TINYINT          NULL,
        CreditCardPaymentTypeCode   TINYINT          NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsCurrAccBook_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsCurrAccBook_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsCurrAccBook_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode),
        CONSTRAINT FK_WmsCurrAccBook_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCurrAccBook_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCurrAccBook_DebitTypes FOREIGN KEY (DebitTypeCode) REFERENCES dbo.WmsDebitTypes (DebitTypeCode),
        CONSTRAINT FK_WmsCurrAccBook_BankTransTypes FOREIGN KEY (BankTransTypeCode) REFERENCES dbo.WmsBankTransTypes (BankTransTypeCode),
        CONSTRAINT FK_WmsCurrAccBook_CashTransTypes FOREIGN KEY (CashTransTypeCode) REFERENCES dbo.WmsCashTransTypes (CashTransTypeCode),
        CONSTRAINT FK_WmsCurrAccBook_CreditCardPaymentTypes FOREIGN KEY (CreditCardPaymentTypeCode) REFERENCES dbo.WmsCreditCardPaymentTypes (CreditCardPaymentTypeCode)
    );
    CREATE INDEX IX_WmsCurrAccBook_CurrAcc ON dbo.WmsCurrAccBook (CompanyId, CurrAccTypeCode, CurrAccCode, DocumentDate);
    CREATE INDEX IX_WmsCurrAccBook_Application ON dbo.WmsCurrAccBook (ApplicationCode, ApplicationId);
    CREATE INDEX IX_WmsCurrAccBook_BaseApplication ON dbo.WmsCurrAccBook (BaseApplicationCode, BaseApplicationId) WHERE BaseApplicationId IS NOT NULL;
END
GO

-- Cari hareketin tutarı, para birimi başına (Nebim trCurrAccBookCurrency).
IF OBJECT_ID(N'dbo.WmsCurrAccBookCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccBookCurrencies
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccBookCurrencies PRIMARY KEY DEFAULT NEWID(),
        CurrAccBookId          UNIQUEIDENTIFIER NOT NULL,
        CurrencyCode           NVARCHAR(10)     NOT NULL,
        ExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode   NVARCHAR(10)     NOT NULL,
        Debit                  MONEY            NOT NULL DEFAULT 0,  -- borç
        Credit                 MONEY            NOT NULL DEFAULT 0,  -- alacak
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccBookCurrencies UNIQUE (CurrAccBookId, CurrencyCode),
        CONSTRAINT FK_WmsCurrAccBookCurrencies_CurrAccBook FOREIGN KEY (CurrAccBookId) REFERENCES dbo.WmsCurrAccBook (CurrAccBookId) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccBookCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCurrAccBookCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   YENİ KOLONLARIN YABANCI ANAHTARLARI VE İNDEKSLERİ

   Tanım tabloları açıldıktan sonra kurulur.
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.FK_WmsItems_UnitOfMeasure1', N'F') IS NULL
    ALTER TABLE dbo.WmsItems ADD CONSTRAINT FK_WmsItems_UnitOfMeasure1
        FOREIGN KEY (CompanyId, UnitOfMeasureCode1) REFERENCES dbo.WmsUnitOfMeasure (CompanyId, UnitOfMeasureCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsItems_UnitOfMeasure2', N'F') IS NULL
    ALTER TABLE dbo.WmsItems ADD CONSTRAINT FK_WmsItems_UnitOfMeasure2
        FOREIGN KEY (CompanyId, UnitOfMeasureCode2) REFERENCES dbo.WmsUnitOfMeasure (CompanyId, UnitOfMeasureCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsItems_ItemTaxGr', N'F') IS NULL
    ALTER TABLE dbo.WmsItems ADD CONSTRAINT FK_WmsItems_ItemTaxGr
        FOREIGN KEY (CompanyId, ItemTaxGrCode) REFERENCES dbo.WmsItemTaxGr (CompanyId, ItemTaxGrCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsItems_ProductType', N'F') IS NULL
    ALTER TABLE dbo.WmsItems ADD CONSTRAINT FK_WmsItems_ProductType
        FOREIGN KEY (ProductTypeCode) REFERENCES dbo.WmsProductType (ProductTypeCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsItems_ItemDimType', N'F') IS NULL
    ALTER TABLE dbo.WmsItems ADD CONSTRAINT FK_WmsItems_ItemDimType
        FOREIGN KEY (ItemDimTypeCode) REFERENCES dbo.WmsItemDimType (ItemDimTypeCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsItems_ProductHierarchy', N'F') IS NULL
    ALTER TABLE dbo.WmsItems ADD CONSTRAINT FK_WmsItems_ProductHierarchy
        FOREIGN KEY (CompanyId, ProductHierarchyId) REFERENCES dbo.WmsProductHierarchy (CompanyId, ProductHierarchyId);
GO
IF OBJECT_ID(N'dbo.FK_WmsItemBarcodes_UnitOfMeasure', N'F') IS NULL
    ALTER TABLE dbo.WmsItemBarcodes ADD CONSTRAINT FK_WmsItemBarcodes_UnitOfMeasure
        FOREIGN KEY (CompanyId, UnitOfMeasureCode) REFERENCES dbo.WmsUnitOfMeasure (CompanyId, UnitOfMeasureCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsItemAttributeType_ItemTypes', N'F') IS NULL
    ALTER TABLE dbo.WmsItemAttributeType ADD CONSTRAINT FK_WmsItemAttributeType_ItemTypes
        FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsCustomers_BasePrice', N'F') IS NULL
    ALTER TABLE dbo.WmsCustomers ADD CONSTRAINT FK_WmsCustomers_BasePrice
        FOREIGN KEY (BasePriceCode) REFERENCES dbo.WmsItemBasePriceDesc (BasePriceCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsOrderLines_ItemTypes', N'F') IS NULL
    ALTER TABLE dbo.WmsOrderLines ADD CONSTRAINT FK_WmsOrderLines_ItemTypes
        FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsInvoiceLines_ItemTypes', N'F') IS NULL
    ALTER TABLE dbo.WmsInvoiceLines ADD CONSTRAINT FK_WmsInvoiceLines_ItemTypes
        FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsInvoiceLines_ShipmentLines', N'F') IS NULL
    ALTER TABLE dbo.WmsInvoiceLines ADD CONSTRAINT FK_WmsInvoiceLines_ShipmentLines
        FOREIGN KEY (ShipmentLineId) REFERENCES dbo.WmsShipmentLines (ShipmentLineId);
GO
IF OBJECT_ID(N'dbo.FK_WmsStock_ItemTypes', N'F') IS NULL
    ALTER TABLE dbo.WmsStock ADD CONSTRAINT FK_WmsStock_ItemTypes
        FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsStock_InnerProcess', N'F') IS NULL
    ALTER TABLE dbo.WmsStock ADD CONSTRAINT FK_WmsStock_InnerProcess
        FOREIGN KEY (InnerProcessCode) REFERENCES dbo.WmsInnerProcess (InnerProcessCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsStock_FromStores', N'F') IS NULL
    ALTER TABLE dbo.WmsStock ADD CONSTRAINT FK_WmsStock_FromStores
        FOREIGN KEY (CompanyId, FromStoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsInnerHeaders_ToStores', N'F') IS NULL
    ALTER TABLE dbo.WmsInnerHeaders ADD CONSTRAINT FK_WmsInnerHeaders_ToStores
        FOREIGN KEY (CompanyId, ToStoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsInnerLines_ScrapReason', N'F') IS NULL
    ALTER TABLE dbo.WmsInnerLines ADD CONSTRAINT FK_WmsInnerLines_ScrapReason
        FOREIGN KEY (CompanyId, ScrapReasonCode) REFERENCES dbo.WmsScrapReason (CompanyId, ScrapReasonCode);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsInvoiceLines') AND name = N'IX_WmsInvoiceLines_ShipmentLine')
    CREATE INDEX IX_WmsInvoiceLines_ShipmentLine ON dbo.WmsInvoiceLines (ShipmentLineId) WHERE ShipmentLineId IS NOT NULL;
GO

/* ═══════════════════════════════════════════════════════════════════════
   TANIM KAYITLARI

   Kodlar Nebim ile aynıdır. Şirkete ait tanımlar ofisi olan her şirkete yazılır; var olan kayıt değişmez.
   ═══════════════════════════════════════════════════════════════════════ */

-- Firma veritabanında dbo.Users yoktur: yeni tanımların sahibi var olan tanımların sahibidir.
DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 t.CreatedUserId FROM dbo.WmsItemTypes t ORDER BY t.ItemTypeCode);
IF @SystemUserId IS NULL THROW 50001, N'dbo.WmsItemTypes boş: önce temel WMS tanımları yazılmalı.', 1;

-- Firmaya özel başlangıç verileri: ofisi olan şirketler. Ana veritabanında, WMS'i kendi veritabanına taşınmış şirkete yazılmaz.
DECLARE @Companies TABLE (CompanyId UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Companies (CompanyId) SELECT DISTINCT CompanyId FROM dbo.WmsOffices;
IF OBJECT_ID(N'dbo.CompanyDatabases', N'U') IS NOT NULL
    DELETE c FROM @Companies c WHERE EXISTS (SELECT 1 FROM dbo.CompanyDatabases d WHERE d.CompanyId = c.CompanyId AND d.Status = 1);

-- ── Süreç adımları (Nebim bsProcessFlow) ──
INSERT INTO dbo.WmsProcessFlow (ProcessFlowCode, SortOrder, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.SortOrder, @SystemUserId, @SystemUserId
FROM (VALUES (1, 10), (10, 15), (2, 20), (3, 30), (4, 40), (5, 50), (99, 55), (6, 60), (7, 70)) s (Code, SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsProcessFlow t WHERE t.ProcessFlowCode = s.Code);

INSERT INTO dbo.WmsProcessFlowDesc (ProcessFlowCode, LangCode, ProcessFlowDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Fiyatlandırma'), (2, N'Sipariş'), (3, N'Rezervasyon'), (4, N'Sevk Emri'), (5, N'Mal Toplama'), (6, N'Sevk İrsaliyesi'),
             (7, N'Fatura'), (10, N'Teklif'), (99, N'Tedarikçi Ön Sevk Bildirimi (ASN)')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsProcessFlowDesc t WHERE t.ProcessFlowCode = s.Code AND t.LangCode = N'TR');

-- ── Belge zinciri: e-ticaret ve peşin satışta irsaliyesiz (stoğu fatura düşürür), toptan satışta ve alışta irsaliyeli ──
INSERT INTO dbo.WmsProcessFlowRules (CompanyId, ProcessCode, ProcessFlowOrder, CreatedUserId, LastUpdatedUserId)
SELECT c.CompanyId, s.ProcessCode, s.FlowOrder, @SystemUserId, @SystemUserId
FROM @Companies c
CROSS JOIN (VALUES
    (N'R',   N'2,5,7'),     -- Peşin Satış
    (N'RSD', N'2,5,7'),     -- Perakende Sonra Teslim (pazaryeri / site siparişi)
    (N'WS',  N'2,5,6,7'),   -- Toptan Satış
    (N'DS',  N'2,5,6,7'),   -- Bayi Satış
    (N'RI',  N'2,5,6,7'),   -- Taksitli Satış
    (N'ES',  N'2,5,6,7'),   -- İhracat
    (N'CS',  N'2,5,6,7'),   -- Konsinye Satış
    (N'S',   N'2,5,6'),     -- Mağazaya Transfer
    (N'RFS', N'2,6'),       -- Mağazadan Ürün Talep
    (N'BP',  N'2,6,7'),     -- Toptan Alış
    (N'CP',  N'2,6,7'),     -- Konsinye Alış
    (N'IP',  N'2,6,7'),     -- İthalat
    (N'EP',  N'7'),         -- Masraf Alış
    (N'EXS', N'2,7'),       -- Masraf Satış
    (N'FAP', N'7'),         -- Sabit Kıymet Alış
    (N'FAS', N'7'),         -- Sabit Kıymet Satışı
    (N'SS',  N'7')          -- Servis Satış
) s (ProcessCode, FlowOrder)
WHERE EXISTS (SELECT 1 FROM dbo.WmsProcess p WHERE p.ProcessCode = s.ProcessCode)
  AND NOT EXISTS (SELECT 1 FROM dbo.WmsProcessFlowRules t WHERE t.CompanyId = c.CompanyId AND t.ProcessCode = s.ProcessCode);

-- ── Ürün türü ve varyant yapısı (Nebim bsProductType, bsItemDimType) ──
INSERT INTO dbo.WmsProductType (ProductTypeCode, ItemTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, 1, @SystemUserId, @SystemUserId
FROM (VALUES (1), (2), (3), (4), (5), (6), (7), (8), (9), (10), (14)) s (Code)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsProductType t WHERE t.ProductTypeCode = s.Code);

INSERT INTO dbo.WmsProductTypeDesc (ProductTypeCode, LangCode, ProductTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Ürün'), (2, N'Set (Takım)'), (3, N'Hediye Kartı'), (4, N'2. Kalite Ürün'), (5, N'Numune Ürün'), (6, N'Planlanan Ürün'),
             (7, N'Gözlük Camı'), (8, N'Kontakt Lens'), (9, N'Çerçeve / Güneş Gözlüğü'), (10, N'Evrak'), (14, N'Set Seri No Takibi')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsProductTypeDesc t WHERE t.ProductTypeCode = s.Code AND t.LangCode = N'TR');

INSERT INTO dbo.WmsItemDimType (ItemDimTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (0), (1), (2)) s (Code)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemDimType t WHERE t.ItemDimTypeCode = s.Code);

INSERT INTO dbo.WmsItemDimTypeDesc (ItemDimTypeCode, LangCode, ItemDimTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (0, N'Varyantsız'), (1, N'Renk Boyutu Var'), (2, N'Renk ve 1. Boyut Detaylı')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemDimTypeDesc t WHERE t.ItemDimTypeCode = s.Code AND t.LangCode = N'TR');

-- ── Ölçü birimi, KDV grubu, hiyerarşi seviyelerinin adı ──
DECLARE @Units TABLE (Code NVARCHAR(10), RoundDigit TINYINT, InternationalCode NVARCHAR(10), Name NVARCHAR(100));
INSERT INTO @Units VALUES (N'AD', 0, N'C62', N'Adet'), (N'GR', 0, N'GRM', N'Gram'), (N'KG', 3, N'KGM', N'Kilogram'),
                          (N'ML', 0, N'MLT', N'Mililitre'), (N'L', 3, N'LTR', N'Litre'), (N'MT', 2, N'MTR', N'Metre');
INSERT INTO dbo.WmsUnitOfMeasure (CompanyId, UnitOfMeasureCode, RoundDigit, InternationalUnitOfMeasureCode, CreatedUserId, LastUpdatedUserId)
SELECT c.CompanyId, s.Code, s.RoundDigit, s.InternationalCode, @SystemUserId, @SystemUserId
FROM @Companies c CROSS JOIN @Units s
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsUnitOfMeasure t WHERE t.CompanyId = c.CompanyId AND t.UnitOfMeasureCode = s.Code);
INSERT INTO dbo.WmsUnitOfMeasureDesc (CompanyId, UnitOfMeasureCode, LangCode, UnitOfMeasureDescription, CreatedUserId, LastUpdatedUserId)
SELECT c.CompanyId, s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM @Companies c CROSS JOIN @Units s
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsUnitOfMeasureDesc t WHERE t.CompanyId = c.CompanyId AND t.UnitOfMeasureCode = s.Code AND t.LangCode = N'TR');

-- %8 ve %18 Temmuz 2023'te kalktı; eski belgeler için pasif durur.
DECLARE @Taxes TABLE (Code NVARCHAR(10), Rate DECIMAL(5,2), IsActive BIT);
INSERT INTO @Taxes VALUES (N'%0', 0, 1), (N'%1', 1, 1), (N'%10', 10, 1), (N'%20', 20, 1), (N'%8', 8, 0), (N'%18', 18, 0);
INSERT INTO dbo.WmsItemTaxGr (CompanyId, ItemTaxGrCode, PurchaseVatRate, SellVatRate, IsActive, CreatedUserId, LastUpdatedUserId)
SELECT c.CompanyId, s.Code, s.Rate, s.Rate, s.IsActive, @SystemUserId, @SystemUserId
FROM @Companies c CROSS JOIN @Taxes s
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemTaxGr t WHERE t.CompanyId = c.CompanyId AND t.ItemTaxGrCode = s.Code);
INSERT INTO dbo.WmsItemTaxGrDesc (CompanyId, ItemTaxGrCode, LangCode, ItemTaxGrDescription, CreatedUserId, LastUpdatedUserId)
SELECT c.CompanyId, s.Code, N'TR', N'KDV ' + s.Code, @SystemUserId, @SystemUserId
FROM @Companies c CROSS JOIN @Taxes s
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemTaxGrDesc t WHERE t.CompanyId = c.CompanyId AND t.ItemTaxGrCode = s.Code AND t.LangCode = N'TR');

INSERT INTO dbo.WmsProductHierarchyLevelNames (CompanyId, LevelNumber, LangCode, LevelName, CreatedUserId, LastUpdatedUserId)
SELECT c.CompanyId, s.LevelNumber, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM @Companies c CROSS JOIN (VALUES (1, N'Ana Kategori'), (2, N'1. Alt Kategori'), (3, N'2. Alt Kategori'), (4, N'3. Alt Kategori')) s (LevelNumber, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsProductHierarchyLevelNames t WHERE t.CompanyId = c.CompanyId AND t.LevelNumber = s.LevelNumber AND t.LangCode = N'TR');

-- ── Sayım fişi (Nebim C): sayılan miktarı tutar, stoğu değiştirmez; fark CI / CO fişiyle yazılır ──
INSERT INTO dbo.WmsInnerProcess (InnerProcessCode, TransTypeCode, IsStockAffecting, CreatedUserId, LastUpdatedUserId)
SELECT N'C', 1, 0, @SystemUserId, @SystemUserId
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsInnerProcess WHERE InnerProcessCode = N'C');
INSERT INTO dbo.WmsInnerProcessDesc (InnerProcessCode, LangCode, InnerProcessDescription, CreatedUserId, LastUpdatedUserId)
SELECT N'C', N'TR', N'Sayım Fişi', @SystemUserId, @SystemUserId
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsInnerProcessDesc WHERE InnerProcessCode = N'C' AND LangCode = N'TR');

-- ── Tahsilat ve cari hareket tipleri (Nebim bsPaymentType, bsCreditCardPaymentType, bsCashTransType, bsBankTransType, bsDebitType) ──
INSERT INTO dbo.WmsPaymentTypes (PaymentTypeCode, PaymentTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Nakit'), (2, N'Kredi Kartı'), (3, N'Hediye Kartı'), (4, N'Havale / EFT'), (5, N'İade Sebebi İle Kapama'), (6, N'Para Üstü'), (7, N'Kredi Çeki'),
             (8, N'Personel Borcuna Kaydetme'), (9, N'Erken Ödeme İndirimi'), (10, N'Alacak Seneti'), (20, N'Alacak Çeki'), (40, N'Borç Seneti'), (50, N'Borç Çeki'),
             (60, N'Sipariş Taksit İadesi Farkı'), (61, N'Fazla Ödemeden Doğan Fark'), (62, N'Avans İle Kapama'), (63, N'Kabul Edilebilir Eksik Ödeme'), (70, N'Diğer')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsPaymentTypes t WHERE t.PaymentTypeCode = s.Code);

INSERT INTO dbo.WmsCreditCardPaymentTypes (CreditCardPaymentTypeCode, CreditCardPaymentTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Ödeme'), (2, N'Ödeme İadesi'), (3, N'Alınan Ödeme'), (4, N'Alınan Ödeme İadesi')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCreditCardPaymentTypes t WHERE t.CreditCardPaymentTypeCode = s.Code);

INSERT INTO dbo.WmsCashTransTypes (CashTransTypeCode, CashTransTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Tahsil'), (2, N'Tediye'), (3, N'Kasalar Arası Virman'), (4, N'Personel'), (5, N'Para Üstü'), (8, N'Kur Farkı'), (10, N'Devir')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCashTransTypes t WHERE t.CashTransTypeCode = s.Code);

INSERT INTO dbo.WmsBankTransTypes (BankTransTypeCode, BankTransTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Açılış'), (2, N'Para Yatırma / Çekme'), (3, N'Virman'), (4, N'Gelen Havale / EFT'), (5, N'Gönderilen Havale / EFT'), (6, N'Personel'),
             (9, N'Kur Farkı'), (10, N'Şirket Kartı İle Ödeme'), (11, N'Şirket Kartına Ödeme')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsBankTransTypes t WHERE t.BankTransTypeCode = s.Code);

INSERT INTO dbo.WmsDebitTypes (DebitTypeCode, DebitTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Diğer'), (2, N'Fatura'), (3, N'İade Fatura'), (4, N'Geri Ödeme'), (5, N'Virman'), (6, N'Erken Ödeme İskontosu'), (7, N'Erken Ödeme İskontosu İadesi'),
             (8, N'Kabul Edilebilir Eksik Ödeme Kapatması'), (9, N'Sipariş'), (10, N'İptal Edilen Sipariş'), (11, N'Avukat / İcra')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsDebitTypes t WHERE t.DebitTypeCode = s.Code);
GO

/* ═══════════════════════════════════════════════════════════════════════
   KALAN MİKTARLAR (Nebim AllProcessFlowLines, stOrder, stShipment karşılığı)

   Sipariş satırı başına zincirin her adımında kaç adet olduğu; siparişsiz irsaliye satırları ayrıca gelir. Miktar ayrı tabloda
   tutulmaz, belgelerden hesaplanır. İade belgeleri sayılmaz (iade irsaliyesi kalan miktarı açmaz).
   İrsaliyesiz akışta (e-ticaret, peşin satış: sipariş → toplama → fatura) siparişten doğrudan kesilen fatura irsaliye yerine
   geçer: o satır sevk edilmiş de sayılır.
   ═══════════════════════════════════════════════════════════════════════ */
-- Görünüm EXEC içindedir: SET NOEXEC ON batch'i çalıştırmaz ama derler, RenameCurrAcc.sql basılmış veritabanında eski kolon
-- adları derlemede hata verirdi.
IF OBJECT_ID(N'dbo.WmsCurrAcc', N'U') IS NULL
EXEC (N'CREATE OR ALTER VIEW dbo.WmsAllProcessFlowLines
AS
SELECT
      ol.CompanyId
    , SourceCode = CAST(N''Order'' AS NVARCHAR(10))
    , oh.ProcessCode
    , oh.OrderHeaderId
    , oh.OrderNumber
    , ol.OrderLineId
    , ShipmentHeaderId = CAST(NULL AS UNIQUEIDENTIFIER)
    , ShipmentNumber = CAST(NULL AS NVARCHAR(30))
    , ShipmentLineId = CAST(NULL AS UNIQUEIDENTIFIER)
    , oh.OfficeCode
    , oh.WarehouseCode
    , CurrAccTypeCode = oh.CustomerTypeCode
    , CurrAccCode = oh.CustomerCode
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
    , SourceCode = CAST(N''Shipment'' AS NVARCHAR(10))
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
WHERE sl.OrderLineId IS NULL AND sh.IsReturn = 0;');
GO
SET NOEXEC OFF;
GO
