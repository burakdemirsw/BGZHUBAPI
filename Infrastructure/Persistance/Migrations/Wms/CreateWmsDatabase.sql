/*
    WMS şeması (taslak – düzenlemeye açık)

    Tasarım kararları:
    - Ana veritabanının içinde: NebimAI / dbo, tablo adları Wms öneklidir (WmsOrders, WmsShelfCountLines).
      Ayrı DB'den vazgeçildi; Users / Companies / Roles tablolarının WMS sorgularında da kullanılması
      gerekiyor, bu ancak aynı veritabanında gerçek FK ve join ile mümkün.
    - Tüm tablolar BaseEntity kolonlarını taşır: Id (UNIQUEIDENTIFIER; satır tablolarında XxxLineId) ve
      audit kolonları CreatedUserId, CreatedDate, LastUpdatedUserId, UpdatedDate.
      Kullanıcı kolonları dbo.Users (Id)'ye FK verir; servis katmanı oturumdaki UserId'yi açıkça yazar.
      NULL'a izin verilir: başlangıç verisi (seed) ve sistem üretimi kayıtların kullanıcısı yoktur.
    - Tanım tabloları (ofis, depo, raf, ürün, renk, boyut, fiyat listesi, sepet, tipler) Id ile değil
      KOD ile takip edilir: FK'lar (CompanyId, XxxCode) üzerinden kurulur. Id yalnızca teknik PK'dır.
      Belge tabloları (sipariş, iade, emir, sayım, etiket) ve müşteri, başlık–satır ilişkisini Id ile kurar.
    - Çoklu şirket: kodlar şirket içinde tekildir, bu yüzden kod FK'larının hepsi CompanyId'yi de içerir.
      CompanyId taşıyan her tablo ayrıca dbo.Companies (Id)'ye FK verir; kullanıcı kolonları dbo.Users (Id)'ye,
      adres kolonları WmsCountry / WmsState / WmsCity / WmsDistrict'e kod üzerinden FK verir.
      Silme davranışı NO ACTION: WMS kaydı olan şirket/kullanıcı silinemez.
      Sağlayıcıdan gelen adres metni eşleşmeyebilir; bu yüzden kodlar NULL'a açıktır ve CityName/
      DistrictName/QuarterName ham metin olarak saklanır.
    - Varyant: ItemCode + ColorCode (Color) + ItemDim1Code (WmsItemDim1, beden). Renk/boyut kolonları NULL olabilir;
      NULL = varyantsız. SQL Server kompozit FK'yı herhangi bir kolon NULL ise kontrol etmez.
    - Dış kaynaktan (servis/webhook) gelen kayıtlarda:
        SourceProvider      → ExtensionDefinitions kodu ('trendyol', 'hepsiburada', 'ikas', 'shopify', ...)
        CompanyExtensionId  → hangi mağaza/hesap entegrasyonundan geldiği
        External*Id         → sağlayıcıdaki kimlik (idempotent upsert anahtarı)
        SourceStatus        → sağlayıcının ham durumu; Status → WMS iç durumu (WmsOrderStatusMappings ile çevrilir)
        RawPayload          → sağlayıcının ham JSON'u
    - Tutarlar DECIMAL(18,4), miktarlar INT (adet bazlı). Raf kapasitesi, ağırlık ve desi ondalıklıdır.
    - Script tekrar çalıştırılabilir (IF OBJECT_ID ... IS NULL).

    [EK] ile işaretli tablolar ilk listede yoktu, sipariş aktarımı için önerildi.
    [VARSAYIM] ile işaretli tabloların amacı tahmin edildi, kontrol edilmeli.
*/

USE NebimAI;
GO

-- WMS tabloları dbo.Companies / dbo.Users'a FK verir; bunlar yoksa hiçbir tablo oluşturulmaz.
IF OBJECT_ID(N'dbo.Companies', N'U') IS NULL OR OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    RAISERROR(N'Kurulum iptal edildi: dbo.Companies ve dbo.Users bulunamadı. Bu script NebimAI veritabanında çalıştırılmalıdır.', 16, 1);
    SET NOEXEC ON;
END
GO

