/*
    WMS veritabanı şeması (taslak – düzenlemeye açık)

    Tasarım kararları:
    - Ayrı veritabanı: NebimAI_WMS (connection string: ConnectionStrings:WmsConnection).
    - Tüm tablolar BaseEntity kolonlarını taşır: Id (UNIQUEIDENTIFIER; satır tablolarında XxxLineId) ve
      audit kolonları CreatedUserName, CreatedDate, LastUpdatedUserName, UpdatedDate (Nebim deseni).
      Kullanıcı adı default'u SQL login'inden gelir; uygulama tek login ile bağlandığı için servis katmanı
      oturumdaki kullanıcı adını açıkça yazmalıdır.
    - Tanım tabloları (ofis, depo, raf, ürün, renk, boyut, fiyat listesi, sepet, tipler) Id ile değil
      KOD ile takip edilir: FK'lar (CompanyId, XxxCode) üzerinden kurulur. Id yalnızca teknik PK'dır.
      Belge tabloları (sipariş, iade, emir, sayım, etiket) ve müşteri, başlık–satır ilişkisini Id ile kurar.
    - Çoklu şirket: kodlar şirket içinde tekildir, bu yüzden kod FK'larının hepsi CompanyId'yi de içerir.
      Ana DB'deki Companies/Users tablolarına FK KURULAMAZ (veritabanları arası FK yok); doğrulama service katmanında yapılır.
    - Varyant: ItemCode + ColorCode (Color) + ItemDim1Code (WMS_ItemDim1, beden). Renk/boyut kolonları NULL olabilir;
      NULL = varyantsız. SQL Server kompozit FK'yı herhangi bir kolon NULL ise kontrol etmez.
    - Dış kaynaktan (servis/webhook) gelen kayıtlarda:
        SourceProvider      → ExtensionDefinitions kodu ('trendyol', 'hepsiburada', 'ikas', 'shopify', ...)
        CompanyExtensionId  → hangi mağaza/hesap entegrasyonundan geldiği
        External*Id         → sağlayıcıdaki kimlik (idempotent upsert anahtarı)
        SourceStatus        → sağlayıcının ham durumu; Status → WMS iç durumu (WMS_OrderStatusMappings ile çevrilir)
        RawPayload          → sağlayıcının ham JSON'u
    - Tutarlar DECIMAL(18,4), miktarlar DECIMAL(18,3).
    - Script tekrar çalıştırılabilir (IF OBJECT_ID ... IS NULL).

    [EK] ile işaretli tablolar ilk listede yoktu, sipariş aktarımı için önerildi.
    [VARSAYIM] ile işaretli tabloların amacı tahmin edildi, kontrol edilmeli.
*/

IF DB_ID(N'NebimAI_WMS') IS NULL
    CREATE DATABASE NebimAI_WMS;
GO

USE NebimAI_WMS;
GO

-- Hesaplanan (PERSISTED) kolonlar ve filtreli index'ler bu ayarları ister; sqlcmd varsayılanı OFF'tur.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ═══════════════════════════════════════════════════════════════════════
   OFİS VE DEPOLAR
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Offices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Offices
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Offices PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        OfficeDescription   NVARCHAR(200)    NOT NULL,
        Phone               NVARCHAR(50)     NULL,
        Email               NVARCHAR(200)    NULL,
        CountryCode         NVARCHAR(10)     NULL,
        City                NVARCHAR(100)    NULL,
        District            NVARCHAR(100)    NULL,
        Address             NVARCHAR(1000)   NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Offices_OfficeCode UNIQUE (CompanyId, OfficeCode)
    );
END
GO

-- Depo tipleri tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WMS_WarehouseTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_WarehouseTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_WarehouseTypes PRIMARY KEY DEFAULT NEWID(),
        WarehouseTypeCode           TINYINT          NOT NULL,
        WarehouseTypeDescription    NVARCHAR(200)    NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_WarehouseTypes_WarehouseTypeCode UNIQUE (WarehouseTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_Warehouses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Warehouses
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Warehouses PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        OfficeCode              NVARCHAR(30)     NOT NULL,
        WarehouseCode           NVARCHAR(30)     NOT NULL,
        WarehouseDescription    NVARCHAR(200)    NOT NULL,
        WarehouseTypeCode       TINYINT          NOT NULL DEFAULT 1,
        Address                 NVARCHAR(1000)   NULL,
        IsDefault               BIT              NOT NULL DEFAULT 0,  -- sipariş aktarımında depo belirtilmezse kullanılır
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Warehouses_WarehouseCode UNIQUE (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_Warehouses_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_Warehouses_WarehouseTypes FOREIGN KEY (WarehouseTypeCode) REFERENCES dbo.WMS_WarehouseTypes (WarehouseTypeCode)
    );
    CREATE INDEX IX_WMS_Warehouses_OfficeCode ON dbo.WMS_Warehouses (CompanyId, OfficeCode);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   RENK VE BOYUT (Nebim cdColor / cdItemDim1 karşılığı)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Color', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Color
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Color PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ColorCode           NVARCHAR(30)     NOT NULL,
        ColorHex            NVARCHAR(7)      NULL,      -- #RRGGBB (ekranda renk gösterimi için)
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Color_ColorCode UNIQUE (CompanyId, ColorCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ColorDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ColorDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ColorDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ColorCode           NVARCHAR(30)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ColorDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ColorDesc UNIQUE (CompanyId, ColorCode, LangCode),
        CONSTRAINT FK_WMS_ColorDesc_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemDim1', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemDim1
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemDim1 PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemDim1Code        NVARCHAR(30)     NOT NULL,  -- beden: S, M, L, 38, 40 ...
        SortOrder           INT              NOT NULL DEFAULT 0,  -- beden sıralaması (S < M < L)
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemDim1_ItemDim1Code UNIQUE (CompanyId, ItemDim1Code)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemDim1Desc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemDim1Desc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemDim1Desc PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ItemDim1Code            NVARCHAR(30)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemDim1Description     NVARCHAR(200)    NOT NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemDim1Desc UNIQUE (CompanyId, ItemDim1Code, LangCode),
        CONSTRAINT FK_WMS_ItemDim1Desc_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code) ON DELETE CASCADE
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   DÖVİZ (Nebim cdCurrency / cdCurrencyDesc karşılığı; tüm şirketler için ortaktır)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Currency', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Currency
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Currency PRIMARY KEY DEFAULT NEWID(),
        CurrencyCode        NVARCHAR(10)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Currency_CurrencyCode UNIQUE (CurrencyCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_CurrencyDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CurrencyDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CurrencyDesc PRIMARY KEY DEFAULT NEWID(),
        CurrencyCode        NVARCHAR(10)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrencyDescription NVARCHAR(100)    NOT NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CurrencyDesc UNIQUE (CurrencyCode, LangCode),
        CONSTRAINT FK_WMS_CurrencyDesc_Currency FOREIGN KEY (CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode) ON DELETE CASCADE
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   ÖDEME YÖNTEMİ (Nebim cdPaymentMethod / cdPaymentMethodDesc karşılığı; tüm şirketler için ortaktır)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_PaymentMethod', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PaymentMethod
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PaymentMethod PRIMARY KEY DEFAULT NEWID(),
        PaymentMethodCode   NVARCHAR(20)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_PaymentMethod_PaymentMethodCode UNIQUE (PaymentMethodCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_PaymentMethodDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PaymentMethodDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PaymentMethodDesc PRIMARY KEY DEFAULT NEWID(),
        PaymentMethodCode           NVARCHAR(20)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        PaymentMethodDescription    NVARCHAR(100)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_PaymentMethodDesc UNIQUE (PaymentMethodCode, LangCode),
        CONSTRAINT FK_WMS_PaymentMethodDesc_PaymentMethod FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.WMS_PaymentMethod (PaymentMethodCode) ON DELETE CASCADE
    );
END
GO

-- [EK] Sağlayıcının ödeme yöntemi → Nebim ödeme yöntemi çevirisi (koda gömülmez, admin panelinden yönetilir).
IF OBJECT_ID(N'dbo.WMS_PaymentMethodMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PaymentMethodMappings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PaymentMethodMappings PRIMARY KEY DEFAULT NEWID(),
        SourceProvider      NVARCHAR(50)     NOT NULL,
        SourcePaymentMethod NVARCHAR(100)    NOT NULL,   -- sağlayıcının ham değeri (CREDIT_CARD, COD, ...)
        PaymentMethodCode   NVARCHAR(20)     NOT NULL CONSTRAINT FK_WMS_PaymentMethodMappings_PaymentMethod REFERENCES dbo.WMS_PaymentMethod (PaymentMethodCode),
        IsCashOnDelivery    BIT              NOT NULL DEFAULT 0,  -- kapıda ödeme ise siparişte IsCashOnDelivery = 1 yazılır
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_PaymentMethodMappings UNIQUE (SourceProvider, SourcePaymentMethod)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   PARTİ / LOT (Nebim cdBatch / cdBatchGroup karşılığı)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_BatchGroup', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_BatchGroup
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_BatchGroup PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BatchGroupCode      NVARCHAR(20)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_BatchGroup_BatchGroupCode UNIQUE (CompanyId, BatchGroupCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_Batch', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Batch
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Batch PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BatchCode           NVARCHAR(20)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Batch_BatchCode UNIQUE (CompanyId, BatchCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_BatchDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_BatchDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_BatchDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BatchCode           NVARCHAR(20)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BatchDescription    NVARCHAR(100)    NOT NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_BatchDesc UNIQUE (CompanyId, BatchCode, LangCode),
        CONSTRAINT FK_WMS_BatchDesc_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WMS_Batch (CompanyId, BatchCode) ON DELETE CASCADE
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   ÜRÜN
   ═══════════════════════════════════════════════════════════════════════ */

-- Ürün tipleri tüm şirketler için ortaktır (Nebim cdItemType gibi).
IF OBJECT_ID(N'dbo.WMS_ItemTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemTypes
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemTypes PRIMARY KEY DEFAULT NEWID(),
        ItemTypeCode            TINYINT          NOT NULL,
        ItemTypeDescription     NVARCHAR(200)    NOT NULL,
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemTypes_ItemTypeCode UNIQUE (ItemTypeCode)
    );
END
GO

-- Ürün adı WMS_ItemDescriptions'ta tutulur (dil bazlı).
IF OBJECT_ID(N'dbo.WMS_Items', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Items
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Items PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemTypeCode        TINYINT          NOT NULL DEFAULT 1,
        ItemCode            NVARCHAR(100)    NOT NULL,  -- stok kodu / model kodu (Trendyol productMainId, Nebim ItemCode)
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Items_ItemCode UNIQUE (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_Items_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WMS_ItemTypes (ItemTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemDescriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemDescriptions
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemDescriptions PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemDescription     NVARCHAR(500)    NOT NULL,
        LongDescription     NVARCHAR(MAX)    NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemDescriptions UNIQUE (CompanyId, ItemCode, LangCode),
        CONSTRAINT FK_WMS_ItemDescriptions_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode) ON DELETE CASCADE
    );
END
GO

/*
    Ürün varyantları (Nebim prItemVariant): ürün + renk + beden kombinasyonu.
    Barkodlar varyanta bağlanır. Varyantsız ürün için renk ve beden NULL olan tek satır açılır.
*/
IF OBJECT_ID(N'dbo.WMS_ItemVariants', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemVariants
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemVariants PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        UseInternet         BIT              NOT NULL DEFAULT 1,  -- internet satışına açık mı
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        -- SQL Server UNIQUE kısıtında NULL'lar eşit sayılır: varyantsız ürün için tek satır olur.
        CONSTRAINT UQ_WMS_ItemVariants UNIQUE (CompanyId, ItemCode, ColorCode, ItemDim1Code),
        CONSTRAINT FK_WMS_ItemVariants_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WMS_ItemVariants_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_ItemVariants_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code)
    );
END
GO

-- Ürün özellik tipleri (Materyal, Sezon, Kalıp ...); şirkete özeldir.
IF OBJECT_ID(N'dbo.WMS_ItemAttributeType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemAttributeType
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemAttributeType PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode   NVARCHAR(30)     NOT NULL,
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemAttributeType_AttributeTypeCode UNIQUE (CompanyId, AttributeTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemAttributeTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemAttributeTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemAttributeTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        AttributeTypeDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemAttributeTypeDesc UNIQUE (CompanyId, AttributeTypeCode, LangCode),
        CONSTRAINT FK_WMS_ItemAttributeTypeDesc_ItemAttributeType FOREIGN KEY (CompanyId, AttributeTypeCode) REFERENCES dbo.WMS_ItemAttributeType (CompanyId, AttributeTypeCode) ON DELETE CASCADE
    );
END
GO

-- Ürün özellik değerleri kataloğu (Nebim cdItemAttribute): Materyal → PAMUK, KETEN ...
IF OBJECT_ID(N'dbo.WMS_ItemAttribute', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemAttribute
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemAttribute PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode   NVARCHAR(30)     NOT NULL,
        AttributeCode       NVARCHAR(100)    NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemAttribute UNIQUE (CompanyId, AttributeTypeCode, AttributeCode),
        CONSTRAINT FK_WMS_ItemAttribute_ItemAttributeType FOREIGN KEY (CompanyId, AttributeTypeCode) REFERENCES dbo.WMS_ItemAttributeType (CompanyId, AttributeTypeCode) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemAttributeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemAttributeDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemAttributeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode       NVARCHAR(30)     NOT NULL,
        AttributeCode           NVARCHAR(100)    NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        AttributeDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemAttributeDesc UNIQUE (CompanyId, AttributeTypeCode, AttributeCode, LangCode),
        CONSTRAINT FK_WMS_ItemAttributeDesc_ItemAttribute FOREIGN KEY (CompanyId, AttributeTypeCode, AttributeCode) REFERENCES dbo.WMS_ItemAttribute (CompanyId, AttributeTypeCode, AttributeCode) ON DELETE CASCADE
    );
END
GO

-- Ürünün özellik değerleri (Nebim prItemAttribute): her ürün + özellik tipi için tek değer.
IF OBJECT_ID(N'dbo.WMS_ItemAttributes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemAttributes
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemAttributes PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        AttributeTypeCode   NVARCHAR(30)     NOT NULL,
        AttributeCode       NVARCHAR(100)    NOT NULL,  -- WMS_ItemAttribute kataloğundaki değer
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemAttributes UNIQUE (CompanyId, ItemCode, AttributeTypeCode),
        CONSTRAINT FK_WMS_ItemAttributes_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WMS_ItemAttributes_ItemAttributeType FOREIGN KEY (CompanyId, AttributeTypeCode) REFERENCES dbo.WMS_ItemAttributeType (CompanyId, AttributeTypeCode),
        CONSTRAINT FK_WMS_ItemAttributes_ItemAttribute FOREIGN KEY (CompanyId, AttributeTypeCode, AttributeCode) REFERENCES dbo.WMS_ItemAttribute (CompanyId, AttributeTypeCode, AttributeCode)
    );
    CREATE INDEX IX_WMS_ItemAttributes_Attribute ON dbo.WMS_ItemAttributes (CompanyId, AttributeTypeCode, AttributeCode);
END
GO

-- Ürün notları (depo uyarısı, paketleme talimatı vb.); bir ürüne birden fazla not girilebilir.
IF OBJECT_ID(N'dbo.WMS_ItemNotes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemNotes
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemNotes PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        LineNumber          INT              NOT NULL DEFAULT 1,
        Note                NVARCHAR(2000)   NOT NULL,
        CreatedByUserId     UNIQUEIDENTIFIER NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemNotes UNIQUE (CompanyId, ItemCode, LineNumber),
        CONSTRAINT FK_WMS_ItemNotes_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode) ON DELETE CASCADE
    );
END
GO

-- Ürün test tipleri (Nebim cdItemTestType): kalite / iade kontrolü tanımları.
IF OBJECT_ID(N'dbo.WMS_ItemTestType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemTestType
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemTestType PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemTestTypeCode    NVARCHAR(10)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemTestType_ItemTestTypeCode UNIQUE (CompanyId, ItemTestTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemTestTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemTestTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemTestTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ItemTestTypeCode            NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemTestTypeDescription     NVARCHAR(100)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemTestTypeDesc UNIQUE (CompanyId, ItemTestTypeCode, LangCode),
        CONSTRAINT FK_WMS_ItemTestTypeDesc_ItemTestType FOREIGN KEY (CompanyId, ItemTestTypeCode) REFERENCES dbo.WMS_ItemTestType (CompanyId, ItemTestTypeCode) ON DELETE CASCADE
    );
END
GO

-- Barkod tipleri tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WMS_ItemBarcodeTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemBarcodeTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemBarcodeTypes PRIMARY KEY DEFAULT NEWID(),
        BarcodeTypeCode             NVARCHAR(20)     NOT NULL,
        BarcodeTypeDescription      NVARCHAR(200)    NOT NULL,
        BarcodeLength               TINYINT          NULL,      -- sabit uzunluklu tiplerde doğrulama için (EAN13 = 13)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemBarcodeTypes_BarcodeTypeCode UNIQUE (BarcodeTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemBarcodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemBarcodes
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemBarcodes PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        Barcode             NVARCHAR(100)    NOT NULL,
        BarcodeTypeCode     NVARCHAR(20)     NOT NULL DEFAULT N'EAN13',
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        Qty                 DECIMAL(18,3)    NOT NULL DEFAULT 1,  -- barkod okutulunca düşülecek miktar (koli barkodu: 12 vb.)
        SourceProvider      NVARCHAR(50)     NULL,
        ExternalVariantId   NVARCHAR(100)    NULL,      -- Trendyol contentId, Shopify variantId ...
        IsDefault           BIT              NOT NULL DEFAULT 0,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        -- Sipariş satırı barkodla ürüne eşlenir; barkod şirket içinde tekildir.
        CONSTRAINT UQ_WMS_ItemBarcodes_Barcode UNIQUE (CompanyId, Barcode),
        CONSTRAINT FK_WMS_ItemBarcodes_ItemBarcodeTypes FOREIGN KEY (BarcodeTypeCode) REFERENCES dbo.WMS_ItemBarcodeTypes (BarcodeTypeCode),
        CONSTRAINT FK_WMS_ItemBarcodes_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WMS_ItemBarcodes_ItemVariants FOREIGN KEY (CompanyId, ItemCode, ColorCode, ItemDim1Code) REFERENCES dbo.WMS_ItemVariants (CompanyId, ItemCode, ColorCode, ItemDim1Code),
        CONSTRAINT FK_WMS_ItemBarcodes_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_ItemBarcodes_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code)
    );
    CREATE INDEX IX_WMS_ItemBarcodes_Variant ON dbo.WMS_ItemBarcodes (CompanyId, ItemCode, ColorCode, ItemDim1Code);
END
GO

-- Fiyat listesi tanımları (Perakende, Pazaryeri, Toptan ...); açıklamalar WMS_ItemBasePriceDescriptions'ta.
IF OBJECT_ID(N'dbo.WMS_ItemBasePriceDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemBasePriceDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemBasePriceDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        BasePriceCode           NVARCHAR(30)     NOT NULL,
        CurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        IsVatIncluded           BIT              NOT NULL DEFAULT 1,
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemBasePriceDesc_BasePriceCode UNIQUE (CompanyId, BasePriceCode),
        CONSTRAINT FK_WMS_ItemBasePriceDesc_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode)
    );
END
GO

-- Fiyat listesi açıklamaları (dil bazlı).
IF OBJECT_ID(N'dbo.WMS_ItemBasePriceDescriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemBasePriceDescriptions
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemBasePriceDescriptions PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        BasePriceCode           NVARCHAR(30)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BasePriceDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ItemBasePriceDescriptions UNIQUE (CompanyId, BasePriceCode, LangCode),
        CONSTRAINT FK_WMS_ItemBasePriceDescriptions_Desc FOREIGN KEY (CompanyId, BasePriceCode) REFERENCES dbo.WMS_ItemBasePriceDesc (CompanyId, BasePriceCode) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ItemBasePrices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ItemBasePrices
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ItemBasePrices PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BasePriceCode       NVARCHAR(30)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,      -- NULL = tüm renkler
        ItemDim1Code        NVARCHAR(30)     NULL,      -- NULL = tüm bedenler
        PriceDate           DATE             NOT NULL DEFAULT CAST(GETUTCDATE() AS DATE),  -- fiyatın geçerli olduğu ilk gün; en güncel PriceDate kullanılır
        CurrencyCode        NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        Price               MONEY            NOT NULL DEFAULT 0,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_ItemBasePrices_Desc FOREIGN KEY (CompanyId, BasePriceCode) REFERENCES dbo.WMS_ItemBasePriceDesc (CompanyId, BasePriceCode) ON DELETE CASCADE,
        CONSTRAINT FK_WMS_ItemBasePrices_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WMS_ItemBasePrices_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_ItemBasePrices_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_ItemBasePrices_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode)
    );
    CREATE UNIQUE INDEX UX_WMS_ItemBasePrices ON dbo.WMS_ItemBasePrices (CompanyId, BasePriceCode, ItemCode, ColorCode, ItemDim1Code, PriceDate);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   RAF
   ═══════════════════════════════════════════════════════════════════════ */

-- Raf kodu depo içinde tekildir; raf referansları (CompanyId, WarehouseCode, ShelfCode) üçlüsüyle kurulur.
IF OBJECT_ID(N'dbo.WMS_Shelves', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Shelves
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Shelves PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ShelfCode           NVARCHAR(50)     NOT NULL,
        ShelfDescription    NVARCHAR(200)    NULL,
        ShelfBarcode        NVARCHAR(100)    NOT NULL,
        ParentShelfCode     NVARCHAR(50)     NULL,      -- bölge > koridor > raf > göz
        Zone                NVARCHAR(50)     NULL,
        Aisle               NVARCHAR(50)     NULL,
        Bay                 NVARCHAR(50)     NULL,
        ShelfLevel          NVARCHAR(50)     NULL,
        PickSequence        INT              NULL,      -- toplama rotası sırası
        Capacity            DECIMAL(18,3)    NULL,
        MaxWeight           DECIMAL(18,3)    NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Shelves_ShelfCode UNIQUE (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT UQ_WMS_Shelves_ShelfBarcode UNIQUE (CompanyId, ShelfBarcode),
        CONSTRAINT FK_WMS_Shelves_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_Shelves_Parent FOREIGN KEY (CompanyId, WarehouseCode, ParentShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode)
    );
END
GO

-- [VARSAYIM] Ürün–raf eşleştirmesi: ürünün sabit (pivot) toplama/yerleştirme rafları ve min/max seviyeleri.
IF OBJECT_ID(N'dbo.WMS_PivotingShelves', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PivotingShelves
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PivotingShelves PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ShelfCode           NVARCHAR(50)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        Priority            INT              NOT NULL DEFAULT 1,
        MinQuantity         DECIMAL(18,3)    NULL,
        MaxQuantity         DECIMAL(18,3)    NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_PivotingShelves_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode) ON DELETE CASCADE,
        CONSTRAINT FK_WMS_PivotingShelves_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_PivotingShelves_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_PivotingShelves_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code)
    );
    CREATE UNIQUE INDEX UX_WMS_PivotingShelves ON dbo.WMS_PivotingShelves (CompanyId, WarehouseCode, ShelfCode, ItemCode, ColorCode, ItemDim1Code);
END
GO

-- Anlık raf stoğu; her hareket (WMS_PickingHeaders) sonrası güncellenir.
IF OBJECT_ID(N'dbo.WMS_ShelfStock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ShelfStock
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ShelfStock PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ShelfCode           NVARCHAR(50)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        In_Qty1             DECIMAL(18,3)    NOT NULL DEFAULT 0,  -- rafa giren toplam miktar
        Out_Qty1            DECIMAL(18,3)    NOT NULL DEFAULT 0,  -- raftan çıkan toplam miktar
        LastMovementDate    DATETIME2        NULL,
        LastCountDate       DATETIME2        NULL,
        RowVersion          ROWVERSION       NOT NULL,            -- eşzamanlı toplamada stok yarışını önlemek için
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_ShelfStock_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WMS_ShelfStock_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_ShelfStock_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_ShelfStock_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_ShelfStock_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WMS_Batch (CompanyId, BatchCode)
    );
    -- SQL Server unique index'te NULL'lar eşit sayılır: varyantsız ürün rafta tek satır olur.
    CREATE UNIQUE INDEX UX_WMS_ShelfStock ON dbo.WMS_ShelfStock (CompanyId, WarehouseCode, ShelfCode, ItemCode, ColorCode, ItemDim1Code, BatchCode);
    CREATE INDEX IX_WMS_ShelfStock_Item ON dbo.WMS_ShelfStock (CompanyId, ItemCode, ColorCode, ItemDim1Code) INCLUDE (In_Qty1, Out_Qty1);
END
GO

IF OBJECT_ID(N'dbo.WMS_ShelfCountTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ShelfCountTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ShelfCountTypes PRIMARY KEY DEFAULT NEWID(),
        ShelfCountTypeCode          NVARCHAR(30)     NOT NULL,
        ShelfCountTypeDescription   NVARCHAR(200)    NOT NULL,
        IsBlind                     BIT              NOT NULL DEFAULT 0,  -- kör sayım: sayan beklenen miktarı görmez
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ShelfCountTypes_Code UNIQUE (ShelfCountTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ShelfCounts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ShelfCounts
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ShelfCounts PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ToOfficeCode        NVARCHAR(30)     NULL,
        ToWarehouseCode     NVARCHAR(30)     NULL,
        ShelfCountTypeCode  NVARCHAR(30)     NOT NULL,
        CountNumber         NVARCHAR(50)     NOT NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Taslak, 1 Sayılıyor, 2 Tamamlandı, 3 Onaylandı (stok düzeltildi), 9 İptal
        Description         NVARCHAR(500)    NULL,
        StartedDate         DATETIME2        NULL,
        CompletedDate       DATETIME2        NULL,
        CreatedByUserId     UNIQUEIDENTIFIER NULL,
        ApprovedByUserId    UNIQUEIDENTIFIER NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ShelfCounts_CountNumber UNIQUE (CompanyId, CountNumber),
        CONSTRAINT FK_WMS_ShelfCounts_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_ShelfCounts_ToOffices FOREIGN KEY (CompanyId, ToOfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_ShelfCounts_ToWarehouses FOREIGN KEY (CompanyId, ToWarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_ShelfCounts_Types FOREIGN KEY (ShelfCountTypeCode) REFERENCES dbo.WMS_ShelfCountTypes (ShelfCountTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ShelfCountLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ShelfCountLines
    (
        ShelfCountLineId    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ShelfCountLines PRIMARY KEY DEFAULT NEWID(),
        ShelfCountId        UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_ShelfCountLines_Counts REFERENCES dbo.WMS_ShelfCounts (Id) ON DELETE CASCADE,
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ShelfCode           NVARCHAR(50)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        Barcode             NVARCHAR(100)    NULL,
        ExpectedQuantity    DECIMAL(18,3)    NOT NULL DEFAULT 0,  -- sayım başladığındaki WMS_ShelfStock miktarı
        CountedQuantity     DECIMAL(18,3)    NOT NULL DEFAULT 0,
        DifferenceQuantity  AS (CountedQuantity - ExpectedQuantity) PERSISTED,
        CountedByUserId     UNIQUEIDENTIFIER NULL,
        CountedDate         DATETIME2        NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_ShelfCountLines_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WMS_ShelfCountLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_ShelfCountLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_ShelfCountLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_ShelfCountLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WMS_Batch (CompanyId, BatchCode)
    );
    CREATE UNIQUE INDEX UX_WMS_ShelfCountLines ON dbo.WMS_ShelfCountLines (ShelfCountId, ShelfCode, ItemCode, ColorCode, ItemDim1Code, BatchCode);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   MÜŞTERİ (Nebim cdCurrAcc yapısı)
   Müşteri (CompanyId, CurrAccTypeCode, CurrAccCode) ile takip edilir; tüm bağlantılar bu üçlüyle kurulur.
   ═══════════════════════════════════════════════════════════════════════ */

-- Cari hesap tipleri (Nebim bsCurrAccType); kodlar Nebim ile aynıdır, tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WMS_CurrAccType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CurrAccType
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CurrAccType PRIMARY KEY DEFAULT NEWID(),
        CurrAccTypeCode             TINYINT          NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CurrAccType_CurrAccTypeCode UNIQUE (CurrAccTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_CurrAccTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CurrAccTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CurrAccTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CurrAccTypeCode             TINYINT          NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrAccTypeDescription      NVARCHAR(100)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CurrAccTypeDesc UNIQUE (CurrAccTypeCode, LangCode),
        CONSTRAINT FK_WMS_CurrAccTypeDesc_CurrAccType FOREIGN KEY (CurrAccTypeCode) REFERENCES dbo.WMS_CurrAccType (CurrAccTypeCode) ON DELETE CASCADE
    );
END
GO

-- Müşteri kartı (Nebim cdCurrAcc). Ünvan / görünen ad cdCurrAccDesc'te tutulur.
IF OBJECT_ID(N'dbo.WMS_Customers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Customers
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Customers PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL DEFAULT 4 CONSTRAINT FK_WMS_Customers_CurrAccType REFERENCES dbo.WMS_CurrAccType (CurrAccTypeCode),  -- 4 Perakende Müşteri
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        OfficeCode                  NVARCHAR(30)     NULL,
        FirstName                   NVARCHAR(60)     NULL,
        LastName                    NVARCHAR(60)     NULL,
        FirstLastName               AS (LTRIM(RTRIM(ISNULL(FirstName, N'') + N' ' + ISNULL(LastName, N'')))) PERSISTED,
        IsIndividualAcc             BIT              NOT NULL DEFAULT 1,  -- 1 Bireysel, 0 Kurumsal
        TaxOffice                   NVARCHAR(100)    NULL,                -- sağlayıcıdan gelen vergi dairesi adı
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        IsSubjectToEInvoice         BIT              NOT NULL DEFAULT 0,  -- e-fatura mükellefi mi (değilse e-arşiv)
        DataLanguageCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrencyCode                NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        IsSendAdvertSMS             BIT              NOT NULL DEFAULT 0,
        IsSendAdvertMail            BIT              NOT NULL DEFAULT 0,
        SourceProvider              NVARCHAR(50)     NOT NULL,
        ExternalCustomerId          NVARCHAR(100)    NULL,                -- Trendyol customerId vb.; yoksa e-posta/telefonla eşlenir
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Customers_CurrAccCode UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WMS_Customers_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_Customers_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode)
    );
    CREATE UNIQUE INDEX UX_WMS_Customers_External ON dbo.WMS_Customers (CompanyId, SourceProvider, ExternalCustomerId)
        WHERE ExternalCustomerId IS NOT NULL;
    CREATE INDEX IX_WMS_Customers_FirstLastName ON dbo.WMS_Customers (CompanyId, FirstLastName);
END
GO

-- Müşteri açıklaması / ünvanı, dil bazlı (Nebim cdCurrAccDesc).
IF OBJECT_ID(N'dbo.WMS_CurrAccDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CurrAccDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CurrAccDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrAccDescription          NVARCHAR(200)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CurrAccDesc UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode, LangCode),
        CONSTRAINT FK_WMS_CurrAccDesc_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE
    );
END
GO

-- Müşteri özellik tipleri (Nebim cdCurrAccAttributeType); şirkete ve cari tipine özeldir.
IF OBJECT_ID(N'dbo.WMS_CurrAccAttributeType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CurrAccAttributeType
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CurrAccAttributeType PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL CONSTRAINT FK_WMS_CurrAccAttributeType_CurrAccType REFERENCES dbo.WMS_CurrAccType (CurrAccTypeCode),
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsRequired                  BIT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CurrAccAttributeType UNIQUE (CompanyId, CurrAccTypeCode, AttributeTypeCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_CurrAccAttributeTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CurrAccAttributeTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CurrAccAttributeTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        AttributeTypeDescription    NVARCHAR(100)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CurrAccAttributeTypeDesc UNIQUE (CompanyId, CurrAccTypeCode, AttributeTypeCode, LangCode),
        CONSTRAINT FK_WMS_CurrAccAttributeTypeDesc_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WMS_CurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode) ON DELETE CASCADE
    );
END
GO

-- Müşterinin özellik değerleri (Nebim prCurrAccAttribute): her müşteri + özellik tipi için tek değer.
IF OBJECT_ID(N'dbo.WMS_CustomerAttributes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CustomerAttributes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CustomerAttributes PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        AttributeCode               NVARCHAR(100)    NULL,
        AttributeValue              NVARCHAR(500)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CustomerAttributes UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode, AttributeTypeCode),
        CONSTRAINT FK_WMS_CustomerAttributes_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WMS_CustomerAttributes_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WMS_CurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode)
    );
END
GO

-- İletişim tipleri tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WMS_CustomerCommunicationTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CustomerCommunicationTypes
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CustomerCommunicationTypes PRIMARY KEY DEFAULT NEWID(),
        CommunicationTypeCode           TINYINT          NOT NULL,
        CommunicationTypeDescription    NVARCHAR(200)    NOT NULL,
        IsActive                        BIT              NOT NULL DEFAULT 1,
        CreatedUserName                 NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CustomerCommunicationTypes_Code UNIQUE (CommunicationTypeCode)
    );
END
GO

-- Müşteri iletişim bilgileri (Nebim prCurrAccCommunication).
IF OBJECT_ID(N'dbo.WMS_CustomerCommunications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CustomerCommunications
    (
        CommunicationId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CustomerCommunications PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        CommunicationTypeCode       TINYINT          NOT NULL CONSTRAINT FK_WMS_CustomerCommunications_Types REFERENCES dbo.WMS_CustomerCommunicationTypes (CommunicationTypeCode),
        CommAddress                 NVARCHAR(250)    NOT NULL,            -- e-posta adresi / telefon numarası
        CanSendAdvert               BIT              NOT NULL DEFAULT 0,
        IsConfirmed                 BIT              NOT NULL DEFAULT 0,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_CustomerCommunications_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UX_WMS_CustomerCommunications ON dbo.WMS_CustomerCommunications (CompanyId, CurrAccTypeCode, CurrAccCode, CommunicationTypeCode, CommAddress);
    CREATE INDEX IX_WMS_CustomerCommunications_CommAddress ON dbo.WMS_CustomerCommunications (CompanyId, CommAddress);
END
GO

/*
    Müşteri adresleri (Nebim prCurrAccPostalAddress).
    Adres satırları değiştirilmez: farklı bir adres gelirse AddressHash farklı olur ve yeni satır açılır.
    Böylece siparişin bağlandığı adres geçmişe dönük bozulmaz (snapshot görevi görür).
    Nebim'den farklı olarak alıcı adı/telefonu da tutulur (pazaryerinde alıcı, müşteriden farklı olabilir).
*/
IF OBJECT_ID(N'dbo.WMS_CustomerAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CustomerAddresses
    (
        PostalAddressId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CustomerAddresses PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        AddressTypeCode             TINYINT          NOT NULL,            -- 1 Teslimat, 2 Fatura
        ExternalAddressId           NVARCHAR(100)    NULL,
        Address                     NVARCHAR(1000)   NOT NULL,            -- açık adres (sağlayıcının address1 + address2'si)
        QuarterName                 NVARCHAR(200)    NULL,                -- mahalle
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        CityName                    NVARCHAR(100)    NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOffice                   NVARCHAR(100)    NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        RecipientFirstName          NVARCHAR(60)     NULL,
        RecipientLastName           NVARCHAR(60)     NULL,
        RecipientCompanyName        NVARCHAR(250)    NULL,
        RecipientPhone              NVARCHAR(50)     NULL,
        AddressHash                 CHAR(64)         NOT NULL,            -- SHA-256 (normalize edilmiş adres alanları)
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_CustomerAddresses_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UX_WMS_CustomerAddresses_Hash ON dbo.WMS_CustomerAddresses (CompanyId, CurrAccTypeCode, CurrAccCode, AddressTypeCode, AddressHash);
END
GO

/*
    Müşterinin varsayılanları (Nebim prCurrAccDefault): her müşteri için tek satır.
    Adres/iletişim satırlarında IsDefault tutulmaz; varsayılan değişince yalnızca bu satır güncellenir.
*/
IF OBJECT_ID(N'dbo.WMS_CurrAccDefault', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_CurrAccDefault
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_CurrAccDefault PRIMARY KEY DEFAULT NEWID(),
        CompanyId                       UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode                 TINYINT          NOT NULL,
        CurrAccCode                     NVARCHAR(30)     NOT NULL,
        PostalAddressId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_CurrAccDefault_PostalAddress REFERENCES dbo.WMS_CustomerAddresses (PostalAddressId),
        ShippingAddressId               UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_CurrAccDefault_ShippingAddress REFERENCES dbo.WMS_CustomerAddresses (PostalAddressId),
        BillingAddressId                UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_CurrAccDefault_BillingAddress REFERENCES dbo.WMS_CustomerAddresses (PostalAddressId),
        CommunicationId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_CurrAccDefault_Communication REFERENCES dbo.WMS_CustomerCommunications (CommunicationId),
        PersonalMobileId                UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_CurrAccDefault_PersonalMobile REFERENCES dbo.WMS_CustomerCommunications (CommunicationId),
        EArchiveEMailCommunicationId    UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_CurrAccDefault_EArchiveEMail REFERENCES dbo.WMS_CustomerCommunications (CommunicationId),
        EArchiveMobileCommunicationId   UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_CurrAccDefault_EArchiveMobile REFERENCES dbo.WMS_CustomerCommunications (CommunicationId),
        CreatedUserName                 NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_CurrAccDefault UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WMS_CurrAccDefault_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   KARGO FİRMALARI (Nebim cdDeliveryCompany / cdDeliveryCompanyDesc karşılığı; şirkete özeldir)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_DeliveryCompany', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_DeliveryCompany
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_DeliveryCompany PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,
        CurrAccTypeCode             TINYINT          NULL,                -- kargo firmasının cari hesabı (Nebim'de 1 Tedarikçi)
        CurrAccCode                 NVARCHAR(30)     NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_DeliveryCompany_DeliveryCompanyCode UNIQUE (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WMS_DeliveryCompany_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_DeliveryCompanyDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_DeliveryCompanyDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_DeliveryCompanyDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        DeliveryCompanyDescription  NVARCHAR(100)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_DeliveryCompanyDesc UNIQUE (CompanyId, DeliveryCompanyCode, LangCode),
        CONSTRAINT FK_WMS_DeliveryCompanyDesc_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WMS_DeliveryCompany (CompanyId, DeliveryCompanyCode) ON DELETE CASCADE
    );
END
GO

-- Sevk yöntemleri (Nebim cdShipmentMethod); tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WMS_ShipmentMethod', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ShipmentMethod
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ShipmentMethod PRIMARY KEY DEFAULT NEWID(),
        ShipmentMethodCode          NVARCHAR(10)     NOT NULL,
        TransportModeCode           NVARCHAR(5)      NULL,                -- Nebim bsTransportMode (kara, deniz, hava ...)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ShipmentMethod_ShipmentMethodCode UNIQUE (ShipmentMethodCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_ShipmentMethodDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ShipmentMethodDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ShipmentMethodDesc PRIMARY KEY DEFAULT NEWID(),
        ShipmentMethodCode          NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ShipmentMethodDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ShipmentMethodDesc UNIQUE (ShipmentMethodCode, LangCode),
        CONSTRAINT FK_WMS_ShipmentMethodDesc_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WMS_ShipmentMethod (ShipmentMethodCode) ON DELETE CASCADE
    );
END
GO

-- [EK] Sağlayıcının kargo firması adı → kargo firması kodu çevirisi (şirkete özel; admin panelinden yönetilir).
IF OBJECT_ID(N'dbo.WMS_DeliveryCompanyMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_DeliveryCompanyMappings
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_DeliveryCompanyMappings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SourceProvider              NVARCHAR(50)     NOT NULL,
        SourceCargoProviderName     NVARCHAR(100)    NOT NULL,            -- sağlayıcının ham değeri (ör. Trendyol "Kolay Gelsin Marketplace")
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_DeliveryCompanyMappings UNIQUE (CompanyId, SourceProvider, SourceCargoProviderName),
        CONSTRAINT FK_WMS_DeliveryCompanyMappings_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WMS_DeliveryCompany (CompanyId, DeliveryCompanyCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   SATIŞ ELEMANLARI (Nebim cdSalesperson karşılığı; şirkete özeldir)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Salesperson', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Salesperson
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Salesperson PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SalespersonCode             NVARCHAR(10)     NOT NULL,
        FirstName                   NVARCHAR(20)     NULL,
        LastName                    NVARCHAR(20)     NULL,
        FirstLastName               AS (LTRIM(RTRIM(ISNULL(FirstName, N'') + N' ' + ISNULL(LastName, N'')))) PERSISTED,
        EMail                       NVARCHAR(100)    NULL,
        SalespersonTeamCode         NVARCHAR(10)     NULL,
        SalespersonTypeCode         NVARCHAR(10)     NULL,
        IsSalespersonTeamLeader     BIT              NOT NULL DEFAULT 0,
        IsWorkOnWholesale           BIT              NOT NULL DEFAULT 0,
        IsWorkOnRetail              BIT              NOT NULL DEFAULT 1,
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        StoreTypeCode               TINYINT          NULL,                -- mağaza carisi (Nebim'de 5 Mağaza)
        StoreCode                   NVARCHAR(30)     NULL,
        EmployeeTypeCode            TINYINT          NULL,                -- personel carisi (Nebim'de 8 Personel)
        EmployeeCode                NVARCHAR(30)     NULL,
        UserId                      UNIQUEIDENTIFIER NULL,                -- NebimAI kullanıcısı (veritabanları arası FK yok)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Salesperson_SalespersonCode UNIQUE (CompanyId, SalespersonCode),
        CONSTRAINT FK_WMS_Salesperson_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_Salesperson_Store FOREIGN KEY (CompanyId, StoreTypeCode, StoreCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WMS_Salesperson_Employee FOREIGN KEY (CompanyId, EmployeeTypeCode, EmployeeCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode)
    );
    CREATE UNIQUE INDEX UX_WMS_Salesperson_UserId ON dbo.WMS_Salesperson (CompanyId, UserId) WHERE UserId IS NOT NULL;
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   STOK HAREKETLERİ (Nebim trStock karşılığı; raftan bağımsız, depo bazlı stok defteri)

   Her satır bir depoya giriş (In_Qty1) veya depodan çıkış (Out_Qty1) hareketidir; satırlar değiştirilmez.
   Depo stoğu = SUM(In_Qty1) - SUM(Out_Qty1). Raf seviyesindeki hareketler WMS_PickingHeaders'ta tutulur:
   depo içinde raftan rafa transfer burada iz bırakmaz, depoya giren/çıkan mal ise iki tabloya da yazılır.
   Hareketi doğuran belge ApplicationCode + ApplicationId ile bağlanır (Nebim ile aynı desen).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Stock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Stock
    (
        StockId                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Stock PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        TransTypeCode               TINYINT          NOT NULL,            -- 1 Giriş, 2 Çıkış (Nebim bsTransType)
        ProcessCode                 NVARCHAR(10)     NOT NULL,            -- hareket türü: PUR mal kabul, ORD sipariş sevki, CLM iade kabul, TRF depolar arası transfer, CNT sayım farkı
        IsReturn                    BIT              NOT NULL DEFAULT 0,

        -- Belge
        DocumentDate                DATE             NOT NULL,
        DocumentTime                TIME             NOT NULL DEFAULT '00:00:00',
        DocumentNumber              NVARCHAR(100)    NULL,
        OperationDate               DATE             NOT NULL,
        OperationTime               TIME             NOT NULL DEFAULT '00:00:00',

        -- Ürün
        ItemCode                    NVARCHAR(100)    NOT NULL,
        ColorCode                   NVARCHAR(30)     NULL,
        ItemDim1Code                NVARCHAR(30)     NULL,
        BatchCode                   NVARCHAR(20)     NULL,
        ManufactureDate             DATE             NULL,
        ExpiryDate                  DATE             NULL,

        -- Cari (sipariş sevkinde müşteri, mal kabulde tedarikçi)
        CurrAccTypeCode             TINYINT          NULL,
        CurrAccCode                 NVARCHAR(30)     NULL,

        -- Lokasyon
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        WarehouseCode               NVARCHAR(30)     NOT NULL,
        FromOfficeCode              NVARCHAR(30)     NULL,                -- depolar arası transferde çıkış yapılan ofis/depo
        FromWarehouseCode           NVARCHAR(30)     NULL,

        -- Miktar
        In_Qty1                     DECIMAL(18,3)    NOT NULL DEFAULT 0,
        Out_Qty1                    DECIMAL(18,3)    NOT NULL DEFAULT 0,

        -- Kaynak belge
        ApplicationCode             NVARCHAR(10)     NOT NULL,            -- Order, Claim, Picking, Count, Manual
        ApplicationId               UNIQUEIDENTIFIER NULL,                -- OrderHeaderId / ClaimId / PickingId / ShelfCountId
        LineDescription             NVARCHAR(MAX)    NULL,

        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WMS_Stock_TransType CHECK (TransTypeCode IN (1, 2)),
        CONSTRAINT CK_WMS_Stock_Qty CHECK (In_Qty1 >= 0 AND Out_Qty1 >= 0 AND (In_Qty1 > 0 OR Out_Qty1 > 0)),
        CONSTRAINT FK_WMS_Stock_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_Stock_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_Stock_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_Stock_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WMS_Batch (CompanyId, BatchCode),
        CONSTRAINT FK_WMS_Stock_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WMS_Stock_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_Stock_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_Stock_FromOffices FOREIGN KEY (CompanyId, FromOfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_Stock_FromWarehouses FOREIGN KEY (CompanyId, FromWarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode)
    );
    -- Depo bazlı anlık stok (Nebim IX_trStock_WarehouseInventory / LastInventory)
    CREATE INDEX IX_WMS_Stock_WarehouseInventory ON dbo.WMS_Stock (CompanyId, WarehouseCode, ItemCode, ColorCode, ItemDim1Code) INCLUDE (In_Qty1, Out_Qty1);
    -- Ürün / varyant hareket geçmişi (Nebim IX_trStock_ItemVariant)
    CREATE INDEX IX_WMS_Stock_ItemVariant ON dbo.WMS_Stock (CompanyId, ItemCode, ColorCode, ItemDim1Code, OperationDate, TransTypeCode, IsReturn);
    -- Belgeden harekete ulaşma (Nebim IX_trStock_ApplicationID)
    CREATE INDEX IX_WMS_Stock_Application ON dbo.WMS_Stock (ApplicationCode, ApplicationId);
    -- Cari hareketleri (Nebim IX_trStock_CurrAcc)
    CREATE INDEX IX_WMS_Stock_CurrAcc ON dbo.WMS_Stock (CompanyId, CurrAccTypeCode, CurrAccCode, OperationDate) WHERE CurrAccCode IS NOT NULL;
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   SİPARİŞLER
   ═══════════════════════════════════════════════════════════════════════ */

-- [EK] Sağlayıcı durumu → WMS durumu çevirisi (koda gömülmez, admin panelinden yönetilir).
IF OBJECT_ID(N'dbo.WMS_OrderStatusMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_OrderStatusMappings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_OrderStatusMappings PRIMARY KEY DEFAULT NEWID(),
        SourceProvider      NVARCHAR(50)     NOT NULL,
        SourceStatus        NVARCHAR(100)    NOT NULL,
        Status              TINYINT          NOT NULL,  -- Orders.Status değerleri
        IsPickable          BIT              NOT NULL DEFAULT 0,  -- bu durumdaki sipariş toplama emrine alınabilir mi
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_OrderStatusMappings UNIQUE (SourceProvider, SourceStatus)
    );
END
GO

/*
    Sipariş başlığı (Nebim trOrderHeader karşılığı). Bir satır = sağlayıcıdaki bir gönderilecek paket.
    Trendyol'da bir sipariş numarası birden fazla pakete (shipmentPackageId) bölünebildiği için
    tekillik SourceOrderKey üzerinden sağlanır: paket kimliği varsa o, yoksa sipariş numarası/ID.
    Tutarlar başlıkta tutulmaz (Nebim gibi); satır bazında WMS_OrderLineCurrencies'te tutulur.
    Kargo ücreti, hizmet tipindeki (ItemTypeCode = 4) bir ürünle ayrı satır olarak yazılır.
*/
IF OBJECT_ID(N'dbo.WMS_Orders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Orders
    (
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Orders PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        OrderNumber                 NVARCHAR(30)     NOT NULL,   -- WMS sipariş numarası (şirket içinde sıralı üretilir)
        DocumentNumber              NVARCHAR(100)    NOT NULL,   -- sağlayıcıdaki sipariş numarası
        IsCancelOrder               BIT              NOT NULL DEFAULT 0,
        OrderDate                   DATE             NOT NULL,
        OrderTime                   TIME             NOT NULL DEFAULT '00:00:00',
        Description                 NVARCHAR(MAX)    NULL,       -- müşteri notu
        InternalDescription         NVARCHAR(MAX)    NULL,       -- depo içi not

        -- Müşteri (ilişki + listeleme için snapshot)
        CurrAccTypeCode             TINYINT          NULL,
        CurrAccCode                 NVARCHAR(30)     NULL,
        ShippingPostalAddressId     UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_Orders_ShippingPostalAddress REFERENCES dbo.WMS_CustomerAddresses (PostalAddressId),
        BillingPostalAddressId      UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_Orders_BillingPostalAddress REFERENCES dbo.WMS_CustomerAddresses (PostalAddressId),
        CustomerFullName            NVARCHAR(250)    NULL,
        CustomerEmail               NVARCHAR(250)    NULL,
        CustomerPhone               NVARCHAR(50)     NULL,
        IsCommercial                BIT              NOT NULL DEFAULT 0,

        -- Ofis / depo
        OfficeCode                  NVARCHAR(30)     NULL,
        WarehouseCode               NVARCHAR(30)     NULL,

        -- Döviz / ödeme
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        SourcePaymentMethod         NVARCHAR(100)    NULL,       -- sağlayıcının ham ödeme yöntemi (CREDIT_CARD, ...)
        PaymentMethodCode           NVARCHAR(20)     NULL,       -- WMS_PaymentMethodMappings ile çevrilen Nebim kodu
        IsVatIncluded               BIT              NOT NULL DEFAULT 1,
        IsSalesViaInternet          BIT              NOT NULL DEFAULT 1,
        IsCashOnDelivery            BIT              NOT NULL DEFAULT 0,
        ShipmentMethodCode          NVARCHAR(10)     NULL,       -- pazaryeri siparişlerinde 2 (Kargo Şirketi İle)

        -- Kaynak (Nebim ApplicationCode/ApplicationID karşılığı)
        SourceProvider              NVARCHAR(50)     NOT NULL,
        CompanyExtensionId          UNIQUEIDENTIFIER NULL,
        SourceOrderKey              NVARCHAR(100)    NOT NULL,
        ExternalOrderId             NVARCHAR(100)    NULL,
        ExternalPackageId           NVARCHAR(100)    NULL,
        SalesChannel                NVARCHAR(50)     NULL,       -- Trendyol channelId, Shopify sales channel ...
        SyncSource                  TINYINT          NOT NULL DEFAULT 1,  -- 1 Servis (çekme), 2 Webhook, 3 Manuel

        -- Durum
        SourceStatus                NVARCHAR(100)    NULL,
        Status                      TINYINT          NOT NULL DEFAULT 0,  -- 0 Yeni, 1 Onaylandı, 2 Toplanıyor, 3 Toplandı, 4 Paketlendi, 5 Kargoda, 6 Teslim edildi, 7 İptal, 8 İade
        StatusDate                  DATETIME2        NULL,
        SourceLastModifiedDate      DATETIME2        NULL,       -- webhook/servis sırası karışırsa eski veri yeniyi ezmesin
        AgreedDeliveryDate          DATETIME2        NULL,       -- kargoya son teslim tarihi; toplama önceliği index'inde kullanılır

        -- Diğer
        IsGiftBoxRequested          BIT              NOT NULL DEFAULT 0,
        GiftMessage                 NVARCHAR(1000)   NULL,
        RawPayload                  NVARCHAR(MAX)    NULL,
        LastSyncedDate              DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),

        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Orders_OrderNumber UNIQUE (CompanyId, OrderNumber),
        CONSTRAINT UQ_WMS_Orders_Source UNIQUE (CompanyId, SourceProvider, SourceOrderKey),
        CONSTRAINT FK_WMS_Orders_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WMS_Orders_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_Orders_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_Orders_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_Orders_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_Orders_PaymentMethod FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.WMS_PaymentMethod (PaymentMethodCode),
        CONSTRAINT FK_WMS_Orders_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WMS_ShipmentMethod (ShipmentMethodCode)
    );
    CREATE INDEX IX_WMS_Orders_DocumentNumber ON dbo.WMS_Orders (CompanyId, DocumentNumber);
    CREATE INDEX IX_WMS_Orders_Status ON dbo.WMS_Orders (CompanyId, WarehouseCode, Status, AgreedDeliveryDate);
    CREATE INDEX IX_WMS_Orders_OrderDate ON dbo.WMS_Orders (CompanyId, OrderDate);
END
GO

/*
    Siparişin adres kopyası (Nebim tpOrderPostalAddress): sipariş anındaki teslimat ve fatura adresi.
    Müşteri adresi sonradan değişse de sipariş bu kopyayla basılır / kargolanır / faturalanır.
*/
IF OBJECT_ID(N'dbo.WMS_OrderPostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_OrderPostalAddresses
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_OrderPostalAddresses PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_OrderPostalAddresses_Orders REFERENCES dbo.WMS_Orders (OrderHeaderId) ON DELETE CASCADE,
        AddressTypeCode             TINYINT          NOT NULL,            -- 1 Teslimat, 2 Fatura
        FirstName                   NVARCHAR(60)     NULL,
        LastName                    NVARCHAR(60)     NULL,
        FirstLastName               AS (LTRIM(RTRIM(ISNULL(FirstName, N'') + N' ' + ISNULL(LastName, N'')))) PERSISTED,
        CompanyName                 NVARCHAR(200)    NULL,
        Phone                       NVARCHAR(50)     NULL,
        Address                     NVARCHAR(1000)   NOT NULL,
        QuarterName                 NVARCHAR(200)    NULL,
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        CityName                    NVARCHAR(100)    NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOffice                   NVARCHAR(100)    NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_OrderPostalAddresses UNIQUE (OrderHeaderId, AddressTypeCode)
    );
END
GO

/*
    Siparişin kargo gönderileri. Kargo firması/takip no değişebildiği veya yeniden gönderim yapılabildiği için
    bir siparişte birden fazla satır olabilir; geçerli gönderi IsCurrent = 1 olan tek satırdır.
*/
IF OBJECT_ID(N'dbo.WMS_OrderCargos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_OrderCargos
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_OrderCargos PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_OrderCargos_Orders REFERENCES dbo.WMS_Orders (OrderHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CargoProviderName           NVARCHAR(100)    NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NULL,       -- CargoProviderName'in WMS_DeliveryCompanyMappings ile çevrilmiş kodu
        CargoTrackingNumber         NVARCHAR(100)    NULL,
        CargoTrackingLink           NVARCHAR(1000)   NULL,
        CargoSenderNumber           NVARCHAR(100)    NULL,       -- kargo gönderi barkodu
        CargoDeci                   DECIMAL(18,3)    NULL,
        PackageCount                INT              NOT NULL DEFAULT 1,
        DeliveryType                NVARCHAR(50)     NULL,
        IsFastDelivery              BIT              NOT NULL DEFAULT 0,
        EstimatedDeliveryStartDate  DATETIME2        NULL,
        EstimatedDeliveryEndDate    DATETIME2        NULL,
        ShippedDate                 DATETIME2        NULL,
        DeliveredDate               DATETIME2        NULL,
        IsCurrent                   BIT              NOT NULL DEFAULT 1,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_OrderCargos_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WMS_DeliveryCompany (CompanyId, DeliveryCompanyCode)
    );
    CREATE UNIQUE INDEX UX_WMS_OrderCargos_Current ON dbo.WMS_OrderCargos (OrderHeaderId) WHERE IsCurrent = 1;
    CREATE INDEX IX_WMS_OrderCargos_Tracking ON dbo.WMS_OrderCargos (CompanyId, CargoTrackingNumber) WHERE CargoTrackingNumber IS NOT NULL;
END
GO

-- Sipariş satırı (Nebim trOrderLine karşılığı). Tutarlar WMS_OrderLineCurrencies'te.
IF OBJECT_ID(N'dbo.WMS_OrderLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_OrderLines
    (
        OrderLineId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_OrderLines PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_OrderLines_Orders REFERENCES dbo.WMS_Orders (OrderHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SortOrder                   INT              NOT NULL,
        ExternalLineId              NVARCHAR(100)    NULL,

        -- Ürün (barkodla WMS_ItemBarcodes'a eşlenir; eşleşmezse ItemCode boş kalır)
        ItemCode                    NVARCHAR(100)    NULL,
        ColorCode                   NVARCHAR(30)     NULL,
        ItemDim1Code                NVARCHAR(30)     NULL,
        UsedBarcode                 NVARCHAR(100)    NULL,       -- sağlayıcıdan gelen barkod
        StockCode                   NVARCHAR(100)    NULL,       -- sağlayıcıdaki satıcı stok kodu (merchantSku)
        ExternalProductId           NVARCHAR(100)    NULL,       -- Trendyol contentId, Shopify productId ...
        ProductName                 NVARCHAR(500)    NULL,       -- sipariş anındaki ürün bilgisi (snapshot)
        ProductColor                NVARCHAR(100)    NULL,
        ProductSize                 NVARCHAR(100)    NULL,
        ProductImageUrl             NVARCHAR(1000)   NULL,
        LineDescription             NVARCHAR(MAX)    NULL,

        -- Miktarlar
        Qty1                        DECIMAL(18,3)    NOT NULL,
        CancelQty1                  DECIMAL(18,3)    NOT NULL DEFAULT 0,
        PickedQty1                  DECIMAL(18,3)    NOT NULL DEFAULT 0,
        ReturnedQty1                DECIMAL(18,3)    NOT NULL DEFAULT 0,
        CancelDate                  DATETIME2        NULL,
        CancelledBy                 NVARCHAR(100)    NULL,
        CancelReason                NVARCHAR(500)    NULL,

        -- Fiyat / vergi
        VatRate                     DECIMAL(5,2)     NOT NULL DEFAULT 0,
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        Price                       MONEY            NOT NULL DEFAULT 0,   -- birim fiyat (PriceCurrencyCode cinsinden)
        CommissionRate              DECIMAL(9,4)     NULL,
        SalespersonCode             NVARCHAR(10)     NULL,

        -- Durum
        SourceStatus                NVARCHAR(100)    NULL,
        Status                      TINYINT          NOT NULL DEFAULT 0,  -- Orders.Status ile aynı değerler

        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_OrderLines_SortOrder UNIQUE (OrderHeaderId, SortOrder),
        CONSTRAINT FK_WMS_OrderLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_OrderLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_OrderLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_OrderLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_OrderLines_PriceCurrencyCode FOREIGN KEY (PriceCurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_OrderLines_Salesperson FOREIGN KEY (CompanyId, SalespersonCode) REFERENCES dbo.WMS_Salesperson (CompanyId, SalespersonCode)
    );
    CREATE INDEX IX_WMS_OrderLines_External ON dbo.WMS_OrderLines (OrderHeaderId, ExternalLineId);
    CREATE INDEX IX_WMS_OrderLines_Item ON dbo.WMS_OrderLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
    CREATE INDEX IX_WMS_OrderLines_UsedBarcode ON dbo.WMS_OrderLines (CompanyId, UsedBarcode);
END
GO

/*
    Satır tutarları, para birimi bazında (Nebim trOrderLineCurrency karşılığı).
    Her satır için en az yerel para birimi (LocalCurrencyCode) satırı yazılır; belge dövizliyse Doc_CurrencyCode satırı da eklenir.
    VI = KDV dahil. İndirim yuvaları:
        LDiscount1 = satıcı satır indirimi, LDiscount2 = platform satır indirimi, LDiscount3-5 = boş
        TDiscount1 = satıcı sipariş geneli indirimi (satırlara dağıtılmış), TDiscount2 = platform sipariş geneli indirimi, TDiscount3-5 = boş
*/
IF OBJECT_ID(N'dbo.WMS_OrderLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_OrderLineCurrencies
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_OrderLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        OrderLineId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_OrderLineCurrencies_OrderLines REFERENCES dbo.WMS_OrderLines (OrderLineId) ON DELETE CASCADE,
        CurrencyCode                NVARCHAR(10)     NOT NULL,
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode        NVARCHAR(10)     NOT NULL,
        PriceVI                     MONEY            NOT NULL DEFAULT 0,
        AmountVI                    MONEY            NOT NULL DEFAULT 0,
        Price                       MONEY            NOT NULL DEFAULT 0,
        Amount                      MONEY            NOT NULL DEFAULT 0,
        LDiscount1                  MONEY            NOT NULL DEFAULT 0,
        LDiscount2                  MONEY            NOT NULL DEFAULT 0,
        LDiscount3                  MONEY            NOT NULL DEFAULT 0,
        LDiscount4                  MONEY            NOT NULL DEFAULT 0,
        LDiscount5                  MONEY            NOT NULL DEFAULT 0,
        LDiscountVI1                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI2                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI3                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI4                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI5                MONEY            NOT NULL DEFAULT 0,
        TDiscount1                  MONEY            NOT NULL DEFAULT 0,
        TDiscount2                  MONEY            NOT NULL DEFAULT 0,
        TDiscount3                  MONEY            NOT NULL DEFAULT 0,
        TDiscount4                  MONEY            NOT NULL DEFAULT 0,
        TDiscount5                  MONEY            NOT NULL DEFAULT 0,
        TDiscountVI1                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI2                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI3                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI4                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI5                MONEY            NOT NULL DEFAULT 0,
        TaxBase                     MONEY            NOT NULL DEFAULT 0,   -- KDV matrahı
        Pct                         MONEY            NOT NULL DEFAULT 0,   -- ÖTV
        Vat                         MONEY            NOT NULL DEFAULT 0,
        VatDeduction                MONEY            NOT NULL DEFAULT 0,   -- KDV tevkifatı
        NetAmount                   MONEY            NOT NULL DEFAULT 0,   -- ödenecek tutar (KDV dahil, indirimler düşülmüş)
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_OrderLineCurrencies UNIQUE (OrderLineId, CurrencyCode),
        CONSTRAINT FK_WMS_OrderLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_OrderLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode)
    );
END
GO

-- [EK] Sağlayıcının ham indirim kırılımı (Trendyol discountDetails, Shopify discountApplications); tutarlar LDiscount/TDiscount yuvalarına özetlenir.
IF OBJECT_ID(N'dbo.WMS_OrderDiscounts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_OrderDiscounts
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_OrderDiscounts PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId       UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_OrderDiscounts_Orders REFERENCES dbo.WMS_Orders (OrderHeaderId) ON DELETE CASCADE,
        OrderLineId         UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_OrderDiscounts_OrderLines REFERENCES dbo.WMS_OrderLines (OrderLineId),  -- boş = sipariş geneli
        DiscountSource      TINYINT          NOT NULL,  -- 1 Satıcı, 2 Platform
        DiscountType        NVARCHAR(100)    NULL,
        DiscountDescription NVARCHAR(500)    NULL,
        Amount              MONEY            NOT NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WMS_OrderDiscounts_Order ON dbo.WMS_OrderDiscounts (OrderHeaderId);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   İADELER
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Claims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Claims
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Claims PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode           NVARCHAR(30)     NULL,
        OrderHeaderId           UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_Claims_Orders REFERENCES dbo.WMS_Orders (OrderHeaderId),
        CurrAccTypeCode         TINYINT          NULL,
        CurrAccCode             NVARCHAR(30)     NULL,

        SourceProvider          NVARCHAR(50)     NOT NULL,
        CompanyExtensionId      UNIQUEIDENTIFIER NULL,
        ExternalClaimId         NVARCHAR(100)    NOT NULL,
        OrderNumber             NVARCHAR(100)    NULL,
        SyncSource              TINYINT          NOT NULL DEFAULT 1,  -- 1 Servis, 2 Webhook, 3 Manuel

        ClaimDate               DATETIME2        NOT NULL,
        SourceStatus            NVARCHAR(100)    NULL,
        Status                  TINYINT          NOT NULL DEFAULT 0,  -- 0 Oluştu, 1 Yolda, 2 Depoya ulaştı, 3 Kontrol edildi, 4 Kabul, 5 Red, 9 İptal
        SourceLastModifiedDate  DATETIME2        NULL,

        CustomerFullName        NVARCHAR(250)    NULL,
        CargoProviderName       NVARCHAR(100)    NULL,
        DeliveryCompanyCode     NVARCHAR(10)     NULL,       -- CargoProviderName'in WMS_DeliveryCompanyMappings ile çevrilmiş kodu
        CargoTrackingNumber     NVARCHAR(100)    NULL,
        CargoTrackingLink       NVARCHAR(1000)   NULL,
        CargoSenderNumber       NVARCHAR(100)    NULL,
        ReceivedDate            DATETIME2        NULL,
        ReceivedByUserId        UNIQUEIDENTIFIER NULL,
        Note                    NVARCHAR(2000)   NULL,
        RawPayload              NVARCHAR(MAX)    NULL,
        LastSyncedDate          DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Claims_Source UNIQUE (CompanyId, SourceProvider, ExternalClaimId),
        CONSTRAINT FK_WMS_Claims_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WMS_Claims_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_Claims_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WMS_DeliveryCompany (CompanyId, DeliveryCompanyCode)
    );
    CREATE INDEX IX_WMS_Claims_Status ON dbo.WMS_Claims (CompanyId, Status, ClaimDate);
    CREATE INDEX IX_WMS_Claims_CargoTracking ON dbo.WMS_Claims (CargoTrackingNumber) WHERE CargoTrackingNumber IS NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.WMS_ClaimLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_ClaimLines
    (
        ClaimLineId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_ClaimLines PRIMARY KEY DEFAULT NEWID(),
        ClaimId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_ClaimLines_Claims REFERENCES dbo.WMS_Claims (Id) ON DELETE CASCADE,
        OrderLineId             UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_ClaimLines_OrderLines REFERENCES dbo.WMS_OrderLines (OrderLineId),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ExternalClaimLineId     NVARCHAR(100)    NOT NULL,  -- Trendyol claimLineItemId (onay çağrısında kullanılır)

        Barcode                 NVARCHAR(100)    NULL,
        ItemCode                NVARCHAR(100)    NULL,
        ColorCode               NVARCHAR(30)     NULL,
        ItemDim1Code            NVARCHAR(30)     NULL,
        StockCode               NVARCHAR(100)    NULL,
        ProductName             NVARCHAR(500)    NULL,

        Quantity                DECIMAL(18,3)    NOT NULL DEFAULT 1,
        AcceptedQuantity        DECIMAL(18,3)    NOT NULL DEFAULT 0,
        RejectedQuantity        DECIMAL(18,3)    NOT NULL DEFAULT 0,
        UnitPrice               DECIMAL(18,4)    NULL,

        ReasonCode              NVARCHAR(100)    NULL,
        ReasonDescription       NVARCHAR(500)    NULL,
        CustomerNote            NVARCHAR(2000)   NULL,
        SourceStatus            NVARCHAR(100)    NULL,
        Status                  TINYINT          NOT NULL DEFAULT 0,  -- Claims.Status ile aynı değerler
        InspectionResult        TINYINT          NULL,                -- 1 Satılabilir, 2 Hasarlı, 3 Eksik/Yanlış ürün
        InspectionNote          NVARCHAR(1000)   NULL,
        PutAwayWarehouseCode    NVARCHAR(30)     NULL,                -- iade ürünün yerleştirildiği raf
        PutAwayShelfCode        NVARCHAR(50)     NULL,

        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_ClaimLines_External UNIQUE (ClaimId, ExternalClaimLineId),
        CONSTRAINT FK_WMS_ClaimLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_ClaimLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_ClaimLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_ClaimLines_Shelves FOREIGN KEY (CompanyId, PutAwayWarehouseCode, PutAwayShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   EMİRLER (toplama / yerleştirme / transfer)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_PickingTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PickingTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PickingTypes PRIMARY KEY DEFAULT NEWID(),
        PickingTypeCode             NVARCHAR(30)     NOT NULL,
        PickingTypeDescription      NVARCHAR(200)    NOT NULL,
        Direction                   TINYINT          NOT NULL,  -- 1 Giriş (rafa), 2 Çıkış (raftan), 3 Transfer (raftan rafa)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_PickingTypes_Code UNIQUE (PickingTypeCode)
    );
END
GO

-- Sepetler (toplama arabası / kasa). Barkodu okutularak emre bağlanır.
IF OBJECT_ID(N'dbo.WMS_PickingBaskets', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PickingBaskets
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PickingBaskets PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        BasketCode          NVARCHAR(50)     NOT NULL,
        BasketDescription   NVARCHAR(200)    NULL,
        BasketBarcode       NVARCHAR(100)    NOT NULL,
        Capacity            INT              NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Boş, 1 Kullanımda, 2 Bakımda
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_PickingBaskets_BasketCode UNIQUE (CompanyId, BasketCode),
        CONSTRAINT UQ_WMS_PickingBaskets_BasketBarcode UNIQUE (CompanyId, BasketBarcode),
        CONSTRAINT FK_WMS_PickingBaskets_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode)
    );
END
GO

-- Emir başlığı: tek veya çoklu (batch) siparişin toplanması, mal kabul yerleştirmesi, raf transferi ...
IF OBJECT_ID(N'dbo.WMS_Pickings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Pickings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Pickings PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        PickingTypeCode     NVARCHAR(30)     NOT NULL,
        PickingNumber       NVARCHAR(50)     NOT NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Oluşturuldu, 1 Atandı, 2 Başladı, 3 Tamamlandı, 4 Kısmi tamamlandı, 9 İptal
        Priority            INT              NOT NULL DEFAULT 0,
        AssignedUserId      UNIQUEIDENTIFIER NULL,
        StartedDate         DATETIME2        NULL,
        CompletedDate       DATETIME2        NULL,
        Description         NVARCHAR(500)    NULL,
        CreatedByUserId     UNIQUEIDENTIFIER NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Pickings_PickingNumber UNIQUE (CompanyId, PickingNumber),
        CONSTRAINT FK_WMS_Pickings_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_Pickings_Types FOREIGN KEY (PickingTypeCode) REFERENCES dbo.WMS_PickingTypes (PickingTypeCode)
    );
    CREATE INDEX IX_WMS_Pickings_Status ON dbo.WMS_Pickings (CompanyId, WarehouseCode, Status);
END
GO

-- [EK] Emrin planlanan kalemleri: hangi sipariş satırından ne kadar, hangi raftan toplanacak.
IF OBJECT_ID(N'dbo.WMS_PickingLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PickingLines
    (
        PickingLineId       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PickingLines PRIMARY KEY DEFAULT NEWID(),
        PickingId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_PickingLines_Pickings REFERENCES dbo.WMS_Pickings (Id) ON DELETE CASCADE,
        OrderHeaderId       UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_PickingLines_Orders REFERENCES dbo.WMS_Orders (OrderHeaderId),
        OrderLineId         UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_PickingLines_OrderLines REFERENCES dbo.WMS_OrderLines (OrderLineId),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        SuggestedShelfCode  NVARCHAR(50)     NULL,
        BasketCode          NVARCHAR(50)     NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        RequestedQuantity   DECIMAL(18,3)    NOT NULL,
        PickedQuantity      DECIMAL(18,3)    NOT NULL DEFAULT 0,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Bekliyor, 1 Kısmi, 2 Tamam, 3 Bulunamadı
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_PickingLines_Shelves FOREIGN KEY (CompanyId, WarehouseCode, SuggestedShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WMS_PickingLines_Baskets FOREIGN KEY (CompanyId, BasketCode) REFERENCES dbo.WMS_PickingBaskets (CompanyId, BasketCode),
        CONSTRAINT FK_WMS_PickingLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_PickingLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_PickingLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_PickingLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WMS_Batch (CompanyId, BatchCode)
    );
    CREATE INDEX IX_WMS_PickingLines_Picking ON dbo.WMS_PickingLines (PickingId, Status);
    CREATE INDEX IX_WMS_PickingLines_OrderLine ON dbo.WMS_PickingLines (OrderLineId);
END
GO

/*
    Raf Hareket Tablosu: gerçekleşen her stok hareketi (okutma) bir satırdır ve WMS_ShelfStock'u günceller.
    Toplama, yerleştirme, transfer, iade kabul ve sayım düzeltmesi hepsi buraya yazılır (tek stok defteri).
    Not: İçerik satır bazlı olduğundan "ShelfMovements" adı daha açıklayıcı olabilir.
*/
IF OBJECT_ID(N'dbo.WMS_PickingHeaders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_PickingHeaders
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_PickingHeaders PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        PickingId           UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_PickingHeaders_Pickings REFERENCES dbo.WMS_Pickings (Id),
        PickingLineId       UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WMS_PickingHeaders_PickingLines REFERENCES dbo.WMS_PickingLines (PickingLineId),
        MovementType        TINYINT          NOT NULL,  -- 1 Giriş, 2 Çıkış, 3 Transfer, 4 Sayım düzeltme (+/-)
        FromShelfCode       NVARCHAR(50)     NULL,
        ToShelfCode         NVARCHAR(50)     NULL,
        BasketCode          NVARCHAR(50)     NULL,
        Barcode             NVARCHAR(100)    NULL,      -- okutulan barkod
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        Quantity            DECIMAL(18,3)    NOT NULL,
        ReferenceType       TINYINT          NULL,      -- 1 Sipariş, 2 İade, 3 Sayım, 4 Manuel
        ReferenceId         UNIQUEIDENTIFIER NULL,      -- OrderHeaderId / ClaimId / ShelfCountId
        UserId              UNIQUEIDENTIFIER NULL,
        MovementDate        DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        Note                NVARCHAR(500)    NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WMS_PickingHeaders_Shelf CHECK (FromShelfCode IS NOT NULL OR ToShelfCode IS NOT NULL),
        CONSTRAINT FK_WMS_PickingHeaders_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_PickingHeaders_FromShelf FOREIGN KEY (CompanyId, WarehouseCode, FromShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WMS_PickingHeaders_ToShelf FOREIGN KEY (CompanyId, WarehouseCode, ToShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WMS_PickingHeaders_Baskets FOREIGN KEY (CompanyId, BasketCode) REFERENCES dbo.WMS_PickingBaskets (CompanyId, BasketCode),
        CONSTRAINT FK_WMS_PickingHeaders_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_PickingHeaders_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_PickingHeaders_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_PickingHeaders_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WMS_Batch (CompanyId, BatchCode)
    );
    CREATE INDEX IX_WMS_PickingHeaders_Picking ON dbo.WMS_PickingHeaders (PickingId);
    CREATE INDEX IX_WMS_PickingHeaders_Item ON dbo.WMS_PickingHeaders (CompanyId, ItemCode, ColorCode, ItemDim1Code, MovementDate);
    CREATE INDEX IX_WMS_PickingHeaders_Reference ON dbo.WMS_PickingHeaders (ReferenceType, ReferenceId);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   FATURALAR (Nebim trInvoiceHeader / trInvoiceLine / trInvoiceLineCurrency karşılığı)
   Tutarlar başlıkta tutulmaz; satır bazında WMS_InvoiceLineCurrencies'te tutulur (siparişle aynı desen).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Invoices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Invoices
    (
        InvoiceHeaderId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Invoices PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        TransTypeCode               TINYINT          NOT NULL,            -- 1 Giriş (alış), 2 Çıkış (satış)
        ProcessCode                 NVARCHAR(10)     NOT NULL,            -- Nebim süreç kodu (R perakende satış, WS toptan satış ...)
        InvoiceNumber               NVARCHAR(30)     NOT NULL,
        IsReturn                    BIT              NOT NULL DEFAULT 0,
        InvoiceDate                 DATE             NOT NULL,
        InvoiceTime                 TIME             NOT NULL DEFAULT '00:00:00',
        OperationDate               DATE             NOT NULL,
        OperationTime               TIME             NOT NULL DEFAULT '00:00:00',
        Series                      NVARCHAR(5)      NULL,
        SeriesNumber                NUMERIC(19,0)    NULL,
        InvoiceTypeCode             TINYINT          NOT NULL DEFAULT 0,

        -- e-Fatura / e-Arşiv
        IsEInvoice                  BIT              NOT NULL DEFAULT 0,  -- 1 e-Fatura, 0 e-Arşiv / kağıt
        EInvoiceNumber              NVARCHAR(20)     NULL,
        EInvoiceUuid                UNIQUEIDENTIFIER NULL,                -- entegratördeki belge UUID'si (durum sorgusu için)
        EInvoiceStatusCode          SMALLINT         NULL,                -- entegratör durumu (Trendyol E-Faturam: 10 PROCESSING … 405 FAILED)
        InvoiceLink                 NVARCHAR(1000)   NULL,                -- PDF / görüntüleme linki
        SendInvoiceByEMail          BIT              NOT NULL DEFAULT 0,
        EMailAddress                NVARCHAR(250)    NULL,
        SendInvoiceBySMS            BIT              NOT NULL DEFAULT 0,
        GSMNo                       NVARCHAR(60)     NULL,

        Description                 NVARCHAR(MAX)    NULL,
        InternalDescription         NVARCHAR(MAX)    NULL,

        -- Cari / adres
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        ShippingPostalAddressId     UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_Invoices_ShippingPostalAddress REFERENCES dbo.WMS_CustomerAddresses (PostalAddressId),
        BillingPostalAddressId      UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_Invoices_BillingPostalAddress REFERENCES dbo.WMS_CustomerAddresses (PostalAddressId),

        -- Sevk
        ShipmentMethodCode          NVARCHAR(10)     NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NULL,
        DeliveryCompanyBarcode      NVARCHAR(30)     NULL,

        -- Ofis / depo
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        WarehouseCode               NVARCHAR(30)     NULL,

        -- Döviz / ödeme
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        PaymentMethodCode           NVARCHAR(20)     NULL,
        IsVatIncluded               BIT              NOT NULL DEFAULT 1,
        IsSalesViaInternet          BIT              NOT NULL DEFAULT 1,

        -- Durum
        IsOrderBase                 BIT              NOT NULL DEFAULT 1,  -- siparişten mi kesildi
        IsCompleted                 BIT              NOT NULL DEFAULT 0,
        IsPrinted                   BIT              NOT NULL DEFAULT 0,
        IsLocked                    BIT              NOT NULL DEFAULT 0,

        -- Kaynak belge (Nebim ApplicationCode / ApplicationID)
        ApplicationCode             NVARCHAR(10)     NULL,                -- Order, Claim, Picking
        ApplicationId               UNIQUEIDENTIFIER NULL,

        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WMS_Invoices_TransType CHECK (TransTypeCode IN (1, 2)),
        CONSTRAINT UQ_WMS_Invoices_InvoiceNumber UNIQUE (CompanyId, InvoiceNumber),
        CONSTRAINT FK_WMS_Invoices_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WMS_Customers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WMS_Invoices_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WMS_ShipmentMethod (ShipmentMethodCode),
        CONSTRAINT FK_WMS_Invoices_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WMS_DeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WMS_Invoices_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WMS_Offices (CompanyId, OfficeCode),
        CONSTRAINT FK_WMS_Invoices_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WMS_Invoices_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_Invoices_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_Invoices_PaymentMethod FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.WMS_PaymentMethod (PaymentMethodCode)
    );
    CREATE INDEX IX_WMS_Invoices_CurrAcc ON dbo.WMS_Invoices (CompanyId, CurrAccTypeCode, CurrAccCode, InvoiceDate);
    CREATE INDEX IX_WMS_Invoices_InvoiceDate ON dbo.WMS_Invoices (CompanyId, InvoiceDate);
    CREATE INDEX IX_WMS_Invoices_Application ON dbo.WMS_Invoices (ApplicationCode, ApplicationId);
    CREATE INDEX IX_WMS_Invoices_EInvoiceNumber ON dbo.WMS_Invoices (CompanyId, EInvoiceNumber) WHERE EInvoiceNumber IS NOT NULL;
END
GO

-- Faturanın adres kopyası (Nebim tpInvoicePostalAddress): fatura anındaki fatura adresi.
IF OBJECT_ID(N'dbo.WMS_InvoicePostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_InvoicePostalAddresses
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_InvoicePostalAddresses PRIMARY KEY DEFAULT NEWID(),
        InvoiceHeaderId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_InvoicePostalAddresses_Invoices REFERENCES dbo.WMS_Invoices (InvoiceHeaderId) ON DELETE CASCADE,
        FirstName                   NVARCHAR(60)     NULL,
        LastName                    NVARCHAR(60)     NULL,
        FirstLastName               AS (LTRIM(RTRIM(ISNULL(FirstName, N'') + N' ' + ISNULL(LastName, N'')))) PERSISTED,
        CompanyName                 NVARCHAR(200)    NULL,
        Address                     NVARCHAR(1000)   NOT NULL,
        QuarterName                 NVARCHAR(200)    NULL,
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        CityName                    NVARCHAR(100)    NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOffice                   NVARCHAR(100)    NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_InvoicePostalAddresses_InvoiceHeaderId UNIQUE (InvoiceHeaderId)
    );
END
GO

-- Fatura satırı (Nebim trInvoiceLine). Siparişten kesilen satır OrderLineId, toplamadan gelen satır PickingLineId taşır.
IF OBJECT_ID(N'dbo.WMS_InvoiceLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_InvoiceLines
    (
        InvoiceLineId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_InvoiceLines PRIMARY KEY DEFAULT NEWID(),
        InvoiceHeaderId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_InvoiceLines_Invoices REFERENCES dbo.WMS_Invoices (InvoiceHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SortOrder                   INT              NOT NULL,

        -- Ürün
        ItemCode                    NVARCHAR(100)    NOT NULL,
        ColorCode                   NVARCHAR(30)     NULL,
        ItemDim1Code                NVARCHAR(30)     NULL,
        BatchCode                   NVARCHAR(20)     NULL,
        UsedBarcode                 NVARCHAR(100)    NULL,
        LineDescription             NVARCHAR(MAX)    NULL,
        Qty1                        DECIMAL(18,3)    NOT NULL,
        ReturnReasonCode            NVARCHAR(10)     NULL,                -- iade faturasında iade nedeni
        SalespersonCode             NVARCHAR(10)     NULL,

        -- Fiyat / vergi
        VatRate                     DECIMAL(5,2)     NOT NULL DEFAULT 0,
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        Price                       MONEY            NOT NULL DEFAULT 0,   -- birim fiyat (PriceCurrencyCode cinsinden)

        -- Kaynak satırlar
        OrderLineId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_InvoiceLines_OrderLines REFERENCES dbo.WMS_OrderLines (OrderLineId),
        PickingLineId               UNIQUEIDENTIFIER NULL CONSTRAINT FK_WMS_InvoiceLines_PickingLines REFERENCES dbo.WMS_PickingLines (PickingLineId),

        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_InvoiceLines_SortOrder UNIQUE (InvoiceHeaderId, SortOrder),
        CONSTRAINT FK_WMS_InvoiceLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_InvoiceLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_InvoiceLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_InvoiceLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WMS_Batch (CompanyId, BatchCode),
        CONSTRAINT FK_WMS_InvoiceLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_InvoiceLines_PriceCurrencyCode FOREIGN KEY (PriceCurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_InvoiceLines_Salesperson FOREIGN KEY (CompanyId, SalespersonCode) REFERENCES dbo.WMS_Salesperson (CompanyId, SalespersonCode)
    );
    CREATE INDEX IX_WMS_InvoiceLines_OrderLine ON dbo.WMS_InvoiceLines (OrderLineId) WHERE OrderLineId IS NOT NULL;
    CREATE INDEX IX_WMS_InvoiceLines_Item ON dbo.WMS_InvoiceLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
END
GO

/*
    Fatura satırı tutarları, para birimi bazında (Nebim trInvoiceLineCurrency).
    İndirim yuvaları WMS_OrderLineCurrencies ile aynı anlamdadır:
        LDiscount1 = satıcı satır indirimi, LDiscount2 = platform satır indirimi
        TDiscount1 = satıcı sipariş geneli indirimi, TDiscount2 = platform sipariş geneli indirimi
*/
IF OBJECT_ID(N'dbo.WMS_InvoiceLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_InvoiceLineCurrencies
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_InvoiceLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        InvoiceLineId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_InvoiceLineCurrencies_InvoiceLines REFERENCES dbo.WMS_InvoiceLines (InvoiceLineId) ON DELETE CASCADE,
        CurrencyCode                NVARCHAR(10)     NOT NULL,
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode        NVARCHAR(10)     NOT NULL,
        PriceVI                     MONEY            NOT NULL DEFAULT 0,
        AmountVI                    MONEY            NOT NULL DEFAULT 0,
        Price                       MONEY            NOT NULL DEFAULT 0,
        Amount                      MONEY            NOT NULL DEFAULT 0,
        LDiscount1                  MONEY            NOT NULL DEFAULT 0,
        LDiscount2                  MONEY            NOT NULL DEFAULT 0,
        LDiscount3                  MONEY            NOT NULL DEFAULT 0,
        LDiscount4                  MONEY            NOT NULL DEFAULT 0,
        LDiscount5                  MONEY            NOT NULL DEFAULT 0,
        LDiscountVI1                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI2                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI3                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI4                MONEY            NOT NULL DEFAULT 0,
        LDiscountVI5                MONEY            NOT NULL DEFAULT 0,
        TDiscount1                  MONEY            NOT NULL DEFAULT 0,
        TDiscount2                  MONEY            NOT NULL DEFAULT 0,
        TDiscount3                  MONEY            NOT NULL DEFAULT 0,
        TDiscount4                  MONEY            NOT NULL DEFAULT 0,
        TDiscount5                  MONEY            NOT NULL DEFAULT 0,
        TDiscountVI1                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI2                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI3                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI4                MONEY            NOT NULL DEFAULT 0,
        TDiscountVI5                MONEY            NOT NULL DEFAULT 0,
        TaxBase                     MONEY            NOT NULL DEFAULT 0,   -- KDV matrahı
        Pct                         MONEY            NOT NULL DEFAULT 0,   -- ÖTV
        Vat                         MONEY            NOT NULL DEFAULT 0,
        VatDeduction                MONEY            NOT NULL DEFAULT 0,   -- KDV tevkifatı
        StoppageAmount              MONEY            NOT NULL DEFAULT 0,   -- stopaj
        NetAmount                   MONEY            NOT NULL DEFAULT 0,   -- ödenecek tutar
        CreatedUserName             NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName         NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_InvoiceLineCurrencies UNIQUE (InvoiceLineId, CurrencyCode),
        CONSTRAINT FK_WMS_InvoiceLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode),
        CONSTRAINT FK_WMS_InvoiceLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WMS_Currency (CurrencyCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   BARKOD OLUŞTURMA (etiket basımı)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WMS_Labels', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_Labels
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_Labels PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode       NVARCHAR(30)     NULL,
        LabelNumber         NVARCHAR(50)     NOT NULL,
        LabelType           TINYINT          NOT NULL,  -- 1 Ürün, 2 Raf, 3 Sepet, 4 Kargo
        TemplateCode        NVARCHAR(50)     NULL,
        ReferenceType       TINYINT          NULL,      -- 1 Sipariş, 2 İade, 3 Mal kabul
        ReferenceId         UNIQUEIDENTIFIER NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Taslak, 1 Basıldı, 9 İptal
        PrintCount          INT              NOT NULL DEFAULT 0,
        LastPrintedDate     DATETIME2        NULL,
        Description         NVARCHAR(500)    NULL,
        CreatedByUserId     UNIQUEIDENTIFIER NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_Labels_LabelNumber UNIQUE (CompanyId, LabelNumber),
        CONSTRAINT FK_WMS_Labels_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WMS_Warehouses (CompanyId, WarehouseCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WMS_LabelLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_LabelLines
    (
        LabelLineId         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_LabelLines PRIMARY KEY DEFAULT NEWID(),
        LabelId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WMS_LabelLines_Labels REFERENCES dbo.WMS_Labels (Id) ON DELETE CASCADE,
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        Barcode             NVARCHAR(100)    NOT NULL,
        ItemCode            NVARCHAR(100)    NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        WarehouseCode       NVARCHAR(30)     NULL,      -- raf etiketi için
        ShelfCode           NVARCHAR(50)     NULL,
        BasketCode          NVARCHAR(50)     NULL,
        PrintText           NVARCHAR(500)    NULL,      -- etikette görünecek ek metin
        Price               DECIMAL(18,4)    NULL,
        Quantity            INT              NOT NULL DEFAULT 1,  -- basılacak etiket adedi
        PrintedQuantity     INT              NOT NULL DEFAULT 0,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WMS_LabelLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WMS_Items (CompanyId, ItemCode),
        CONSTRAINT FK_WMS_LabelLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WMS_Color (CompanyId, ColorCode),
        CONSTRAINT FK_WMS_LabelLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WMS_ItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WMS_LabelLines_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WMS_Shelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WMS_LabelLines_Baskets FOREIGN KEY (CompanyId, BasketCode) REFERENCES dbo.WMS_PickingBaskets (CompanyId, BasketCode)
    );
    CREATE INDEX IX_WMS_LabelLines_Label ON dbo.WMS_LabelLines (LabelId);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   [EK] ENTEGRASYON (servis / webhook aktarımı)
   ═══════════════════════════════════════════════════════════════════════ */

-- Webhook ve servis yanıtları önce buraya ham olarak yazılır, sonra işlenir.
-- Webhook endpoint'i hızlıca 200 döner; işleme hatası veri kaybettirmez, tekrar denenebilir.
IF OBJECT_ID(N'dbo.WMS_IntegrationInbox', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_IntegrationInbox
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_IntegrationInbox PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SourceProvider      NVARCHAR(50)     NOT NULL,
        CompanyExtensionId  UNIQUEIDENTIFIER NULL,
        SyncSource          TINYINT          NOT NULL,  -- 1 Servis, 2 Webhook
        EntityType          TINYINT          NOT NULL,  -- 1 Sipariş, 2 İade, 3 Ürün, 4 Müşteri
        EventType           NVARCHAR(100)    NULL,      -- sağlayıcının olay adı (orders/create, Created ...)
        ExternalReference   NVARCHAR(100)    NULL,      -- sipariş no / paket id / claim id
        Payload             NVARCHAR(MAX)    NOT NULL,
        PayloadHash         CHAR(64)         NOT NULL,  -- aynı webhook tekrar gelirse iki kez işlenmez
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Bekliyor, 1 İşlendi, 2 Hata, 3 Yok sayıldı
        RetryCount          INT              NOT NULL DEFAULT 0,
        ErrorMessage        NVARCHAR(MAX)    NULL,
        ReceivedDate        DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        ProcessedDate       DATETIME2        NULL,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_IntegrationInbox_Hash UNIQUE (CompanyId, SourceProvider, PayloadHash)
    );
    CREATE INDEX IX_WMS_IntegrationInbox_Pending ON dbo.WMS_IntegrationInbox (Status, ReceivedDate) WHERE Status IN (0, 2);
END
GO

-- Servisle çekmede her mağaza + veri tipi için kaldığı yer (bir sonraki çekme bu tarihten/cursor'dan devam eder).
IF OBJECT_ID(N'dbo.WMS_SyncStates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WMS_SyncStates
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WMS_SyncStates PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SourceProvider      NVARCHAR(50)     NOT NULL,
        CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
        EntityType          TINYINT          NOT NULL,  -- WMS_IntegrationInbox.EntityType ile aynı
        LastSyncedDate      DATETIME2        NULL,      -- sağlayıcı tarafındaki son değişiklik tarihi
        SyncCursor          NVARCHAR(500)    NULL,      -- nextPageToken / cursor tabanlı sağlayıcılar için
        LastRunDate         DATETIME2        NULL,
        LastRunStatus       TINYINT          NULL,      -- 1 Başarılı, 2 Hata
        LastErrorMessage    NVARCHAR(MAX)    NULL,
        IsEnabled           BIT              NOT NULL DEFAULT 1,
        CreatedUserName     NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserName NVARCHAR(20)     NOT NULL DEFAULT (SUBSTRING(SUSER_NAME(), PATINDEX(N'%\%', SUSER_NAME()) + 1, 20)),
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WMS_SyncStates UNIQUE (CompanyExtensionId, EntityType)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   BAŞLANGIÇ VERİLERİ
   ═══════════════════════════════════════════════════════════════════════ */

-- Dövizler ve Türkçe açıklamaları Nebim cdCurrency / cdCurrencyDesc ile aynıdır.
MERGE dbo.WMS_Currency AS target
USING (VALUES
    (N'AED'), (N'ALL'), (N'ARS'), (N'AUD'), (N'BAM'), (N'BGN'), (N'BHD'), (N'BRL'), (N'CAD'), (N'CHF'),
    (N'CNY'), (N'CZK'), (N'DKK'), (N'DZD'), (N'EEK'), (N'EGP'), (N'EUR'), (N'GBP'), (N'GEL'), (N'HKD'),
    (N'HRK'), (N'HUF'), (N'IDR'), (N'ILS'), (N'INR'), (N'IQD'), (N'IRR'), (N'ISK'), (N'JOD'), (N'JPY'),
    (N'KRW'), (N'KWD'), (N'LTL'), (N'LVL'), (N'MKD'), (N'MTL'), (N'MXN'), (N'MYR'), (N'NOK'), (N'NZD'),
    (N'PEN'), (N'PHP'), (N'PKR'), (N'PLN'), (N'QAR'), (N'RON'), (N'RUB'), (N'SAR'), (N'SEK'), (N'SGD'),
    (N'SKK'), (N'SYP'), (N'THB'), (N'TMT'), (N'TRY'), (N'USD'), (N'UZS'), (N'ZAR')
) AS source (CurrencyCode)
ON target.CurrencyCode = source.CurrencyCode
WHEN NOT MATCHED THEN
    INSERT (Id, CurrencyCode) VALUES (NEWID(), source.CurrencyCode);
GO

MERGE dbo.WMS_CurrencyDesc AS target
USING (VALUES
    (N'AED', N'Birleşik Arap Emirlikleri Dirhemi'),
    (N'ALL', N'Arnavutluk Leki'),
    (N'ARS', N'Arjantin Pesosu'),
    (N'AUD', N'Avustralya Doları'),
    (N'BAM', N'Bosna Hersek Markı'),
    (N'BGN', N'Bulgar Levası'),
    (N'BHD', N'Bahreyn Dinarı'),
    (N'BRL', N'Brezilya Reali'),
    (N'CAD', N'Kanada Doları'),
    (N'CHF', N'İsviçre Frangı'),
    (N'CNY', N'Çin Yuanı'),
    (N'CZK', N'Çek Korunası'),
    (N'DKK', N'Danimarka Kronu'),
    (N'DZD', N'Cezayir Dinarı'),
    (N'EEK', N'Estonya Kronu'),
    (N'EGP', N'Mısır Lirası'),
    (N'EUR', N'Avro'),
    (N'GBP', N'İngiliz Sterlini'),
    (N'GEL', N'Gürcistan Larisi'),
    (N'HKD', N'Hong Kong Doları'),
    (N'HRK', N'Hırvatistan Kunası'),
    (N'HUF', N'Macar Forinti'),
    (N'IDR', N'Endonezya Rupisi'),
    (N'ILS', N'Yeni İsrail Şekeli'),
    (N'INR', N'Hindistan Rupisi'),
    (N'IQD', N'Irak Dinarı'),
    (N'IRR', N'İran Riyali'),
    (N'ISK', N'İzlanda Kronu'),
    (N'JOD', N'Ürdün Dinarı'),
    (N'JPY', N'Japon Yeni'),
    (N'KRW', N'Güney Kore Wonu'),
    (N'KWD', N'Kuveyt Dinarı'),
    (N'LTL', N'Litvanya Litası'),
    (N'LVL', N'Letonya Latı'),
    (N'MKD', N'Makedonya Dinarı'),
    (N'MTL', N'Malta Lirası'),
    (N'MXN', N'Meksika Pesosu'),
    (N'MYR', N'Malezya Ringgiti'),
    (N'NOK', N'Norveç Kronu'),
    (N'NZD', N'Yeni Zelanda Doları'),
    (N'PEN', N'Peru Yeni Solü'),
    (N'PHP', N'Filipin Pesosu'),
    (N'PKR', N'Pakistan Rupisi'),
    (N'PLN', N'Polonya Zlotisi'),
    (N'QAR', N'Katar Riyali'),
    (N'RON', N'Yeni Romanya Leyi'),
    (N'RUB', N'Rus Rublesi'),
    (N'SAR', N'Suudi Arabistan Riyali'),
    (N'SEK', N'İsveç Kronu'),
    (N'SGD', N'Singapur Doları'),
    (N'SKK', N'Slovak Korunası'),
    (N'SYP', N'Suriye Lirası'),
    (N'THB', N'Tayland Bahtı'),
    (N'TMT', N'Türkmenistan Manatı'),
    (N'TRY', N'Türk Lirası'),
    (N'USD', N'ABD Doları'),
    (N'UZS', N'Özbekistan Somu'),
    (N'ZAR', N'Güney Afrika Randı')
) AS source (CurrencyCode, CurrencyDescription)
ON target.CurrencyCode = source.CurrencyCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CurrencyCode, LangCode, CurrencyDescription) VALUES (NEWID(), source.CurrencyCode, N'TR', source.CurrencyDescription);
GO

-- Ödeme yöntemleri ve açıklamaları Nebim cdPaymentMethod / cdPaymentMethodDesc ile aynıdır.
MERGE dbo.WMS_PaymentMethod AS target
USING (VALUES
    (N'AGREE'), (N'ANTICIP'), (N'CASH'), (N'CASHFAC'), (N'CASHINV'),
    (N'CONCREDOC'), (N'CONCREDOC/0m'), (N'CONCREDOC/1m'), (N'CONCREDOC/2m'), (N'CONCREDOC/3m'),
    (N'CREDOC'), (N'CREDOC/0m'), (N'CREDOC/1m'), (N'CREDOC/2m'), (N'CREDOC/3m'),
    (N'DOCOLLECT'), (N'HABIT'), (N'INNO'), (N'INPA'), (N'NOPAY'), (N'RECREDOC'), (N'REMBURS'), (N'ULTIMO')
) AS source (PaymentMethodCode)
ON target.PaymentMethodCode = source.PaymentMethodCode
WHEN NOT MATCHED THEN
    INSERT (Id, PaymentMethodCode) VALUES (NEWID(), source.PaymentMethodCode);
GO

MERGE dbo.WMS_PaymentMethodDesc AS target
USING (VALUES
    (N'AGREE',        N'TR', N'Anlaşma Şartlarına Göre Ödeme'),
    (N'AGREE',        N'EN', N'Payment by Agreement'),
    (N'ANTICIP',      N'TR', N'Önceden Ödeme'),
    (N'ANTICIP',      N'EN', N'Payment In Advance'),
    (N'CASH',         N'TR', N'Teslimde Ödeme'),
    (N'CASH',         N'EN', N'Payment on Delivery'),
    (N'CASHFAC',      N'TR', N'Fatura Alındığında Ödeme'),
    (N'CASHFAC',      N'EN', N'Payment on Receipt of the Invoice'),
    (N'CASHINV',      N'TR', N'Fatura Alındığında Ödeme'),
    (N'CASHINV',      N'EN', N'Payment on Receipt of the Invoice'),
    (N'CONCREDOC',    N'TR', N'Onaylanmış, Ödeme Süresi Belirtilmemiş Akreditif (L/C)'),
    (N'CONCREDOC',    N'EN', N'Confirmed, Period of Time for Payment Unspecified'),
    (N'CONCREDOC/0m', N'TR', N'Onaylanmış, İbrazında Ödenecek Akreditif (L/C At Sight)'),
    (N'CONCREDOC/0m', N'EN', N'Confirmed, Payment at Sight'),
    (N'CONCREDOC/1m', N'TR', N'Onaylanmış, Bir Ay sonra (L/C 30 gün)'),
    (N'CONCREDOC/1m', N'EN', N'Confirmed, at the End of the 1 Month'),
    (N'CONCREDOC/2m', N'TR', N'Onaylanmış, İki Ay sonra (L/C 60 gün)'),
    (N'CONCREDOC/2m', N'EN', N'Confirmed, at the End of the 2 Months'),
    (N'CONCREDOC/3m', N'TR', N'Onaylanmış, Üç Ay sonra (L/C 90 gün)'),
    (N'CONCREDOC/3m', N'EN', N'Confirmed, at the End of the 3 Months'),
    (N'CREDOC',       N'TR', N'Onaylanmamış, Ödeme Süresi Belirtilmemiş Akreditif (L/C)'),
    (N'CREDOC',       N'EN', N'Unconfirmed, Period of Time for Payment Unspecified'),
    (N'CREDOC/0m',    N'TR', N'Onaylanmamış, İbrazında Ödenecek Akreditif (L/C At Sight)'),
    (N'CREDOC/0m',    N'EN', N'Unconfirmed, Payment at Sight'),
    (N'CREDOC/1m',    N'TR', N'Onaylanmamış, Bir Ay sonra (L/C 30 gün)'),
    (N'CREDOC/1m',    N'EN', N'Unconfirmed, at the End of the 1 Month'),
    (N'CREDOC/2m',    N'TR', N'Onaylanmamış, İki Ay sonra (L/C 60 gün)'),
    (N'CREDOC/2m',    N'EN', N'Unconfirmed, at the End of the 2 Months'),
    (N'CREDOC/3m',    N'TR', N'Onaylanmamış, Üç Ay sonra (L/C 90 gün)'),
    (N'CREDOC/3m',    N'EN', N'Unconfirmed, at the End of the 3 Months'),
    (N'DOCOLLECT',    N'TR', N'Değişebilir, Ödeme Süresi Belirtilmemiş Akreditif'),
    (N'DOCOLLECT',    N'EN', N'Period of Time for Payment Unspecified'),
    (N'HABIT',        N'TR', N'Teamüle Göre Ödeme'),
    (N'HABIT',        N'EN', N'Payment on Customary Terms'),
    (N'INNO',         N'TR', N'Hemen Ödeme Ve Daha Sonra Kabul'),
    (N'INNO',         N'EN', N'With Immediate Payment and Later Acceptance'),
    (N'INPA',         N'TR', N'Önce Kabul'),
    (N'INPA',         N'EN', N'With Prior Acceptance'),
    (N'NOPAY',        N'TR', N'Ödemesiz'),
    (N'NOPAY',        N'EN', N'Without Payment'),
    (N'RECREDOC',     N'TR', N'Değişebilir, Ödeme Süresi Belirtilmemiş Akreditif'),
    (N'RECREDOC',     N'EN', N'Period of Time for Payment Unspecified'),
    (N'REMBURS',      N'TR', N'Taşıyıcının Tesliminde Ödeme'),
    (N'REMBURS',      N'EN', N'Payment to the Carrier on Delivery'),
    (N'ULTIMO',       N'TR', N'Teslim Edilen Ayın Sonunda'),
    (N'ULTIMO',       N'EN', N'Payment by End of Month of Delivery')
) AS source (PaymentMethodCode, LangCode, PaymentMethodDescription)
ON target.PaymentMethodCode = source.PaymentMethodCode AND target.LangCode = source.LangCode
WHEN NOT MATCHED THEN
    INSERT (Id, PaymentMethodCode, LangCode, PaymentMethodDescription)
    VALUES (NEWID(), source.PaymentMethodCode, source.LangCode, source.PaymentMethodDescription);
GO

-- Sevk yöntemleri ve açıklamaları Nebim cdShipmentMethod / cdShipmentMethodDesc ile aynıdır.
MERGE dbo.WMS_ShipmentMethod AS target
USING (VALUES (N'1'), (N'2'), (N'3')) AS source (ShipmentMethodCode)
ON target.ShipmentMethodCode = source.ShipmentMethodCode
WHEN NOT MATCHED THEN
    INSERT (Id, ShipmentMethodCode) VALUES (NEWID(), source.ShipmentMethodCode);
GO

MERGE dbo.WMS_ShipmentMethodDesc AS target
USING (VALUES
    (N'1', N'Anında Teslim'),
    (N'2', N'Kargo Şirketi İle'),
    (N'3', N'Teslimatçı İle')
) AS source (ShipmentMethodCode, ShipmentMethodDescription)
ON target.ShipmentMethodCode = source.ShipmentMethodCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, ShipmentMethodCode, LangCode, ShipmentMethodDescription)
    VALUES (NEWID(), source.ShipmentMethodCode, N'TR', source.ShipmentMethodDescription);
GO

MERGE dbo.WMS_WarehouseTypes AS target
USING (VALUES
    (1, N'Ana Depo'),
    (2, N'Mağaza'),
    (3, N'İade Deposu'),
    (4, N'Hasarlı Ürün Deposu'),
    (5, N'Transit Depo')
) AS source (WarehouseTypeCode, WarehouseTypeDescription)
ON target.WarehouseTypeCode = source.WarehouseTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, WarehouseTypeCode, WarehouseTypeDescription) VALUES (NEWID(), source.WarehouseTypeCode, source.WarehouseTypeDescription);
GO

MERGE dbo.WMS_CurrAccType AS target
USING (VALUES (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS source (CurrAccTypeCode)
ON target.CurrAccTypeCode = source.CurrAccTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CurrAccTypeCode) VALUES (NEWID(), source.CurrAccTypeCode);
GO

-- Açıklamalar Nebim bsCurrAccTypeDesc ile aynıdır.
MERGE dbo.WMS_CurrAccTypeDesc AS target
USING (VALUES
    (1, N'Tedarikçi'),
    (2, N'Müşteri Adayı'),
    (3, N'Toptan Müşteri'),
    (4, N'Perakende Müşteri'),
    (5, N'Mağaza'),
    (6, N'Banka Hesabı'),
    (7, N'Nakit Kasa'),
    (8, N'Personel'),
    (9, N'İş Başvurusu')
) AS source (CurrAccTypeCode, CurrAccTypeDescription)
ON target.CurrAccTypeCode = source.CurrAccTypeCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CurrAccTypeCode, LangCode, CurrAccTypeDescription) VALUES (NEWID(), source.CurrAccTypeCode, N'TR', source.CurrAccTypeDescription);
GO

MERGE dbo.WMS_CustomerCommunicationTypes AS target
USING (VALUES
    (1, N'E-posta'),
    (2, N'Cep Telefonu'),
    (3, N'Sabit Telefon'),
    (4, N'Faks'),
    (5, N'Web Sitesi')
) AS source (CommunicationTypeCode, CommunicationTypeDescription)
ON target.CommunicationTypeCode = source.CommunicationTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CommunicationTypeCode, CommunicationTypeDescription)
    VALUES (NEWID(), source.CommunicationTypeCode, source.CommunicationTypeDescription);
GO

MERGE dbo.WMS_ItemTypes AS target
USING (VALUES
    (1, N'Ürün'),
    (2, N'Malzeme'),
    (3, N'Karma Koli'),
    (4, N'Hizmet')
) AS source (ItemTypeCode, ItemTypeDescription)
ON target.ItemTypeCode = source.ItemTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, ItemTypeCode, ItemTypeDescription) VALUES (NEWID(), source.ItemTypeCode, source.ItemTypeDescription);
GO

MERGE dbo.WMS_ItemBarcodeTypes AS target
USING (VALUES
    (N'EAN13',    N'EAN-13',             13),
    (N'EAN8',     N'EAN-8',              8),
    (N'UPC',      N'UPC-A',              12),
    (N'CODE128',  N'Code 128',           NULL),
    (N'INTERNAL', N'Dahili Barkod',      NULL),
    (N'MARKET',   N'Pazaryeri Barkodu',  NULL)
) AS source (BarcodeTypeCode, BarcodeTypeDescription, BarcodeLength)
ON target.BarcodeTypeCode = source.BarcodeTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, BarcodeTypeCode, BarcodeTypeDescription, BarcodeLength)
    VALUES (NEWID(), source.BarcodeTypeCode, source.BarcodeTypeDescription, source.BarcodeLength);
GO

MERGE dbo.WMS_PickingTypes AS target
USING (VALUES
    (N'ORDER_PICK',  N'Sipariş Toplama',       2),
    (N'PUT_AWAY',    N'Mal Kabul Yerleştirme', 1),
    (N'TRANSFER',    N'Raf Transferi',         3),
    (N'CLAIM_PUT',   N'İade Yerleştirme',      1),
    (N'COUNT_ADJ',   N'Sayım Düzeltme',        3)
) AS source (PickingTypeCode, PickingTypeDescription, Direction)
ON target.PickingTypeCode = source.PickingTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, PickingTypeCode, PickingTypeDescription, Direction)
    VALUES (NEWID(), source.PickingTypeCode, source.PickingTypeDescription, source.Direction);
GO

MERGE dbo.WMS_ShelfCountTypes AS target
USING (VALUES
    (N'FULL',  N'Genel Sayım', 0),
    (N'SHELF', N'Raf Sayımı',  0),
    (N'BLIND', N'Kör Sayım',   1)
) AS source (ShelfCountTypeCode, ShelfCountTypeDescription, IsBlind)
ON target.ShelfCountTypeCode = source.ShelfCountTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, ShelfCountTypeCode, ShelfCountTypeDescription, IsBlind)
    VALUES (NEWID(), source.ShelfCountTypeCode, source.ShelfCountTypeDescription, source.IsBlind);
GO

-- Trendyol paket durumları → WMS durumu (diğer sağlayıcılar aynı şekilde eklenir).
MERGE dbo.WMS_OrderStatusMappings AS target
USING (VALUES
    (N'trendyol', N'Created',     0, 1),
    (N'trendyol', N'Picking',     2, 1),
    (N'trendyol', N'Invoiced',    4, 1),
    (N'trendyol', N'Shipped',     5, 0),
    (N'trendyol', N'Delivered',   6, 0),
    (N'trendyol', N'UnDelivered', 5, 0),
    (N'trendyol', N'Cancelled',   7, 0),
    (N'trendyol', N'UnSupplied',  7, 0),
    (N'trendyol', N'Returned',    8, 0)
) AS source (SourceProvider, SourceStatus, Status, IsPickable)
ON target.SourceProvider = source.SourceProvider AND target.SourceStatus = source.SourceStatus
WHEN NOT MATCHED THEN
    INSERT (Id, SourceProvider, SourceStatus, Status, IsPickable)
    VALUES (NEWID(), source.SourceProvider, source.SourceStatus, source.Status, source.IsPickable);
GO