-- Hesaplanan (PERSISTED) kolonlar ve filtreli index'ler bu ayarları ister; sqlcmd varsayılanı OFF'tur.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ═══════════════════════════════════════════════════════════════════════
   COĞRAFYA (Nebim cdCountry / cdState / cdCity / cdDistrict karşılığı)

   Kodlar ve açıklamalar Nebim'den alınır (SeedWmsGeography.sql). Zincir:
   Ülke → Eyalet/Bölge → İl → İlçe. Tüm şirketler için ortaktır, CompanyId taşımaz.
   Adres tabloları bu tablolara kod üzerinden FK verir; mahalle ayrı tablo değil,
   adreste QuarterName metin alanıdır (Nebim'de de öyle).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsCountry', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCountry
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCountry PRIMARY KEY DEFAULT NEWID(),
        CountryCode                 NVARCHAR(10)   NOT NULL,
        CountryISOCode              NVARCHAR(10)     NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCountry_CountryCode UNIQUE (CountryCode),
        CONSTRAINT FK_WmsCountry_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCountry_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsCountryDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCountryDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCountryDesc PRIMARY KEY DEFAULT NEWID(),
        CountryCode                 NVARCHAR(10)   NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CountryDescription          NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCountryDesc UNIQUE (CountryCode, LangCode),
        CONSTRAINT FK_WmsCountryDesc_WmsCountry FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCountryDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCountryDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsState', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsState
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsState PRIMARY KEY DEFAULT NEWID(),
        StateCode                   NVARCHAR(10)   NOT NULL,
        CountryCode                 NVARCHAR(10)   NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsState_StateCode UNIQUE (StateCode),
        CONSTRAINT FK_WmsState_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsState_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsState_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsStateDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsStateDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsStateDesc PRIMARY KEY DEFAULT NEWID(),
        StateCode                   NVARCHAR(10)   NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        StateDescription            NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsStateDesc UNIQUE (StateCode, LangCode),
        CONSTRAINT FK_WmsStateDesc_WmsState FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsStateDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsStateDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsCity', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCity
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCity PRIMARY KEY DEFAULT NEWID(),
        CityCode                    NVARCHAR(10)   NOT NULL,
        StateCode                   NVARCHAR(10)   NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCity_CityCode UNIQUE (CityCode),
        CONSTRAINT FK_WmsCity_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsCity_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCity_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsCityDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCityDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCityDesc PRIMARY KEY DEFAULT NEWID(),
        CityCode                    NVARCHAR(10)   NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CityDescription             NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCityDesc UNIQUE (CityCode, LangCode),
        CONSTRAINT FK_WmsCityDesc_WmsCity FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCityDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCityDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsDistrict', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDistrict
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDistrict PRIMARY KEY DEFAULT NEWID(),
        DistrictCode                NVARCHAR(30)   NOT NULL,
        CityCode                    NVARCHAR(10)   NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDistrict_DistrictCode UNIQUE (DistrictCode),
        CONSTRAINT FK_WmsDistrict_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsDistrict_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsDistrict_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsDistrictDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDistrictDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDistrictDesc PRIMARY KEY DEFAULT NEWID(),
        DistrictCode                NVARCHAR(30)   NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        DistrictDescription         NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDistrictDesc UNIQUE (DistrictCode, LangCode),
        CONSTRAINT FK_WmsDistrictDesc_WmsDistrict FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDistrictDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsDistrictDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   OFİS VE DEPOLAR
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsOffices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOffices
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOffices PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        OfficeDescription   NVARCHAR(200)    NOT NULL,
        Phone               NVARCHAR(50)     NULL,
        Email               NVARCHAR(200)    NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOffices_OfficeCode UNIQUE (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsOffices_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOffices_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOffices_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Depo tipleri tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsWarehouseTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsWarehouseTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsWarehouseTypes PRIMARY KEY DEFAULT NEWID(),
        WarehouseTypeCode           TINYINT          NOT NULL,
        WarehouseTypeDescription    NVARCHAR(200)    NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsWarehouseTypes_WarehouseTypeCode UNIQUE (WarehouseTypeCode),
        CONSTRAINT FK_WmsWarehouseTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsWarehouseTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsWarehouses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsWarehouses
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsWarehouses PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        OfficeCode              NVARCHAR(30)     NOT NULL,
        WarehouseCode           NVARCHAR(30)     NOT NULL,
        WarehouseDescription    NVARCHAR(200)    NOT NULL,
        WarehouseTypeCode       TINYINT          NOT NULL DEFAULT 1,
        IsDefault               BIT              NOT NULL DEFAULT 0,  -- sipariş aktarımında depo belirtilmezse kullanılır
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsWarehouses_WarehouseCode UNIQUE (CompanyId, WarehouseCode),
        CONSTRAINT UQ_WmsWarehouses_OfficeWarehouse UNIQUE (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsWarehouses_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsWarehouses_WarehouseTypes FOREIGN KEY (WarehouseTypeCode) REFERENCES dbo.WmsWarehouseTypes (WarehouseTypeCode),
        CONSTRAINT FK_WmsWarehouses_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsWarehouses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsWarehouses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsWarehouses_OfficeCode ON dbo.WmsWarehouses (CompanyId, OfficeCode);
END
GO

-- Office adresleri; bir office birden fazla adres tipi taşıyabilir (Nebim cdXxxPostalAddress deseni).
IF OBJECT_ID(N'dbo.WmsOfficePostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOfficePostalAddresses
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOfficePostalAddresses PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        AddressTypeCode             TINYINT          NOT NULL DEFAULT 1,  -- 1 Yasal adres, 2 Sevkiyat, 3 Fatura
        Address                     NVARCHAR(1000)   NOT NULL,
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        QuarterName                 NVARCHAR(200)    NULL,
        CityName                    NVARCHAR(100)    NULL,   -- sağlayıcıdan gelen ham metin; eşleşme kurulamazsa CityId boş kalır
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        Phone                       NVARCHAR(50)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOfficePostalAddresses UNIQUE (CompanyId, OfficeCode, AddressTypeCode),
        CONSTRAINT FK_WmsOfficePostalAddresses_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOfficePostalAddresses_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOfficePostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOfficePostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOfficePostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsOfficePostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsOfficePostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsOfficePostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode)
    );
END
GO

-- Warehouse adresleri; bir warehouse birden fazla adres tipi taşıyabilir (Nebim cdXxxPostalAddress deseni).
IF OBJECT_ID(N'dbo.WmsWarehousePostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsWarehousePostalAddresses
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsWarehousePostalAddresses PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        WarehouseCode               NVARCHAR(30)     NOT NULL,
        AddressTypeCode             TINYINT          NOT NULL DEFAULT 1,  -- 1 Yasal adres, 2 Sevkiyat, 3 Fatura
        Address                     NVARCHAR(1000)   NOT NULL,
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        QuarterName                 NVARCHAR(200)    NULL,
        CityName                    NVARCHAR(100)    NULL,   -- sağlayıcıdan gelen ham metin; eşleşme kurulamazsa CityId boş kalır
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        Phone                       NVARCHAR(50)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsWarehousePostalAddresses UNIQUE (CompanyId, WarehouseCode, AddressTypeCode),
        CONSTRAINT FK_WmsWarehousePostalAddresses_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsWarehousePostalAddresses_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsWarehousePostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsWarehousePostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsWarehousePostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsWarehousePostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsWarehousePostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsWarehousePostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   RENK VE BOYUT (Nebim cdColor / cdItemDim1 karşılığı)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsColor', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsColor
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsColor PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ColorCode           NVARCHAR(30)     NOT NULL,
        ColorHex            NVARCHAR(7)      NULL,      -- #RRGGBB (ekranda renk gösterimi için)
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsColor_ColorCode UNIQUE (CompanyId, ColorCode),
        CONSTRAINT FK_WmsColor_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsColor_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsColor_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsColorDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsColorDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsColorDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ColorCode           NVARCHAR(30)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ColorDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsColorDesc UNIQUE (CompanyId, ColorCode, LangCode),
        CONSTRAINT FK_WmsColorDesc_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsColorDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsColorDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsColorDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemDim1', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemDim1
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemDim1 PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemDim1Code        NVARCHAR(30)     NOT NULL,  -- beden: S, M, L, 38, 40 ...
        SortOrder           INT              NOT NULL DEFAULT 0,  -- beden sıralaması (S < M < L)
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemDim1_ItemDim1Code UNIQUE (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsItemDim1_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemDim1_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemDim1_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemDim1Desc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemDim1Desc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemDim1Desc PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ItemDim1Code            NVARCHAR(30)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemDim1Description     NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemDim1Desc UNIQUE (CompanyId, ItemDim1Code, LangCode),
        CONSTRAINT FK_WmsItemDim1Desc_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemDim1Desc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemDim1Desc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemDim1Desc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   DÖVİZ (Nebim cdCurrency / cdCurrencyDesc karşılığı; tüm şirketler için ortaktır)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsCurrency', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrency
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrency PRIMARY KEY DEFAULT NEWID(),
        CurrencyCode        NVARCHAR(10)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrency_CurrencyCode UNIQUE (CurrencyCode),
        CONSTRAINT FK_WmsCurrency_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrency_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsCurrencyDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrencyDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrencyDesc PRIMARY KEY DEFAULT NEWID(),
        CurrencyCode        NVARCHAR(10)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrencyDescription NVARCHAR(100)    NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrencyDesc UNIQUE (CurrencyCode, LangCode),
        CONSTRAINT FK_WmsCurrencyDesc_Currency FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrencyDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrencyDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   ÖDEME YÖNTEMİ (Nebim cdPaymentMethod / cdPaymentMethodDesc karşılığı; tüm şirketler için ortaktır)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsPaymentMethod', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentMethod
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentMethod PRIMARY KEY DEFAULT NEWID(),
        PaymentMethodCode   NVARCHAR(20)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentMethod_PaymentMethodCode UNIQUE (PaymentMethodCode),
        CONSTRAINT FK_WmsPaymentMethod_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPaymentMethod_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsPaymentMethodDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentMethodDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentMethodDesc PRIMARY KEY DEFAULT NEWID(),
        PaymentMethodCode           NVARCHAR(20)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        PaymentMethodDescription    NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentMethodDesc UNIQUE (PaymentMethodCode, LangCode),
        CONSTRAINT FK_WmsPaymentMethodDesc_PaymentMethod FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.WmsPaymentMethod (PaymentMethodCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsPaymentMethodDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPaymentMethodDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- [EK] Sağlayıcının ödeme yöntemi → Nebim ödeme yöntemi çevirisi (koda gömülmez, admin panelinden yönetilir).
IF OBJECT_ID(N'dbo.WmsPaymentMethodMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentMethodMappings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentMethodMappings PRIMARY KEY DEFAULT NEWID(),
        SourceProvider      NVARCHAR(50)     NOT NULL,
        SourcePaymentMethod NVARCHAR(100)    NOT NULL,   -- sağlayıcının ham değeri (CREDIT_CARD, COD, ...)
        PaymentMethodCode   NVARCHAR(20)     NOT NULL CONSTRAINT FK_WmsPaymentMethodMappings_PaymentMethod REFERENCES dbo.WmsPaymentMethod (PaymentMethodCode),
        IsCashOnDelivery    BIT              NOT NULL DEFAULT 0,  -- kapıda ödeme ise siparişte IsCashOnDelivery = 1 yazılır
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentMethodMappings UNIQUE (SourceProvider, SourcePaymentMethod),
        CONSTRAINT FK_WmsPaymentMethodMappings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPaymentMethodMappings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   PARTİ / LOT (Nebim cdBatch karşılığı)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsBatch', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBatch
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBatch PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BatchCode           NVARCHAR(20)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBatch_BatchCode UNIQUE (CompanyId, BatchCode),
        CONSTRAINT FK_WmsBatch_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsBatch_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsBatch_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsBatchDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBatchDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBatchDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BatchCode           NVARCHAR(20)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BatchDescription    NVARCHAR(100)    NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBatchDesc UNIQUE (CompanyId, BatchCode, LangCode),
        CONSTRAINT FK_WmsBatchDesc_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsBatchDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsBatchDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsBatchDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   ÜRÜN
   ═══════════════════════════════════════════════════════════════════════ */

-- Ürün tipleri tüm şirketler için ortaktır (Nebim cdItemType gibi).
IF OBJECT_ID(N'dbo.WmsItemTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTypes
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTypes PRIMARY KEY DEFAULT NEWID(),
        ItemTypeCode            TINYINT          NOT NULL,
        ItemTypeDescription     NVARCHAR(200)    NOT NULL,
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTypes_ItemTypeCode UNIQUE (ItemTypeCode),
        CONSTRAINT FK_WmsItemTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ürün adı WmsItemDescriptions'ta tutulur (dil bazlı).
IF OBJECT_ID(N'dbo.WmsItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItems
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItems PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemTypeCode        TINYINT          NOT NULL DEFAULT 1,
        ItemCode            NVARCHAR(100)    NOT NULL,  -- stok kodu / model kodu (Trendyol productMainId, Nebim ItemCode)
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItems_ItemCode UNIQUE (CompanyId, ItemCode),
        CONSTRAINT FK_WmsItems_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode),
        CONSTRAINT FK_WmsItems_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItems_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItems_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemDescriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemDescriptions
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemDescriptions PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemDescription     NVARCHAR(500)    NOT NULL,
        LongDescription     NVARCHAR(MAX)    NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemDescriptions UNIQUE (CompanyId, ItemCode, LangCode),
        CONSTRAINT FK_WmsItemDescriptions_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemDescriptions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemDescriptions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemDescriptions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/*
    Ürün varyantları (Nebim prItemVariant): ürün + renk + beden kombinasyonu.
    Barkodlar varyanta bağlanır. Varyantsız ürün için renk ve beden NULL olan tek satır açılır.
*/
IF OBJECT_ID(N'dbo.WmsItemVariants', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemVariants
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemVariants PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        UseInternet         BIT              NOT NULL DEFAULT 1,  -- internet satışına açık mı
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        -- SQL Server UNIQUE kısıtında NULL'lar eşit sayılır: varyantsız ürün için tek satır olur.
        CONSTRAINT UQ_WmsItemVariants UNIQUE (CompanyId, ItemCode, ColorCode, ItemDim1Code),
        CONSTRAINT FK_WmsItemVariants_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemVariants_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsItemVariants_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsItemVariants_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemVariants_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemVariants_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ürün özellik tipleri (Materyal, Sezon, Kalıp ...); şirkete özeldir.
IF OBJECT_ID(N'dbo.WmsItemAttributeType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemAttributeType
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemAttributeType PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode   NVARCHAR(30)     NOT NULL,
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemAttributeType_AttributeTypeCode UNIQUE (CompanyId, AttributeTypeCode),
        CONSTRAINT FK_WmsItemAttributeType_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemAttributeType_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemAttributeType_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemAttributeTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemAttributeTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemAttributeTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        AttributeTypeDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemAttributeTypeDesc UNIQUE (CompanyId, AttributeTypeCode, LangCode),
        CONSTRAINT FK_WmsItemAttributeTypeDesc_ItemAttributeType FOREIGN KEY (CompanyId, AttributeTypeCode) REFERENCES dbo.WmsItemAttributeType (CompanyId, AttributeTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemAttributeTypeDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemAttributeTypeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemAttributeTypeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ürün özellik değerleri kataloğu (Nebim cdItemAttribute): Materyal → PAMUK, KETEN ...
IF OBJECT_ID(N'dbo.WmsItemAttribute', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemAttribute
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemAttribute PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode   NVARCHAR(30)     NOT NULL,
        AttributeCode       NVARCHAR(100)    NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemAttribute UNIQUE (CompanyId, AttributeTypeCode, AttributeCode),
        CONSTRAINT FK_WmsItemAttribute_ItemAttributeType FOREIGN KEY (CompanyId, AttributeTypeCode) REFERENCES dbo.WmsItemAttributeType (CompanyId, AttributeTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemAttribute_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemAttribute_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemAttribute_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemAttributeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemAttributeDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemAttributeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        AttributeTypeCode       NVARCHAR(30)     NOT NULL,
        AttributeCode           NVARCHAR(100)    NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        AttributeDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemAttributeDesc UNIQUE (CompanyId, AttributeTypeCode, AttributeCode, LangCode),
        CONSTRAINT FK_WmsItemAttributeDesc_ItemAttribute FOREIGN KEY (CompanyId, AttributeTypeCode, AttributeCode) REFERENCES dbo.WmsItemAttribute (CompanyId, AttributeTypeCode, AttributeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemAttributeDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemAttributeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemAttributeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ürünün özellik değerleri (Nebim prItemAttribute): her ürün + özellik tipi için tek değer.
IF OBJECT_ID(N'dbo.WmsItemAttributes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemAttributes
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemAttributes PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        AttributeTypeCode   NVARCHAR(30)     NOT NULL,
        AttributeCode       NVARCHAR(100)    NOT NULL,  -- WmsItemAttribute kataloğundaki değer
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemAttributes UNIQUE (CompanyId, ItemCode, AttributeTypeCode),
        CONSTRAINT FK_WmsItemAttributes_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemAttributes_ItemAttributeType FOREIGN KEY (CompanyId, AttributeTypeCode) REFERENCES dbo.WmsItemAttributeType (CompanyId, AttributeTypeCode),
        CONSTRAINT FK_WmsItemAttributes_ItemAttribute FOREIGN KEY (CompanyId, AttributeTypeCode, AttributeCode) REFERENCES dbo.WmsItemAttribute (CompanyId, AttributeTypeCode, AttributeCode),
        CONSTRAINT FK_WmsItemAttributes_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemAttributes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemAttributes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsItemAttributes_Attribute ON dbo.WmsItemAttributes (CompanyId, AttributeTypeCode, AttributeCode);
END
GO

-- Ürün notları (depo uyarısı, paketleme talimatı vb.); bir ürüne birden fazla not girilebilir.
IF OBJECT_ID(N'dbo.WmsItemNotes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemNotes
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemNotes PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        LineNumber          INT              NOT NULL DEFAULT 1,
        Note                NVARCHAR(2000)   NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemNotes UNIQUE (CompanyId, ItemCode, LineNumber),
        CONSTRAINT FK_WmsItemNotes_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemNotes_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemNotes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemNotes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ürün test tipleri (Nebim cdItemTestType): kalite / iade kontrolü tanımları.
IF OBJECT_ID(N'dbo.WmsItemTestType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTestType
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTestType PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemTestTypeCode    NVARCHAR(10)     NOT NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTestType_ItemTestTypeCode UNIQUE (CompanyId, ItemTestTypeCode),
        CONSTRAINT FK_WmsItemTestType_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemTestType_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemTestType_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemTestTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTestTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTestTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ItemTestTypeCode            NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemTestTypeDescription     NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTestTypeDesc UNIQUE (CompanyId, ItemTestTypeCode, LangCode),
        CONSTRAINT FK_WmsItemTestTypeDesc_ItemTestType FOREIGN KEY (CompanyId, ItemTestTypeCode) REFERENCES dbo.WmsItemTestType (CompanyId, ItemTestTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemTestTypeDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemTestTypeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemTestTypeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Barkod tipleri tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsItemBarcodeTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemBarcodeTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemBarcodeTypes PRIMARY KEY DEFAULT NEWID(),
        BarcodeTypeCode             NVARCHAR(20)     NOT NULL,
        BarcodeTypeDescription      NVARCHAR(200)    NOT NULL,
        BarcodeLength               TINYINT          NULL,      -- sabit uzunluklu tiplerde doğrulama için (EAN13 = 13)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemBarcodeTypes_BarcodeTypeCode UNIQUE (BarcodeTypeCode),
        CONSTRAINT FK_WmsItemBarcodeTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemBarcodeTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemBarcodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemBarcodes
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemBarcodes PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        Barcode             NVARCHAR(100)    NOT NULL,
        BarcodeTypeCode     NVARCHAR(20)     NOT NULL DEFAULT N'EAN13',
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        Quantity            INT              NOT NULL DEFAULT 1,  -- barkod okutulunca düşülecek miktar (koli barkodu: 12 vb.)
        SourceProvider      NVARCHAR(50)     NULL,
        ExternalVariantId   NVARCHAR(100)    NULL,      -- Trendyol contentId, Shopify variantId ...
        IsDefault           BIT              NOT NULL DEFAULT 0,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        -- Sipariş satırı barkodla ürüne eşlenir; barkod şirket içinde tekildir.
        CONSTRAINT UQ_WmsItemBarcodes_Barcode UNIQUE (CompanyId, Barcode),
        CONSTRAINT FK_WmsItemBarcodes_ItemBarcodeTypes FOREIGN KEY (BarcodeTypeCode) REFERENCES dbo.WmsItemBarcodeTypes (BarcodeTypeCode),
        CONSTRAINT FK_WmsItemBarcodes_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemBarcodes_ItemVariants FOREIGN KEY (CompanyId, ItemCode, ColorCode, ItemDim1Code) REFERENCES dbo.WmsItemVariants (CompanyId, ItemCode, ColorCode, ItemDim1Code),
        CONSTRAINT FK_WmsItemBarcodes_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsItemBarcodes_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsItemBarcodes_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemBarcodes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemBarcodes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsItemBarcodes_Variant ON dbo.WmsItemBarcodes (CompanyId, ItemCode, ColorCode, ItemDim1Code);
END
GO

-- Fiyat listesi tanımları (Perakende, Pazaryeri, Toptan ...); açıklamalar WmsItemBasePriceDescriptions'ta.
IF OBJECT_ID(N'dbo.WmsItemBasePriceDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemBasePriceDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemBasePriceDesc PRIMARY KEY DEFAULT NEWID(),
        BasePriceCode           NVARCHAR(30)     NOT NULL,
        CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        IsVatIncluded           BIT              NOT NULL DEFAULT 1,
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemBasePriceDesc_BasePriceCode UNIQUE (BasePriceCode),
        CONSTRAINT FK_WmsItemBasePriceDesc_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsItemBasePriceDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemBasePriceDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Fiyat listesi açıklamaları (dil bazlı).
IF OBJECT_ID(N'dbo.WmsItemBasePriceDescriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemBasePriceDescriptions
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemBasePriceDescriptions PRIMARY KEY DEFAULT NEWID(),
        BasePriceCode           NVARCHAR(30)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BasePriceDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemBasePriceDescriptions UNIQUE (BasePriceCode, LangCode),
        CONSTRAINT FK_WmsItemBasePriceDescriptions_Desc FOREIGN KEY (BasePriceCode) REFERENCES dbo.WmsItemBasePriceDesc (BasePriceCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemBasePriceDescriptions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemBasePriceDescriptions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemBasePrices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemBasePrices
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemBasePrices PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        BasePriceCode       NVARCHAR(30)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,      -- NULL = tüm renkler
        ItemDim1Code        NVARCHAR(30)     NULL,      -- NULL = tüm bedenler
        PriceDate           DATE             NOT NULL DEFAULT CAST(GETUTCDATE() AS DATE),  -- fiyatın geçerli olduğu ilk gün; en güncel PriceDate kullanılır
        CurrencyCode        NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        Price               MONEY            NOT NULL DEFAULT 0,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsItemBasePrices_Desc FOREIGN KEY (BasePriceCode) REFERENCES dbo.WmsItemBasePriceDesc (BasePriceCode),
        CONSTRAINT FK_WmsItemBasePrices_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemBasePrices_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsItemBasePrices_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsItemBasePrices_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsItemBasePrices_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemBasePrices_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemBasePrices_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsItemBasePrices ON dbo.WmsItemBasePrices (CompanyId, BasePriceCode, ItemCode, ColorCode, ItemDim1Code, PriceDate);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   RAF
   ═══════════════════════════════════════════════════════════════════════ */

-- Raf kodu depo içinde tekildir; raf referansları (CompanyId, WarehouseCode, ShelfCode) üçlüsüyle kurulur.
IF OBJECT_ID(N'dbo.WmsShelves', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelves
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelves PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShelves_ShelfCode UNIQUE (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT UQ_WmsShelves_ShelfBarcode UNIQUE (CompanyId, ShelfBarcode),
        CONSTRAINT FK_WmsShelves_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsShelves_Parent FOREIGN KEY (CompanyId, WarehouseCode, ParentShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsShelves_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsShelves_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelves_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- [VARSAYIM] Ürün–raf eşleştirmesi: ürünün sabit (pivot) toplama/yerleştirme rafları ve min/max seviyeleri.
IF OBJECT_ID(N'dbo.WmsPivotingShelves', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPivotingShelves
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPivotingShelves PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ShelfCode           NVARCHAR(50)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        Priority            INT              NOT NULL DEFAULT 1,
        MinQuantity         INT              NULL,
        MaxQuantity         INT              NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsPivotingShelves_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsPivotingShelves_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsPivotingShelves_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsPivotingShelves_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsPivotingShelves_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsPivotingShelves_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPivotingShelves_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPivotingShelves_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode)
    );
    CREATE UNIQUE INDEX UX_WmsPivotingShelves ON dbo.WmsPivotingShelves (CompanyId, WarehouseCode, ShelfCode, ItemCode, ColorCode, ItemDim1Code);
END
GO

-- Anlık raf stoğu; her hareket (WmsPickingHeaders) sonrası güncellenir.
IF OBJECT_ID(N'dbo.WmsShelfStock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfStock
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfStock PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ShelfCode           NVARCHAR(50)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        In_Quantity         INT              NOT NULL DEFAULT 0,  -- rafa giren toplam miktar
        Out_Quantity        INT              NOT NULL DEFAULT 0,  -- raftan çıkan toplam miktar
        LastMovementDate    DATETIME2        NULL,
        LastCountDate       DATETIME2        NULL,
        RowVersion          ROWVERSION       NOT NULL,            -- eşzamanlı toplamada stok yarışını önlemek için
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsShelfStock_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsShelfStock_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsShelfStock_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsShelfStock_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsShelfStock_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsShelfStock_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsShelfStock_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfStock_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfStock_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode)
    );
    -- SQL Server unique index'te NULL'lar eşit sayılır: varyantsız ürün rafta tek satır olur.
    CREATE UNIQUE INDEX UX_WmsShelfStock ON dbo.WmsShelfStock (CompanyId, WarehouseCode, ShelfCode, ItemCode, ColorCode, ItemDim1Code, BatchCode);
    CREATE INDEX IX_WmsShelfStock_Item ON dbo.WmsShelfStock (CompanyId, ItemCode, ColorCode, ItemDim1Code) INCLUDE (In_Quantity, Out_Quantity);
END
GO

IF OBJECT_ID(N'dbo.WmsShelfCountTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfCountTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfCountTypes PRIMARY KEY DEFAULT NEWID(),
        ShelfCountTypeCode          NVARCHAR(30)     NOT NULL,
        ShelfCountTypeDescription   NVARCHAR(200)    NOT NULL,
        IsBlind                     BIT              NOT NULL DEFAULT 0,  -- kör sayım: sayan beklenen miktarı görmez
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShelfCountTypes_Code UNIQUE (ShelfCountTypeCode),
        CONSTRAINT FK_WmsShelfCountTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfCountTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsShelfCounts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfCounts
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfCounts PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ToOfficeCode        NVARCHAR(30)     NULL,
        ToWarehouseCode     NVARCHAR(30)     NULL,
        ShelfCountTypeCode  NVARCHAR(30)     NOT NULL,
        CountNumber         NVARCHAR(50)     NOT NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Taslak, 1 Sayılıyor, 2 Tamamlandı, 3 Onaylandı (stok düzeltildi), 9 İptal
        Description         NVARCHAR(500)    NULL,
        StartedDate         DATETIME2        NULL,
        CompletedDate       DATETIME2        NULL,
        ApprovedByUserId    UNIQUEIDENTIFIER NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShelfCounts_CountNumber UNIQUE (CompanyId, CountNumber),
        CONSTRAINT FK_WmsShelfCounts_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsShelfCounts_ToOffices FOREIGN KEY (CompanyId, ToOfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsShelfCounts_ToWarehouses FOREIGN KEY (CompanyId, ToOfficeCode, ToWarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsShelfCounts_Types FOREIGN KEY (ShelfCountTypeCode) REFERENCES dbo.WmsShelfCountTypes (ShelfCountTypeCode),
        CONSTRAINT FK_WmsShelfCounts_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsShelfCounts_ApprovedByUser FOREIGN KEY (ApprovedByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfCounts_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfCounts_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsShelfCountLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfCountLines
    (
        ShelfCountLineId    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfCountLines PRIMARY KEY DEFAULT NEWID(),
        ShelfCountId        UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsShelfCountLines_Counts REFERENCES dbo.WmsShelfCounts (Id) ON DELETE CASCADE,
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        ShelfCode           NVARCHAR(50)     NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        Barcode             NVARCHAR(100)    NULL,
        Quantity            INT              NOT NULL DEFAULT 0,  -- rafta sayılan miktar
        CountedByUserId     UNIQUEIDENTIFIER NULL,
        CountedDate         DATETIME2        NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsShelfCountLines_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsShelfCountLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsShelfCountLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsShelfCountLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsShelfCountLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsShelfCountLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsShelfCountLines_CountedByUser FOREIGN KEY (CountedByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfCountLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfCountLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfCountLines_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode)
    );
    CREATE UNIQUE INDEX UX_WmsShelfCountLines ON dbo.WmsShelfCountLines (ShelfCountId, ShelfCode, ItemCode, ColorCode, ItemDim1Code, BatchCode);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   MÜŞTERİ (Nebim cdCurrAcc yapısı)
   Müşteri (CompanyId, CurrAccTypeCode, CurrAccCode) ile takip edilir; tüm bağlantılar bu üçlüyle kurulur.
   ═══════════════════════════════════════════════════════════════════════ */

-- Cari hesap tipleri (Nebim bsCurrAccType); kodlar Nebim ile aynıdır, tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsCurrAccType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccType
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccType PRIMARY KEY DEFAULT NEWID(),
        CurrAccTypeCode             TINYINT          NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccType_CurrAccTypeCode UNIQUE (CurrAccTypeCode),
        CONSTRAINT FK_WmsCurrAccType_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccType_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsCurrAccTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CurrAccTypeCode             TINYINT          NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrAccTypeDescription      NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccTypeDesc UNIQUE (CurrAccTypeCode, LangCode),
        CONSTRAINT FK_WmsCurrAccTypeDesc_CurrAccType FOREIGN KEY (CurrAccTypeCode) REFERENCES dbo.WmsCurrAccType (CurrAccTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccTypeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccTypeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Müşteri kartı (Nebim cdCurrAcc). Ünvan / görünen ad cdCurrAccDesc'te tutulur.
IF OBJECT_ID(N'dbo.WmsCustomers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCustomers
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCustomers PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL DEFAULT 4 CONSTRAINT FK_WmsCustomers_CurrAccType REFERENCES dbo.WmsCurrAccType (CurrAccTypeCode),  -- 4 Perakende Müşteri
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
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCustomers_CurrAccCode UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsCustomers_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsCustomers_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCustomers_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCustomers_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCustomers_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsCustomers_External ON dbo.WmsCustomers (CompanyId, SourceProvider, ExternalCustomerId)
        WHERE ExternalCustomerId IS NOT NULL;
    CREATE INDEX IX_WmsCustomers_FirstLastName ON dbo.WmsCustomers (CompanyId, FirstLastName);
END
GO

-- Müşteri açıklaması / ünvanı, dil bazlı (Nebim cdCurrAccDesc).
IF OBJECT_ID(N'dbo.WmsCurrAccDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrAccDescription          NVARCHAR(200)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccDesc UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode, LangCode),
        CONSTRAINT FK_WmsCurrAccDesc_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Müşteri özellik tipleri (Nebim cdCurrAccAttributeType); şirkete ve cari tipine özeldir.
IF OBJECT_ID(N'dbo.WmsCurrAccAttributeType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccAttributeType
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccAttributeType PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL CONSTRAINT FK_WmsCurrAccAttributeType_CurrAccType REFERENCES dbo.WmsCurrAccType (CurrAccTypeCode),
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsRequired                  BIT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccAttributeType UNIQUE (CompanyId, CurrAccTypeCode, AttributeTypeCode),
        CONSTRAINT FK_WmsCurrAccAttributeType_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccAttributeType_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccAttributeType_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsCurrAccAttributeTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccAttributeTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccAttributeTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        AttributeTypeDescription    NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccAttributeTypeDesc UNIQUE (CompanyId, CurrAccTypeCode, AttributeTypeCode, LangCode),
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WmsCurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Müşterinin özellik değerleri (Nebim prCurrAccAttribute): her müşteri + özellik tipi için tek değer.
IF OBJECT_ID(N'dbo.WmsCustomerAttributes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCustomerAttributes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCustomerAttributes PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        AttributeCode               NVARCHAR(100)    NULL,
        AttributeValue              NVARCHAR(500)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCustomerAttributes UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode, AttributeTypeCode),
        CONSTRAINT FK_WmsCustomerAttributes_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCustomerAttributes_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WmsCurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode),
        CONSTRAINT FK_WmsCustomerAttributes_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCustomerAttributes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCustomerAttributes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- İletişim tipleri tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsCustomerCommunicationTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCustomerCommunicationTypes
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCustomerCommunicationTypes PRIMARY KEY DEFAULT NEWID(),
        CommunicationTypeCode           TINYINT          NOT NULL,
        CommunicationTypeDescription    NVARCHAR(200)    NOT NULL,
        IsActive                        BIT              NOT NULL DEFAULT 1,
        CreatedUserId                   UNIQUEIDENTIFIER NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCustomerCommunicationTypes_Code UNIQUE (CommunicationTypeCode),
        CONSTRAINT FK_WmsCustomerCommunicationTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCustomerCommunicationTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Müşteri iletişim bilgileri (Nebim prCurrAccCommunication).
IF OBJECT_ID(N'dbo.WmsCustomerCommunications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCustomerCommunications
    (
        CommunicationId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCustomerCommunications PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        CommunicationTypeCode       TINYINT          NOT NULL CONSTRAINT FK_WmsCustomerCommunications_Types REFERENCES dbo.WmsCustomerCommunicationTypes (CommunicationTypeCode),
        CommAddress                 NVARCHAR(250)    NOT NULL,            -- e-posta adresi / telefon numarası
        CanSendAdvert               BIT              NOT NULL DEFAULT 0,
        IsConfirmed                 BIT              NOT NULL DEFAULT 0,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsCustomerCommunications_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCustomerCommunications_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCustomerCommunications_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCustomerCommunications_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsCustomerCommunications ON dbo.WmsCustomerCommunications (CompanyId, CurrAccTypeCode, CurrAccCode, CommunicationTypeCode, CommAddress);
    CREATE INDEX IX_WmsCustomerCommunications_CommAddress ON dbo.WmsCustomerCommunications (CompanyId, CommAddress);
END
GO

/*
    Müşteri adresleri (Nebim prCurrAccPostalAddress).
    Adres satırları değiştirilmez: farklı bir adres gelirse AddressHash farklı olur ve yeni satır açılır.
    Böylece siparişin bağlandığı adres geçmişe dönük bozulmaz (snapshot görevi görür).
    Nebim'den farklı olarak alıcı adı/telefonu da tutulur (pazaryerinde alıcı, müşteriden farklı olabilir).
*/
IF OBJECT_ID(N'dbo.WmsCustomerAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCustomerAddresses
    (
        PostalAddressId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCustomerAddresses PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        AddressTypeCode             TINYINT          NOT NULL,            -- 1 Teslimat, 2 Fatura
        ExternalAddressId           NVARCHAR(100)    NULL,
        Address                     NVARCHAR(1000)   NOT NULL,            -- açık adres (sağlayıcının address1 + address2'si)
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        QuarterName                 NVARCHAR(200)    NULL,                -- mahalle
        CityName                    NVARCHAR(100)    NULL,   -- sağlayıcıdan gelen ham metin; eşleşme kurulamazsa CityId boş kalır
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOffice                   NVARCHAR(100)    NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        RecipientFirstName          NVARCHAR(60)     NULL,
        RecipientLastName           NVARCHAR(60)     NULL,
        RecipientCompanyName        NVARCHAR(250)    NULL,
        RecipientPhone              NVARCHAR(50)     NULL,
        AddressHash                 CHAR(64)         NOT NULL,            -- SHA-256 (normalize edilmiş adres alanları)
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsCustomerAddresses_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCustomerAddresses_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCustomerAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCustomerAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCustomerAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsCustomerAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsCustomerAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsCustomerAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode)
    );
    CREATE UNIQUE INDEX UX_WmsCustomerAddresses_Hash ON dbo.WmsCustomerAddresses (CompanyId, CurrAccTypeCode, CurrAccCode, AddressTypeCode, AddressHash);
END
GO

/*
    Müşterinin varsayılanları (Nebim prCurrAccDefault): her müşteri için tek satır.
    Adres/iletişim satırlarında IsDefault tutulmaz; varsayılan değişince yalnızca bu satır güncellenir.
*/
IF OBJECT_ID(N'dbo.WmsCurrAccDefault', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccDefault
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccDefault PRIMARY KEY DEFAULT NEWID(),
        CompanyId                       UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode                 TINYINT          NOT NULL,
        CurrAccCode                     NVARCHAR(30)     NOT NULL,
        PostalAddressId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_PostalAddress REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
        ShippingAddressId               UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_ShippingAddress REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
        BillingAddressId                UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_BillingAddress REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
        CommunicationId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_Communication REFERENCES dbo.WmsCustomerCommunications (CommunicationId),
        PersonalMobileId                UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_PersonalMobile REFERENCES dbo.WmsCustomerCommunications (CommunicationId),
        EArchiveEMailCommunicationId    UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_EArchiveEMail REFERENCES dbo.WmsCustomerCommunications (CommunicationId),
        EArchiveMobileCommunicationId   UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_EArchiveMobile REFERENCES dbo.WmsCustomerCommunications (CommunicationId),
        CreatedUserId                   UNIQUEIDENTIFIER NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccDefault UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsCurrAccDefault_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccDefault_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccDefault_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccDefault_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   KARGO FİRMALARI (Nebim cdDeliveryCompany / cdDeliveryCompanyDesc karşılığı; şirkete özeldir)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsDeliveryCompany', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDeliveryCompany
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDeliveryCompany PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,
        CurrAccTypeCode             TINYINT          NULL,                -- kargo firmasının cari hesabı (Nebim'de 1 Tedarikçi)
        CurrAccCode                 NVARCHAR(30)     NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDeliveryCompany_DeliveryCompanyCode UNIQUE (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsDeliveryCompany_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsDeliveryCompany_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsDeliveryCompany_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsDeliveryCompany_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsDeliveryCompanyDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDeliveryCompanyDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDeliveryCompanyDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        DeliveryCompanyDescription  NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDeliveryCompanyDesc UNIQUE (CompanyId, DeliveryCompanyCode, LangCode),
        CONSTRAINT FK_WmsDeliveryCompanyDesc_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDeliveryCompanyDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsDeliveryCompanyDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsDeliveryCompanyDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Sevk yöntemleri (Nebim cdShipmentMethod); tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsShipmentMethod', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShipmentMethod
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShipmentMethod PRIMARY KEY DEFAULT NEWID(),
        ShipmentMethodCode          NVARCHAR(10)     NOT NULL,
        TransportModeCode           NVARCHAR(5)      NULL,                -- Nebim bsTransportMode (kara, deniz, hava ...)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShipmentMethod_ShipmentMethodCode UNIQUE (ShipmentMethodCode),
        CONSTRAINT FK_WmsShipmentMethod_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShipmentMethod_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsShipmentMethodDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShipmentMethodDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShipmentMethodDesc PRIMARY KEY DEFAULT NEWID(),
        ShipmentMethodCode          NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ShipmentMethodDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShipmentMethodDesc UNIQUE (ShipmentMethodCode, LangCode),
        CONSTRAINT FK_WmsShipmentMethodDesc_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WmsShipmentMethod (ShipmentMethodCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsShipmentMethodDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShipmentMethodDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- [EK] Sağlayıcının kargo firması adı → kargo firması kodu çevirisi (şirkete özel; admin panelinden yönetilir).
IF OBJECT_ID(N'dbo.WmsDeliveryCompanyMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDeliveryCompanyMappings
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDeliveryCompanyMappings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SourceProvider              NVARCHAR(50)     NOT NULL,
        SourceCargoProviderName     NVARCHAR(100)    NOT NULL,            -- sağlayıcının ham değeri (ör. Trendyol "Kolay Gelsin Marketplace")
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDeliveryCompanyMappings UNIQUE (CompanyId, SourceProvider, SourceCargoProviderName),
        CONSTRAINT FK_WmsDeliveryCompanyMappings_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsDeliveryCompanyMappings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsDeliveryCompanyMappings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsDeliveryCompanyMappings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   STOK HAREKETLERİ (Nebim trStock karşılığı; raftan bağımsız, depo bazlı stok defteri)

   Her satır bir depoya giriş (In_Quantity) veya depodan çıkış (Out_Quantity) hareketidir; satırlar değiştirilmez.
   Depo stoğu = SUM(In_Quantity) - SUM(Out_Quantity). Raf seviyesindeki hareketler WmsPickingHeaders'ta tutulur:
   depo içinde raftan rafa transfer burada iz bırakmaz, depoya giren/çıkan mal ise iki tabloya da yazılır.
   Hareketi doğuran belge ApplicationCode + ApplicationId ile bağlanır (Nebim ile aynı desen).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsStock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsStock
    (
        StockId                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsStock PRIMARY KEY DEFAULT NEWID(),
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
        In_Quantity                 INT              NOT NULL DEFAULT 0,
        Out_Quantity                INT              NOT NULL DEFAULT 0,

        -- Kaynak belge
        ApplicationCode             NVARCHAR(10)     NOT NULL,            -- Order, Claim, Picking, Count, Manual
        ApplicationId               UNIQUEIDENTIFIER NULL,                -- OrderHeaderId / ClaimId / PickingId / ShelfCountId
        LineDescription             NVARCHAR(MAX)    NULL,

        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsStock_TransType CHECK (TransTypeCode IN (1, 2)),
        CONSTRAINT CK_WmsStock_Quantity CHECK (In_Quantity >= 0 AND Out_Quantity >= 0 AND (In_Quantity > 0 OR Out_Quantity > 0)),
        CONSTRAINT FK_WmsStock_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsStock_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsStock_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsStock_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsStock_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsStock_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsStock_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsStock_FromOffices FOREIGN KEY (CompanyId, FromOfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsStock_FromWarehouses FOREIGN KEY (CompanyId, FromOfficeCode, FromWarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsStock_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsStock_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsStock_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    -- Depo bazlı anlık stok (Nebim IX_trStock_WarehouseInventory / LastInventory)
    CREATE INDEX IX_WmsStock_WarehouseInventory ON dbo.WmsStock (CompanyId, WarehouseCode, ItemCode, ColorCode, ItemDim1Code) INCLUDE (In_Quantity, Out_Quantity);
    -- Ürün / varyant hareket geçmişi (Nebim IX_trStock_ItemVariant)
    CREATE INDEX IX_WmsStock_ItemVariant ON dbo.WmsStock (CompanyId, ItemCode, ColorCode, ItemDim1Code, OperationDate, TransTypeCode, IsReturn);
    -- Belgeden harekete ulaşma (Nebim IX_trStock_ApplicationID)
    CREATE INDEX IX_WmsStock_Application ON dbo.WmsStock (ApplicationCode, ApplicationId);
    -- Cari hareketleri (Nebim IX_trStock_CurrAcc)
    CREATE INDEX IX_WmsStock_CurrAcc ON dbo.WmsStock (CompanyId, CurrAccTypeCode, CurrAccCode, OperationDate) WHERE CurrAccCode IS NOT NULL;
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   İÇ SEVK / DAHİLİ STOK BELGELERİ (Nebim trInnerHeader / trInnerLine karşılığı)

   Depoya giriş (sayım fazlası, sair imalat), depodan çıkış (sayım eksiği, hurda, sarf) ve
   depolar arası transfer tek belge tipiyle yönetilir. Belge türü iki kodla belirlenir:
     TransTypeCode    → 1 Giriş, 2 Çıkış, 3 Transfer (Nebim bsTransType; sabit üç değer, CHECK ile kısıtlı)
     InnerProcessCode → işlemin kendisi: WT depolar arası transfer, CI sayım fazlası girişi,
                        CO sayım eksiği çıkışı, SCRAP hurdaya ayrılma ... (Nebim bsInnerProcess)
   İkisi de tablodan yönetilir, koda gömülmez; yeni bir işlem türü satır eklenerek açılır.

   Belge onaylandığında WmsStock'a hareket yazılır: ApplicationCode = 'Inner',
   ApplicationId = InnerHeaderId. Transferde iki hareket oluşur (çıkış deposundan Out_Quantity,
   giriş deposuna In_Quantity). Raf seviyesindeki hareket bu belgede değil, WmsPickingHeaders'ta
   tutulur — bu belge depo seviyesindedir (Nebim ile aynı).
   ═══════════════════════════════════════════════════════════════════════ */

-- İç sevk işlem türleri (Nebim bsInnerProcess); tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsInnerProcess', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInnerProcess
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInnerProcess PRIMARY KEY DEFAULT NEWID(),
        InnerProcessCode            NVARCHAR(10)     NOT NULL,
        TransTypeCode               TINYINT          NOT NULL,
        IsStockAffecting            BIT              NOT NULL DEFAULT 1,  -- 0 = yalnızca evrak, stok hareketi doğurmaz (Nebim SOWOI/SIWOI deseni)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInnerProcess_InnerProcessCode UNIQUE (InnerProcessCode),
        CONSTRAINT CK_WmsInnerProcess_TransType CHECK (TransTypeCode IN (1, 2, 3)),
        CONSTRAINT FK_WmsInnerProcess_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInnerProcess_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsInnerProcessDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInnerProcessDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInnerProcessDesc PRIMARY KEY DEFAULT NEWID(),
        InnerProcessCode            NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        InnerProcessDescription     NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInnerProcessDesc UNIQUE (InnerProcessCode, LangCode),
        CONSTRAINT FK_WmsInnerProcessDesc_InnerProcess FOREIGN KEY (InnerProcessCode) REFERENCES dbo.WmsInnerProcess (InnerProcessCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsInnerProcessDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInnerProcessDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Belge başlığı (Nebim trInnerHeader). ERP'ye özgü alanlar (muhasebeleştirme, gümrük dosyası,
-- masraf merkezi, set/top işlemleri) alınmadı; depo operasyonuna ait olanlar korundu.
IF OBJECT_ID(N'dbo.WmsInnerHeaders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInnerHeaders
    (
        InnerHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInnerHeaders PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        TransTypeCode               TINYINT          NOT NULL,
        InnerProcessCode            NVARCHAR(10)     NOT NULL,
        InnerNumber                 NVARCHAR(50)     NOT NULL,
        IsReturn                    BIT              NOT NULL DEFAULT 0,
        Status                      TINYINT          NOT NULL DEFAULT 0,  -- 0 Taslak, 1 Tamamlandı, 2 Transfer onaylandı, 9 İptal

        -- Belge tarihi
        DocumentDate                DATE             NOT NULL,
        OperationDate               DATE             NOT NULL,
        OperationTime               TIME             NOT NULL DEFAULT '00:00:00',
        Description                 NVARCHAR(500)    NULL,

        -- Çıkış tarafı (girişte malın kaydedildiği depo)
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        WarehouseCode               NVARCHAR(30)     NOT NULL,

        -- Giriş tarafı (yalnızca TransTypeCode = 3 transferde dolu)
        ToOfficeCode                NVARCHAR(30)     NULL,
        ToWarehouseCode             NVARCHAR(30)     NULL,

        -- Cari (tamir/tadilat, numune, konsinye gibi süreçlerde)
        CurrAccTypeCode             TINYINT          NULL,
        CurrAccCode                 NVARCHAR(30)     NULL,

        -- Operasyon durumu
        IsPrinted                   BIT              NOT NULL DEFAULT 0,
        IsLocked                    BIT              NOT NULL DEFAULT 0,
        CompletedDate               DATETIME2        NULL,
        TransferApprovedDate        DATETIME2        NULL,
        TransferApprovedByUserId    UNIQUEIDENTIFIER NULL,

        -- Belgeyi doğuran kayıt (Nebim ApplicationCode + ApplicationID deseni)
        ApplicationCode             NVARCHAR(10)     NULL,                -- Order, Claim, Count, Picking, Manual
        ApplicationId               UNIQUEIDENTIFIER NULL,                -- OrderHeaderId / ClaimId / ShelfCountId / PickingId

        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInnerHeaders_InnerNumber UNIQUE (CompanyId, InnerNumber),
        CONSTRAINT CK_WmsInnerHeaders_Transfer CHECK (TransTypeCode <> 3 OR ToWarehouseCode IS NOT NULL),
        CONSTRAINT CK_WmsInnerHeaders_TransType CHECK (TransTypeCode IN (1, 2, 3)),
        CONSTRAINT FK_WmsInnerHeaders_InnerProcess FOREIGN KEY (InnerProcessCode) REFERENCES dbo.WmsInnerProcess (InnerProcessCode),
        CONSTRAINT FK_WmsInnerHeaders_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsInnerHeaders_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsInnerHeaders_ToOffices FOREIGN KEY (CompanyId, ToOfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsInnerHeaders_ToWarehouses FOREIGN KEY (CompanyId, ToOfficeCode, ToWarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsInnerHeaders_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsInnerHeaders_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsInnerHeaders_TransferApprovedByUser FOREIGN KEY (TransferApprovedByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInnerHeaders_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInnerHeaders_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    -- Depo bazlı belge listesi
    CREATE INDEX IX_WmsInnerHeaders_Warehouse ON dbo.WmsInnerHeaders (CompanyId, WarehouseCode, OperationDate, Status);
    -- İşlem türüne göre bekleyen belgeler
    CREATE INDEX IX_WmsInnerHeaders_Process ON dbo.WmsInnerHeaders (CompanyId, InnerProcessCode, Status);
    -- Kaynak belgeden iç sevke ulaşma
    CREATE INDEX IX_WmsInnerHeaders_Application ON dbo.WmsInnerHeaders (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
END
GO

-- Belge satırı (Nebim trInnerLine). Depo seviyesindedir; raf bilgisi WmsPickingHeaders'ta tutulur.
IF OBJECT_ID(N'dbo.WmsInnerLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInnerLines
    (
        InnerLineId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInnerLines PRIMARY KEY DEFAULT NEWID(),
        InnerHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsInnerLines_Headers REFERENCES dbo.WmsInnerHeaders (InnerHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,

        -- Ürün / varyant
        ItemTypeCode                TINYINT          NULL,
        ItemCode                    NVARCHAR(100)    NOT NULL,
        ColorCode                   NVARCHAR(30)     NULL,
        ItemDim1Code                NVARCHAR(30)     NULL,
        BatchCode                   NVARCHAR(20)     NULL,
        UsedBarcode                 NVARCHAR(100)    NULL,
        SerialNumber                NVARCHAR(100)    NULL,
        ManufactureDate             DATE             NULL,
        ExpiryDate                  DATE             NULL,

        Quantity                    INT              NOT NULL,

        -- Maliyet (Nebim trInnerLine CostPrice / CostAmount)
        CurrencyCode                NVARCHAR(10)     NULL,
        CostPrice                   DECIMAL(18,4)    NOT NULL DEFAULT 0,
        CostAmount                  DECIMAL(18,4)    NOT NULL DEFAULT 0,
        LineDescription             NVARCHAR(MAX)    NULL,

        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsInnerLines_Quantity CHECK (Quantity > 0),
        CONSTRAINT FK_WmsInnerLines_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode),
        CONSTRAINT FK_WmsInnerLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsInnerLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsInnerLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsInnerLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsInnerLines_Currency FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsInnerLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsInnerLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInnerLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsInnerLines_SortOrder ON dbo.WmsInnerLines (InnerHeaderId, SortOrder);
    CREATE INDEX IX_WmsInnerLines_ItemVariant ON dbo.WmsInnerLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   SİPARİŞLER
   ═══════════════════════════════════════════════════════════════════════ */

-- [EK] Sağlayıcı durumu → WMS durumu çevirisi (koda gömülmez, admin panelinden yönetilir).
IF OBJECT_ID(N'dbo.WmsOrderStatusMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderStatusMappings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderStatusMappings PRIMARY KEY DEFAULT NEWID(),
        SourceProvider      NVARCHAR(50)     NOT NULL,
        SourceStatus        NVARCHAR(100)    NOT NULL,
        Status              TINYINT          NOT NULL,  -- Orders.Status değerleri
        IsPickable          BIT              NOT NULL DEFAULT 0,  -- bu durumdaki sipariş toplama emrine alınabilir mi
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderStatusMappings UNIQUE (SourceProvider, SourceStatus),
        CONSTRAINT FK_WmsOrderStatusMappings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderStatusMappings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/*
    Sipariş başlığı (Nebim trOrderHeader karşılığı). Bir satır = sağlayıcıdaki bir gönderilecek paket.
    Trendyol'da bir sipariş numarası birden fazla pakete (shipmentPackageId) bölünebildiği için
    tekillik SourceOrderKey üzerinden sağlanır: paket kimliği varsa o, yoksa sipariş numarası/ID.
    Tutarlar başlıkta tutulmaz (Nebim gibi); satır bazında WmsOrderLineCurrencies'te tutulur.
    Kargo ücreti, hizmet tipindeki (ItemTypeCode = 4) bir ürünle ayrı satır olarak yazılır.
*/
IF OBJECT_ID(N'dbo.WmsOrders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrders
    (
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrders PRIMARY KEY DEFAULT NEWID(),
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
        ShippingPostalAddressId     UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsOrders_ShippingPostalAddress REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
        BillingPostalAddressId      UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsOrders_BillingPostalAddress REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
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
        PaymentMethodCode           NVARCHAR(20)     NULL,       -- WmsPaymentMethodMappings ile çevrilen Nebim kodu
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

        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrders_OrderNumber UNIQUE (CompanyId, OrderNumber),
        CONSTRAINT UQ_WmsOrders_Source UNIQUE (CompanyId, SourceProvider, SourceOrderKey),
        CONSTRAINT FK_WmsOrders_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsOrders_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsOrders_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsOrders_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrders_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrders_PaymentMethod FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.WmsPaymentMethod (PaymentMethodCode),
        CONSTRAINT FK_WmsOrders_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WmsShipmentMethod (ShipmentMethodCode),
        CONSTRAINT FK_WmsOrders_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrders_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrders_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsOrders_DocumentNumber ON dbo.WmsOrders (CompanyId, DocumentNumber);
    CREATE INDEX IX_WmsOrders_Status ON dbo.WmsOrders (CompanyId, WarehouseCode, Status, AgreedDeliveryDate);
    CREATE INDEX IX_WmsOrders_OrderDate ON dbo.WmsOrders (CompanyId, OrderDate);
END
GO

/*
    Siparişin adres kopyası (Nebim tpOrderPostalAddress): sipariş anındaki teslimat ve fatura adresi.
    Müşteri adresi sonradan değişse de sipariş bu kopyayla basılır / kargolanır / faturalanır.
*/
IF OBJECT_ID(N'dbo.WmsOrderPostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderPostalAddresses
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderPostalAddresses PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsOrderPostalAddresses_Orders REFERENCES dbo.WmsOrders (OrderHeaderId) ON DELETE CASCADE,
        AddressTypeCode             TINYINT          NOT NULL,            -- 1 Teslimat, 2 Fatura
        FirstName                   NVARCHAR(60)     NULL,
        LastName                    NVARCHAR(60)     NULL,
        FirstLastName               AS (LTRIM(RTRIM(ISNULL(FirstName, N'') + N' ' + ISNULL(LastName, N'')))) PERSISTED,
        CompanyName                 NVARCHAR(200)    NULL,
        Phone                       NVARCHAR(50)     NULL,
        Address                     NVARCHAR(1000)   NOT NULL,
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        QuarterName                 NVARCHAR(200)    NULL,
        CityName                    NVARCHAR(100)    NULL,   -- sağlayıcıdan gelen ham metin; eşleşme kurulamazsa CityId boş kalır
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOffice                   NVARCHAR(100)    NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderPostalAddresses UNIQUE (OrderHeaderId, AddressTypeCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderPostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderPostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode)
    );
END
GO

/*
    Siparişin kargo gönderileri. Kargo firması/takip no değişebildiği veya yeniden gönderim yapılabildiği için
    bir siparişte birden fazla satır olabilir; geçerli gönderi IsCurrent = 1 olan tek satırdır.
*/
IF OBJECT_ID(N'dbo.WmsOrderCargos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderCargos
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderCargos PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsOrderCargos_Orders REFERENCES dbo.WmsOrders (OrderHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CargoProviderName           NVARCHAR(100)    NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NULL,       -- CargoProviderName'in WmsDeliveryCompanyMappings ile çevrilmiş kodu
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
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsOrderCargos_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsOrderCargos_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderCargos_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderCargos_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsOrderCargos_Current ON dbo.WmsOrderCargos (OrderHeaderId) WHERE IsCurrent = 1;
    CREATE INDEX IX_WmsOrderCargos_Tracking ON dbo.WmsOrderCargos (CompanyId, CargoTrackingNumber) WHERE CargoTrackingNumber IS NOT NULL;
END
GO

-- Sipariş satırı (Nebim trOrderLine karşılığı). Tutarlar WmsOrderLineCurrencies'te.
IF OBJECT_ID(N'dbo.WmsOrderLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderLines
    (
        OrderLineId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderLines PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsOrderLines_Orders REFERENCES dbo.WmsOrders (OrderHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SortOrder                   INT              NOT NULL,
        ExternalLineId              NVARCHAR(100)    NULL,

        -- Ürün (barkodla WmsItemBarcodes'a eşlenir; eşleşmezse ItemCode boş kalır)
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
        Quantity                    INT              NOT NULL,
        CancelQuantity              INT              NOT NULL DEFAULT 0,
        PickedQuantity              INT              NOT NULL DEFAULT 0,
        ReturnedQuantity            INT              NOT NULL DEFAULT 0,
        CancelDate                  DATETIME2        NULL,
        CancelledByUserId           UNIQUEIDENTIFIER NULL,
        CancelReason                NVARCHAR(500)    NULL,

        -- Fiyat / vergi
        VatRate                     DECIMAL(5,2)     NOT NULL DEFAULT 0,
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        Price                       MONEY            NOT NULL DEFAULT 0,   -- birim fiyat (PriceCurrencyCode cinsinden)
        CommissionRate              DECIMAL(9,4)     NULL,

        -- Durum
        SourceStatus                NVARCHAR(100)    NULL,
        Status                      TINYINT          NOT NULL DEFAULT 0,  -- Orders.Status ile aynı değerler

        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderLines_SortOrder UNIQUE (OrderHeaderId, SortOrder),
        CONSTRAINT FK_WmsOrderLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsOrderLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsOrderLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsOrderLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrderLines_PriceCurrencyCode FOREIGN KEY (PriceCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrderLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderLines_CancelledByUser FOREIGN KEY (CancelledByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsOrderLines_External ON dbo.WmsOrderLines (OrderHeaderId, ExternalLineId);
    CREATE INDEX IX_WmsOrderLines_Item ON dbo.WmsOrderLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
    CREATE INDEX IX_WmsOrderLines_UsedBarcode ON dbo.WmsOrderLines (CompanyId, UsedBarcode);
END
GO

/*
    Satır tutarları, para birimi bazında (Nebim trOrderLineCurrency karşılığı).
    Her satır için en az yerel para birimi (LocalCurrencyCode) satırı yazılır; belge dövizliyse Doc_CurrencyCode satırı da eklenir.
    VI = KDV dahil. İndirim yuvaları (Nebim'in 1-5'li yuvaları yerine tek seviye):
        LDiscount  = satır indirimi (satıcı + platform toplamı)
        TDiscount  = sipariş geneli indiriminden bu satıra düşen pay
    Sağlayıcı bazında kırılım gerekirse ham değerler WmsOrders.RawPayload'da durur.
*/
IF OBJECT_ID(N'dbo.WmsOrderLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderLineCurrencies
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        OrderLineId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsOrderLineCurrencies_OrderLines REFERENCES dbo.WmsOrderLines (OrderLineId) ON DELETE CASCADE,
        CurrencyCode                NVARCHAR(10)     NOT NULL,
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode        NVARCHAR(10)     NOT NULL,
        PriceVI                     MONEY            NOT NULL DEFAULT 0,
        AmountVI                    MONEY            NOT NULL DEFAULT 0,
        Price                       MONEY            NOT NULL DEFAULT 0,
        Amount                      MONEY            NOT NULL DEFAULT 0,
        LDiscount                   MONEY            NOT NULL DEFAULT 0,   -- satır indirimi (KDV hariç)
        LDiscountVI                 MONEY            NOT NULL DEFAULT 0,   -- satır indirimi (KDV dahil)
        TDiscount                   MONEY            NOT NULL DEFAULT 0,   -- belge indiriminden satıra düşen pay (KDV hariç)
        TDiscountVI                 MONEY            NOT NULL DEFAULT 0,   -- belge indiriminden satıra düşen pay (KDV dahil)
        TaxBase                     MONEY            NOT NULL DEFAULT 0,   -- KDV matrahı
        Pct                         MONEY            NOT NULL DEFAULT 0,   -- ÖTV
        Vat                         MONEY            NOT NULL DEFAULT 0,
        VatDeduction                MONEY            NOT NULL DEFAULT 0,   -- KDV tevkifatı
        NetAmount                   MONEY            NOT NULL DEFAULT 0,   -- ödenecek tutar (KDV dahil, indirimler düşülmüş)
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderLineCurrencies UNIQUE (OrderLineId, CurrencyCode),
        CONSTRAINT FK_WmsOrderLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrderLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrderLineCurrencies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderLineCurrencies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   İADELER
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsClaims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsClaims
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsClaims PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        OfficeCode              NVARCHAR(30)     NULL,
        WarehouseCode           NVARCHAR(30)     NULL,
        OrderHeaderId           UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsClaims_Orders REFERENCES dbo.WmsOrders (OrderHeaderId),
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
        DeliveryCompanyCode     NVARCHAR(10)     NULL,       -- CargoProviderName'in WmsDeliveryCompanyMappings ile çevrilmiş kodu
        CargoTrackingNumber     NVARCHAR(100)    NULL,
        CargoTrackingLink       NVARCHAR(1000)   NULL,
        CargoSenderNumber       NVARCHAR(100)    NULL,
        ReceivedDate            DATETIME2        NULL,
        ReceivedByUserId        UNIQUEIDENTIFIER NULL,
        Note                    NVARCHAR(2000)   NULL,
        RawPayload              NVARCHAR(MAX)    NULL,
        LastSyncedDate          DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsClaims_Source UNIQUE (CompanyId, SourceProvider, ExternalClaimId),
        CONSTRAINT FK_WmsClaims_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsClaims_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsClaims_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsClaims_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsClaims_ReceivedByUser FOREIGN KEY (ReceivedByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaims_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaims_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsClaims_Status ON dbo.WmsClaims (CompanyId, Status, ClaimDate);
    CREATE INDEX IX_WmsClaims_CargoTracking ON dbo.WmsClaims (CargoTrackingNumber) WHERE CargoTrackingNumber IS NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.WmsClaimLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsClaimLines
    (
        ClaimLineId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsClaimLines PRIMARY KEY DEFAULT NEWID(),
        ClaimId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsClaimLines_Claims REFERENCES dbo.WmsClaims (Id) ON DELETE CASCADE,
        OrderLineId             UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsClaimLines_OrderLines REFERENCES dbo.WmsOrderLines (OrderLineId),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ExternalClaimLineId     NVARCHAR(100)    NOT NULL,  -- Trendyol claimLineItemId (onay çağrısında kullanılır)

        Barcode                 NVARCHAR(100)    NULL,
        ItemCode                NVARCHAR(100)    NULL,
        ColorCode               NVARCHAR(30)     NULL,
        ItemDim1Code            NVARCHAR(30)     NULL,
        StockCode               NVARCHAR(100)    NULL,
        ProductName             NVARCHAR(500)    NULL,

        Quantity                INT              NOT NULL DEFAULT 1,
        AcceptedQuantity        INT              NOT NULL DEFAULT 0,
        RejectedQuantity        INT              NOT NULL DEFAULT 0,
        UnitPrice               DECIMAL(18,4)    NULL,

        ReasonCode              NVARCHAR(100)    NULL,
        ReasonDescription       NVARCHAR(500)    NULL,
        CustomerNote            NVARCHAR(2000)   NULL,
        SourceStatus            NVARCHAR(100)    NULL,
        Status                  TINYINT          NOT NULL DEFAULT 0,  -- Claims.Status ile aynı değerler
        InspectionResult        TINYINT          NULL,                -- 1 Satılabilir, 2 Hasarlı, 3 Eksik/Yanlış ürün
        InspectionNote          NVARCHAR(1000)   NULL,
        PutAwayOfficeCode       NVARCHAR(30)     NULL,
        PutAwayWarehouseCode    NVARCHAR(30)     NULL,                -- iade ürünün yerleştirildiği raf
        PutAwayShelfCode        NVARCHAR(50)     NULL,

        CreatedUserId           UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsClaimLines_External UNIQUE (ClaimId, ExternalClaimLineId),
        CONSTRAINT FK_WmsClaimLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsClaimLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsClaimLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsClaimLines_Shelves FOREIGN KEY (CompanyId, PutAwayWarehouseCode, PutAwayShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsClaimLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsClaimLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaimLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaimLines_PutAwayWarehouses FOREIGN KEY (CompanyId, PutAwayOfficeCode, PutAwayWarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   EMİRLER (toplama / yerleştirme / transfer)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsPickingTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPickingTypes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPickingTypes PRIMARY KEY DEFAULT NEWID(),
        PickingTypeCode             NVARCHAR(30)     NOT NULL,
        PickingTypeDescription      NVARCHAR(200)    NOT NULL,
        Direction                   TINYINT          NOT NULL,  -- 1 Giriş (rafa), 2 Çıkış (raftan), 3 Transfer (raftan rafa)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPickingTypes_Code UNIQUE (PickingTypeCode),
        CONSTRAINT FK_WmsPickingTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickingTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Sepetler (toplama arabası / kasa). Barkodu okutularak emre bağlanır.
IF OBJECT_ID(N'dbo.WmsPickingBaskets', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPickingBaskets
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPickingBaskets PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        BasketCode          NVARCHAR(50)     NOT NULL,
        BasketDescription   NVARCHAR(200)    NULL,
        BasketBarcode       NVARCHAR(100)    NOT NULL,
        Capacity            INT              NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Boş, 1 Kullanımda, 2 Bakımda
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPickingBaskets_BasketCode UNIQUE (CompanyId, BasketCode),
        CONSTRAINT UQ_WmsPickingBaskets_BasketBarcode UNIQUE (CompanyId, BasketBarcode),
        CONSTRAINT FK_WmsPickingBaskets_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsPickingBaskets_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsPickingBaskets_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickingBaskets_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Emir başlığı: tek veya çoklu (batch) siparişin toplanması, mal kabul yerleştirmesi, raf transferi ...
IF OBJECT_ID(N'dbo.WmsPickings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPickings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPickings PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        PickingTypeCode     NVARCHAR(30)     NOT NULL,
        PickingNumber       NVARCHAR(50)     NOT NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Oluşturuldu, 1 Atandı, 2 Başladı, 3 Tamamlandı, 4 Kısmi tamamlandı, 9 İptal
        Priority            INT              NOT NULL DEFAULT 0,
        AssignedUserId      UNIQUEIDENTIFIER NULL,
        StartedDate         DATETIME2        NULL,
        CompletedDate       DATETIME2        NULL,
        Description         NVARCHAR(500)    NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPickings_PickingNumber UNIQUE (CompanyId, PickingNumber),
        CONSTRAINT FK_WmsPickings_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsPickings_Types FOREIGN KEY (PickingTypeCode) REFERENCES dbo.WmsPickingTypes (PickingTypeCode),
        CONSTRAINT FK_WmsPickings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsPickings_AssignedUser FOREIGN KEY (AssignedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsPickings_Status ON dbo.WmsPickings (CompanyId, WarehouseCode, Status);
END
GO

-- [EK] Emrin planlanan kalemleri: hangi sipariş satırından ne kadar, hangi raftan toplanacak.
IF OBJECT_ID(N'dbo.WmsPickingLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPickingLines
    (
        PickingLineId       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPickingLines PRIMARY KEY DEFAULT NEWID(),
        PickingId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsPickingLines_Pickings REFERENCES dbo.WmsPickings (Id) ON DELETE CASCADE,
        OrderHeaderId       UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsPickingLines_Orders REFERENCES dbo.WmsOrders (OrderHeaderId),
        OrderLineId         UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsPickingLines_OrderLines REFERENCES dbo.WmsOrderLines (OrderLineId),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        SuggestedShelfCode  NVARCHAR(50)     NULL,
        BasketCode          NVARCHAR(50)     NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        RequestedQuantity   INT              NOT NULL,
        PickedQuantity      INT              NOT NULL DEFAULT 0,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Bekliyor, 1 Kısmi, 2 Tamam, 3 Bulunamadı
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsPickingLines_Shelves FOREIGN KEY (CompanyId, WarehouseCode, SuggestedShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsPickingLines_Baskets FOREIGN KEY (CompanyId, BasketCode) REFERENCES dbo.WmsPickingBaskets (CompanyId, BasketCode),
        CONSTRAINT FK_WmsPickingLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsPickingLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsPickingLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsPickingLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsPickingLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsPickingLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickingLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickingLines_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode)
    );
    CREATE INDEX IX_WmsPickingLines_Picking ON dbo.WmsPickingLines (PickingId, Status);
    CREATE INDEX IX_WmsPickingLines_OrderLine ON dbo.WmsPickingLines (OrderLineId);
END
GO

/*
    Raf Hareket Tablosu: gerçekleşen her stok hareketi (okutma) bir satırdır ve WmsShelfStock'u günceller.
    Toplama, yerleştirme, transfer, iade kabul ve sayım düzeltmesi hepsi buraya yazılır (tek stok defteri).
    Not: İçerik satır bazlı olduğundan "ShelfMovements" adı daha açıklayıcı olabilir.
*/
IF OBJECT_ID(N'dbo.WmsPickingHeaders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPickingHeaders
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPickingHeaders PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        PickingId           UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsPickingHeaders_Pickings REFERENCES dbo.WmsPickings (Id),
        PickingLineId       UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsPickingHeaders_PickingLines REFERENCES dbo.WmsPickingLines (PickingLineId),
        MovementType        TINYINT          NOT NULL,  -- 1 Giriş, 2 Çıkış, 3 Transfer, 4 Sayım düzeltme (+/-)
        FromShelfCode       NVARCHAR(50)     NULL,
        ToShelfCode         NVARCHAR(50)     NULL,
        BasketCode          NVARCHAR(50)     NULL,
        Barcode             NVARCHAR(100)    NULL,      -- okutulan barkod
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        Quantity            INT              NOT NULL,
        ReferenceType       TINYINT          NULL,      -- 1 Sipariş, 2 İade, 3 Sayım, 4 Manuel
        ReferenceId         UNIQUEIDENTIFIER NULL,      -- OrderHeaderId / ClaimId / ShelfCountId
        UserId              UNIQUEIDENTIFIER NULL,
        MovementDate        DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        Note                NVARCHAR(500)    NULL,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsPickingHeaders_Shelf CHECK (FromShelfCode IS NOT NULL OR ToShelfCode IS NOT NULL),
        CONSTRAINT FK_WmsPickingHeaders_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsPickingHeaders_FromShelf FOREIGN KEY (CompanyId, WarehouseCode, FromShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsPickingHeaders_ToShelf FOREIGN KEY (CompanyId, WarehouseCode, ToShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsPickingHeaders_Baskets FOREIGN KEY (CompanyId, BasketCode) REFERENCES dbo.WmsPickingBaskets (CompanyId, BasketCode),
        CONSTRAINT FK_WmsPickingHeaders_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsPickingHeaders_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsPickingHeaders_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsPickingHeaders_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsPickingHeaders_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsPickingHeaders_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickingHeaders_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickingHeaders_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsPickingHeaders_Picking ON dbo.WmsPickingHeaders (PickingId);
    CREATE INDEX IX_WmsPickingHeaders_Item ON dbo.WmsPickingHeaders (CompanyId, ItemCode, ColorCode, ItemDim1Code, MovementDate);
    CREATE INDEX IX_WmsPickingHeaders_Reference ON dbo.WmsPickingHeaders (ReferenceType, ReferenceId);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   FATURALAR (Nebim trInvoiceHeader / trInvoiceLine / trInvoiceLineCurrency karşılığı)
   Tutarlar başlıkta tutulmaz; satır bazında WmsInvoiceLineCurrencies'te tutulur (siparişle aynı desen).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsInvoices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInvoices
    (
        InvoiceHeaderId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInvoices PRIMARY KEY DEFAULT NEWID(),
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
        ShippingPostalAddressId     UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsInvoices_ShippingPostalAddress REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),
        BillingPostalAddressId      UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsInvoices_BillingPostalAddress REFERENCES dbo.WmsCustomerAddresses (PostalAddressId),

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

        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsInvoices_TransType CHECK (TransTypeCode IN (1, 2)),
        CONSTRAINT UQ_WmsInvoices_InvoiceNumber UNIQUE (CompanyId, InvoiceNumber),
        CONSTRAINT FK_WmsInvoices_Customers FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCustomers (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsInvoices_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WmsShipmentMethod (ShipmentMethodCode),
        CONSTRAINT FK_WmsInvoices_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsInvoices_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsInvoices_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsInvoices_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsInvoices_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsInvoices_PaymentMethod FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.WmsPaymentMethod (PaymentMethodCode),
        CONSTRAINT FK_WmsInvoices_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsInvoices_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInvoices_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsInvoices_CurrAcc ON dbo.WmsInvoices (CompanyId, CurrAccTypeCode, CurrAccCode, InvoiceDate);
    CREATE INDEX IX_WmsInvoices_InvoiceDate ON dbo.WmsInvoices (CompanyId, InvoiceDate);
    CREATE INDEX IX_WmsInvoices_Application ON dbo.WmsInvoices (ApplicationCode, ApplicationId);
    CREATE INDEX IX_WmsInvoices_EInvoiceNumber ON dbo.WmsInvoices (CompanyId, EInvoiceNumber) WHERE EInvoiceNumber IS NOT NULL;
END
GO

-- Faturanın adres kopyası (Nebim tpInvoicePostalAddress): fatura anındaki fatura adresi.
IF OBJECT_ID(N'dbo.WmsInvoicePostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInvoicePostalAddresses
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInvoicePostalAddresses PRIMARY KEY DEFAULT NEWID(),
        InvoiceHeaderId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsInvoicePostalAddresses_Invoices REFERENCES dbo.WmsInvoices (InvoiceHeaderId) ON DELETE CASCADE,
        FirstName                   NVARCHAR(60)     NULL,
        LastName                    NVARCHAR(60)     NULL,
        FirstLastName               AS (LTRIM(RTRIM(ISNULL(FirstName, N'') + N' ' + ISNULL(LastName, N'')))) PERSISTED,
        CompanyName                 NVARCHAR(200)    NULL,
        Address                     NVARCHAR(1000)   NOT NULL,
        CountryCode                 NVARCHAR(10)     NULL,
        StateCode                   NVARCHAR(10)     NULL,
        CityCode                    NVARCHAR(10)     NULL,
        DistrictCode                NVARCHAR(30)     NULL,
        QuarterName                 NVARCHAR(200)    NULL,
        CityName                    NVARCHAR(100)    NULL,   -- sağlayıcıdan gelen ham metin; eşleşme kurulamazsa CityId boş kalır
        DistrictName                NVARCHAR(100)    NULL,
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOffice                   NVARCHAR(100)    NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInvoicePostalAddresses_InvoiceHeaderId UNIQUE (InvoiceHeaderId),
        CONSTRAINT FK_WmsInvoicePostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInvoicePostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInvoicePostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsInvoicePostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsInvoicePostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsInvoicePostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode)
    );
END
GO

-- Fatura satırı (Nebim trInvoiceLine). Siparişten kesilen satır OrderLineId, toplamadan gelen satır PickingLineId taşır.
IF OBJECT_ID(N'dbo.WmsInvoiceLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInvoiceLines
    (
        InvoiceLineId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInvoiceLines PRIMARY KEY DEFAULT NEWID(),
        InvoiceHeaderId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsInvoiceLines_Invoices REFERENCES dbo.WmsInvoices (InvoiceHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SortOrder                   INT              NOT NULL,

        -- Ürün
        ItemCode                    NVARCHAR(100)    NOT NULL,
        ColorCode                   NVARCHAR(30)     NULL,
        ItemDim1Code                NVARCHAR(30)     NULL,
        BatchCode                   NVARCHAR(20)     NULL,
        UsedBarcode                 NVARCHAR(100)    NULL,
        LineDescription             NVARCHAR(MAX)    NULL,
        Quantity                    INT              NOT NULL,
        ReturnReasonCode            NVARCHAR(10)     NULL,                -- iade faturasında iade nedeni

        -- Fiyat / vergi
        VatRate                     DECIMAL(5,2)     NOT NULL DEFAULT 0,
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        PriceExchangeRate           DECIMAL(18,6)    NOT NULL DEFAULT 1,
        Price                       MONEY            NOT NULL DEFAULT 0,   -- birim fiyat (PriceCurrencyCode cinsinden)

        -- Kaynak satırlar
        OrderLineId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsInvoiceLines_OrderLines REFERENCES dbo.WmsOrderLines (OrderLineId),
        PickingLineId               UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsInvoiceLines_PickingLines REFERENCES dbo.WmsPickingLines (PickingLineId),

        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInvoiceLines_SortOrder UNIQUE (InvoiceHeaderId, SortOrder),
        CONSTRAINT FK_WmsInvoiceLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsInvoiceLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsInvoiceLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsInvoiceLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsInvoiceLines_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsInvoiceLines_PriceCurrencyCode FOREIGN KEY (PriceCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsInvoiceLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsInvoiceLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInvoiceLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsInvoiceLines_OrderLine ON dbo.WmsInvoiceLines (OrderLineId) WHERE OrderLineId IS NOT NULL;
    CREATE INDEX IX_WmsInvoiceLines_Item ON dbo.WmsInvoiceLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
END
GO

/*
    Fatura satırı tutarları, para birimi bazında (Nebim trInvoiceLineCurrency).
    İndirim yuvaları WmsOrderLineCurrencies ile aynı anlamdadır:
        LDiscount  = satır indirimi
        TDiscount  = belge geneli indiriminden bu satıra düşen pay
*/
IF OBJECT_ID(N'dbo.WmsInvoiceLineCurrencies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsInvoiceLineCurrencies
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsInvoiceLineCurrencies PRIMARY KEY DEFAULT NEWID(),
        InvoiceLineId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsInvoiceLineCurrencies_InvoiceLines REFERENCES dbo.WmsInvoiceLines (InvoiceLineId) ON DELETE CASCADE,
        CurrencyCode                NVARCHAR(10)     NOT NULL,
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        RelationCurrencyCode        NVARCHAR(10)     NOT NULL,
        PriceVI                     MONEY            NOT NULL DEFAULT 0,
        AmountVI                    MONEY            NOT NULL DEFAULT 0,
        Price                       MONEY            NOT NULL DEFAULT 0,
        Amount                      MONEY            NOT NULL DEFAULT 0,
        LDiscount                   MONEY            NOT NULL DEFAULT 0,   -- satır indirimi (KDV hariç)
        LDiscountVI                 MONEY            NOT NULL DEFAULT 0,   -- satır indirimi (KDV dahil)
        TDiscount                   MONEY            NOT NULL DEFAULT 0,   -- belge indiriminden satıra düşen pay (KDV hariç)
        TDiscountVI                 MONEY            NOT NULL DEFAULT 0,   -- belge indiriminden satıra düşen pay (KDV dahil)
        TaxBase                     MONEY            NOT NULL DEFAULT 0,   -- KDV matrahı
        Pct                         MONEY            NOT NULL DEFAULT 0,   -- ÖTV
        Vat                         MONEY            NOT NULL DEFAULT 0,
        VatDeduction                MONEY            NOT NULL DEFAULT 0,   -- KDV tevkifatı
        StoppageAmount              MONEY            NOT NULL DEFAULT 0,   -- stopaj
        NetAmount                   MONEY            NOT NULL DEFAULT 0,   -- ödenecek tutar
        CreatedUserId               UNIQUEIDENTIFIER NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInvoiceLineCurrencies UNIQUE (InvoiceLineId, CurrencyCode),
        CONSTRAINT FK_WmsInvoiceLineCurrencies_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsInvoiceLineCurrencies_RelationCurrencyCode FOREIGN KEY (RelationCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsInvoiceLineCurrencies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInvoiceLineCurrencies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   BARKOD OLUŞTURMA (etiket basımı)
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsLabels', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsLabels
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsLabels PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsLabels_LabelNumber UNIQUE (CompanyId, LabelNumber),
        CONSTRAINT FK_WmsLabels_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsLabels_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsLabels_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsLabels_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsLabelLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsLabelLines
    (
        LabelLineId         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsLabelLines PRIMARY KEY DEFAULT NEWID(),
        LabelId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsLabelLines_Labels REFERENCES dbo.WmsLabels (Id) ON DELETE CASCADE,
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        Barcode             NVARCHAR(100)    NOT NULL,
        ItemCode            NVARCHAR(100)    NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        OfficeCode          NVARCHAR(30)     NULL,
        WarehouseCode       NVARCHAR(30)     NULL,      -- raf etiketi için
        ShelfCode           NVARCHAR(50)     NULL,
        BasketCode          NVARCHAR(50)     NULL,
        PrintText           NVARCHAR(500)    NULL,      -- etikette görünecek ek metin
        Price               DECIMAL(18,4)    NULL,
        Quantity            INT              NOT NULL DEFAULT 1,  -- basılacak etiket adedi
        PrintedQuantity     INT              NOT NULL DEFAULT 0,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsLabelLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsLabelLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsLabelLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsLabelLines_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsLabelLines_Baskets FOREIGN KEY (CompanyId, BasketCode) REFERENCES dbo.WmsPickingBaskets (CompanyId, BasketCode),
        CONSTRAINT FK_WmsLabelLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsLabelLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsLabelLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsLabelLines_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode)
    );
    CREATE INDEX IX_WmsLabelLines_Label ON dbo.WmsLabelLines (LabelId);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   [EK] ENTEGRASYON (servis / webhook aktarımı)
   ═══════════════════════════════════════════════════════════════════════ */

-- Webhook ve servis yanıtları önce buraya ham olarak yazılır, sonra işlenir.
-- Webhook endpoint'i hızlıca 200 döner; işleme hatası veri kaybettirmez, tekrar denenebilir.
IF OBJECT_ID(N'dbo.WmsIntegrationInbox', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsIntegrationInbox
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsIntegrationInbox PRIMARY KEY DEFAULT NEWID(),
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
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsIntegrationInbox_Hash UNIQUE (CompanyId, SourceProvider, PayloadHash),
        CONSTRAINT FK_WmsIntegrationInbox_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsIntegrationInbox_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsIntegrationInbox_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsIntegrationInbox_Pending ON dbo.WmsIntegrationInbox (Status, ReceivedDate) WHERE Status IN (0, 2);
END
GO

-- Servisle çekmede her mağaza + veri tipi için kaldığı yer (bir sonraki çekme bu tarihten/cursor'dan devam eder).
IF OBJECT_ID(N'dbo.WmsSyncStates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsSyncStates
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsSyncStates PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SourceProvider      NVARCHAR(50)     NOT NULL,
        CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
        EntityType          TINYINT          NOT NULL,  -- WmsIntegrationInbox.EntityType ile aynı
        LastSyncedDate      DATETIME2        NULL,      -- sağlayıcı tarafındaki son değişiklik tarihi
        SyncCursor          NVARCHAR(500)    NULL,      -- nextPageToken / cursor tabanlı sağlayıcılar için
        LastRunDate         DATETIME2        NULL,
        LastRunStatus       TINYINT          NULL,      -- 1 Başarılı, 2 Hata
        LastErrorMessage    NVARCHAR(MAX)    NULL,
        IsEnabled           BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsSyncStates UNIQUE (CompanyExtensionId, EntityType),
        CONSTRAINT FK_WmsSyncStates_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsSyncStates_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsSyncStates_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   BAŞLANGIÇ VERİLERİ
   ═══════════════════════════════════════════════════════════════════════ */

-- Dövizler ve Türkçe açıklamaları Nebim cdCurrency / cdCurrencyDesc ile aynıdır.
MERGE dbo.WmsCurrency AS target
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

MERGE dbo.WmsCurrencyDesc AS target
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
MERGE dbo.WmsPaymentMethod AS target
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

MERGE dbo.WmsPaymentMethodDesc AS target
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
MERGE dbo.WmsShipmentMethod AS target
USING (VALUES (N'1'), (N'2'), (N'3')) AS source (ShipmentMethodCode)
ON target.ShipmentMethodCode = source.ShipmentMethodCode
WHEN NOT MATCHED THEN
    INSERT (Id, ShipmentMethodCode) VALUES (NEWID(), source.ShipmentMethodCode);
GO

MERGE dbo.WmsShipmentMethodDesc AS target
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

MERGE dbo.WmsWarehouseTypes AS target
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

MERGE dbo.WmsCurrAccType AS target
USING (VALUES (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS source (CurrAccTypeCode)
ON target.CurrAccTypeCode = source.CurrAccTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CurrAccTypeCode) VALUES (NEWID(), source.CurrAccTypeCode);
GO

-- Açıklamalar Nebim bsCurrAccTypeDesc ile aynıdır.
MERGE dbo.WmsCurrAccTypeDesc AS target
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

MERGE dbo.WmsCustomerCommunicationTypes AS target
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

MERGE dbo.WmsItemTypes AS target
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

MERGE dbo.WmsItemBarcodeTypes AS target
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

MERGE dbo.WmsPickingTypes AS target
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

MERGE dbo.WmsShelfCountTypes AS target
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
MERGE dbo.WmsOrderStatusMappings AS target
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

-- İç sevk işlem türleri: Nebim bsInnerProcess kodlarının depo operasyonunu ilgilendiren alt kümesi.
-- Yeni tür eklemek için buraya satır eklemek yeterlidir; kodda karşılığı yoktur.
MERGE dbo.WmsInnerProcess AS target
USING (VALUES
    (N'CI',    1, 1),   -- Sayım Fazlası Girişi
    (N'SA',    1, 1),   -- Envanter (Stok) Düzeltme Fişi
    (N'OP',    1, 1),   -- Sair İmalat Girişi
    (N'ITS',   1, 1),   -- Test Numuneleri Girişi
    (N'DI',    1, 0),   -- Evrak Girişi (stok hareketi doğurmaz)
    (N'CO',    2, 1),   -- Sayım Eksiği Çıkışı
    (N'OC',    2, 1),   -- Sair Sarf Çıkışı
    (N'PS',    2, 1),   -- Iskartaya Çıkış
    (N'SCRAP', 2, 1),   -- Hurdaya Ayrılma
    (N'DO',    2, 0),   -- Evrak Çıkışı (stok hareketi doğurmaz)
    (N'WT',    3, 1),   -- Depolar Arası Transfer
    (N'IT',    3, 1),   -- Envanter Transferi
    (N'LINK',  3, 1),   -- Set (Takım) Birleştirme
    (N'ULINK', 3, 1)    -- Set (Takım) Çözme
) AS source (InnerProcessCode, TransTypeCode, IsStockAffecting)
ON target.InnerProcessCode = source.InnerProcessCode
WHEN NOT MATCHED THEN
    INSERT (Id, InnerProcessCode, TransTypeCode, IsStockAffecting)
    VALUES (NEWID(), source.InnerProcessCode, source.TransTypeCode, source.IsStockAffecting);
GO

-- Açıklamalar Nebim bsInnerProcessDesc ile aynıdır.
MERGE dbo.WmsInnerProcessDesc AS target
USING (VALUES
    (N'CI',    N'Sayım Fazlası Girişi'),
    (N'SA',    N'Envanter (Stok) Düzeltme Fişi'),
    (N'OP',    N'Sair İmalat Girişi'),
    (N'ITS',   N'Test Numuneleri Girişi'),
    (N'DI',    N'Evrak Girişi'),
    (N'CO',    N'Sayım Eksiği Çıkışı'),
    (N'OC',    N'Sair Sarf Çıkışı'),
    (N'PS',    N'Iskartaya Çıkış'),
    (N'SCRAP', N'Hurdaya Ayrılma'),
    (N'DO',    N'Evrak Çıkışı'),
    (N'WT',    N'Depolar Arası Transfer'),
    (N'IT',    N'Envanter Transferi'),
    (N'LINK',  N'Set (Takım) Birleştirme'),
    (N'ULINK', N'Set (Takım) Çözme')
) AS source (InnerProcessCode, InnerProcessDescription)
ON target.InnerProcessCode = source.InnerProcessCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, InnerProcessCode, LangCode, InnerProcessDescription)
    VALUES (NEWID(), source.InnerProcessCode, N'TR', source.InnerProcessDescription);
GO

-- Guard açıksa kapat (kurulum iptal edilmişse buraya kadar hiçbir şey çalışmadı).
SET NOEXEC OFF;
GO
