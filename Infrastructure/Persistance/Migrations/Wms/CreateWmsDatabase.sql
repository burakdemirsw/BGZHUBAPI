/*
    ⚠ 2026-12-18'den beri bu script ana veritabanına (BgzHub) basılmaz; başta bunu denetleyen bir koruma vardır.
      WMS verisi şirketin kendi veritabanındadır (CLAUDE.md 5.8). Firma veritabanı şablondan (BgzFirma_Sablon) açılır,
      tablolar orada Wms öneksizdir. Bu dosya üreteçlerin (generate-entities.py, generate-api.py) kaynağı ve LocalDB
      doğrulaması (validate-schema.sh) içindir; aşağıdaki "Ana veritabanının içinde" kararı eskidir.
      Şema değişikliği Migrations/Wms/<tarih>/ altına idempotent script olarak yazılır, buraya da işlenir ve
      tools/company-db/Update-CompanyDatabases.ps1 ile firma veritabanlarına ve şablona basılır. Sipariş Takip & İade
      tablolarının (WmsReturnClaim…, WmsOrderTracking…, WmsBeforeReturn…, WmsAfterReturn…, WmsOrderShipment…)
      değişikliği ise yalnız BgzHub'a basılır.

    WMS şeması (taslak – düzenlemeye açık)

    Tasarım kararları:
    - Ana veritabanının içinde: BgzHub / dbo, tablo adları Wms öneklidir (WmsOrders, WmsShelfCountLines).
      Ayrı DB'den vazgeçildi; Users / Companies / Roles tablolarının WMS sorgularında da kullanılması
      gerekiyor, bu ancak aynı veritabanında gerçek FK ve join ile mümkün.
    - Tüm tablolar BaseEntity kolonlarını taşır: Id (UNIQUEIDENTIFIER; satır tablolarında XxxLineId) ve
      audit kolonları CreatedUserId, CreatedDate, LastUpdatedUserId, UpdatedDate.
      Kullanıcı kolonları dbo.Users (Id)'ye FK verir ve NOT NULL'dur: her satırın sahibi bellidir.
      Servis katmanı oturumdaki UserId'yi açıkça yazar; arka plan işleri (senkron) sistem kullanıcısını kullanır.
      Başlangıç verisi de dbo.Users'taki en eski kullanıcıya (sistem kullanıcısı) yazılır.
    - Tanım tabloları (ofis, depo, raf, ürün, renk, boyut, fiyat listesi, sepet, tipler) Id ile değil
      KOD ile takip edilir: FK'lar (CompanyId, XxxCode) üzerinden kurulur. Id yalnızca teknik PK'dır.
      Belge tabloları (sipariş, iade, emir, sayım, etiket) ve cari, başlık–satır ilişkisini Id ile kurar.
    - Çoklu şirket: kodlar şirket içinde tekildir, bu yüzden kod FK'larının hepsi CompanyId'yi de içerir.
      CompanyId taşıyan her tablo ayrıca dbo.Companies (Id)'ye FK verir; kullanıcı kolonları dbo.Users (Id)'ye,
      adres kolonları WmsCountry / WmsState / WmsCity / WmsDistrict'e kod üzerinden FK verir.
      Silme davranışı NO ACTION: WMS kaydı olan şirket/kullanıcı silinemez.
      Adreste il/ilçe ham metin olarak saklanmaz, adres yalnızca kodu taşır. Eşleşmeyen il aktarım sırasında
      WmsCity'ye açılır; eşleşmeyen ilçe AÇILMAZ, adı adres satırında kalır ve günlüğe uyarı yazılır. Mahalle adreste
      metindir (QuarterName); seçim listesi WmsQuarter'dadır.
      Vergi dairesi de metin değildir; TaxOfficeCode ile WmsTaxOffice'e bağlanır.
    - Varyant: ItemCode + ColorCode (Color) + ItemDim1Code (WmsItemDim1, beden). Renk/boyut kolonları NULL olabilir;
      NULL = varyantsız. SQL Server kompozit FK'yı herhangi bir kolon NULL ise kontrol etmez.
    - Dış kaynaktan (servis/webhook) gelen kayıtlarda:
        ExtensionCode       → dbo.ExtensionDefinitions kodu ('trendyol', 'hepsiburada', 'ikas', 'shopify', ...);
                              WmsOrders bu tabloya FK verir, sağlayıcı adı metin olarak tutulmaz
        SourceProvider      → aynı kod, henüz FK'lanmamış tablolarda (cari, iade, gelen kutusu, eşleme tabloları)
        CompanyExtensionId  → hangi mağaza/hesap entegrasyonundan geldiği
        External*Id         → sağlayıcıdaki kimlik (idempotent upsert anahtarı)
        StatusCode          → WMS iç durumu (WmsOrderStatus); sağlayıcının ham durumu belgede tutulmaz,
                              çevrimi WmsOrderStatusMappings / WmsClaimStatusMappings tablolarındadır
        PayloadHash         → ham JSON'un SHA-256'sı (aynı içerik iki kez işlenmesin diye). Ham JSON
                              veritabanında saklanmaz; gerekirse sağlayıcıdan tekrar çekilir.
    - Tutarlar DECIMAL(18,4), miktarlar INT (adet bazlı). Raf kapasitesi, ağırlık ve desi ondalıklıdır.
    - Başka tabloda takip edilen veri ana tabloda tekrar edilmez: sipariş müşterinin adını/e-postasını,
      ürünün adını/renk adını, kargo firmasının ham adını taşımaz; hepsi kod veya Id ile bağlanır.
    - Ofis ve depo zorunludur (WmsOrders, WmsInvoices, WmsClaims): şirketin ofisi/deposu yoksa belge açılmaz.
    - Script tekrar çalıştırılabilir (IF OBJECT_ID ... IS NULL).

    [EK] ile işaretli tablolar ilk listede yoktu, sipariş aktarımı için önerildi.
    [VARSAYIM] ile işaretli tabloların amacı tahmin edildi, kontrol edilmeli.
*/

USE BgzHub;
GO

-- WMS tabloları dbo.Companies / dbo.Users / dbo.ExtensionDefinitions'a FK verir; bunlar yoksa hiçbir tablo oluşturulmaz.
IF OBJECT_ID(N'dbo.Companies', N'U') IS NULL OR OBJECT_ID(N'dbo.Users', N'U') IS NULL OR OBJECT_ID(N'dbo.ExtensionDefinitions', N'U') IS NULL
BEGIN
    RAISERROR(N'Kurulum iptal edildi: dbo.Companies, dbo.Users veya dbo.ExtensionDefinitions bulunamadı.', 16, 1);
    SET NOEXEC ON;
END
GO

-- Ana veritabanında çalışmaz: firma tablolarını (2026-12-18'de kaldırıldı) yeniden açardı. Rehberi taşıyan veritabanı ana veritabanıdır.
IF DB_NAME() = N'BgzHub' OR OBJECT_ID(N'dbo.CompanyDatabases', N'U') IS NOT NULL
BEGIN
    RAISERROR(N'Kurulum iptal edildi: bu script ana veritabanına basılmaz. Şema değişikliği Migrations/Wms altına yazılır ve tools/company-db/Update-CompanyDatabases.ps1 ile firma veritabanlarına basılır.', 16, 1);
    SET NOEXEC ON;
END
GO

-- Hesaplanan (PERSISTED) kolonlar ve filtreli index'ler bu ayarları ister; sqlcmd varsayılanı OFF'tur.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ═══════════════════════════════════════════════════════════════════════
   DİL (Nebim cdDataLanguage / cdDataLanguageDesc karşılığı)

   Açıklama tablolarının (…Desc) ve carinin dili. Tüm şirketler için ortaktır, CompanyId taşımaz.
   Her LangCode / DataLanguageCode kolonu bu tabloya FK verir; bağlantılar dosyanın sonundadır
   (tablolar kurulup başlangıç dilleri yazıldıktan sonra).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsDataLanguage', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDataLanguage
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDataLanguage PRIMARY KEY DEFAULT NEWID(),
        DataLanguageCode    NVARCHAR(10)     NOT NULL,
        IsRequired          BIT              NOT NULL DEFAULT 0,  -- yeni kodun bu dilde açıklaması zorunlu (Nebim'de Türkçe)
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDataLanguage_DataLanguageCode UNIQUE (DataLanguageCode)
    );
END
GO

-- Dilin adı, her dilde (Türkçe: "İngilizce", İngilizce: "English").
IF OBJECT_ID(N'dbo.WmsDataLanguageDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDataLanguageDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDataLanguageDesc PRIMARY KEY DEFAULT NEWID(),
        DataLanguageCode        NVARCHAR(10)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        DataLanguageDescription NVARCHAR(100)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDataLanguageDesc UNIQUE (DataLanguageCode, LangCode),
        CONSTRAINT FK_WmsDataLanguageDesc_DataLanguage FOREIGN KEY (DataLanguageCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDataLanguageDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   COĞRAFYA (Nebim cdCountry / cdState / cdCity / cdDistrict karşılığı)

   Kodlar ve açıklamalar Nebim'den alınır (SeedWmsGeography.sql). Zincir:
   Ülke → Eyalet/Bölge → İl → İlçe. Tüm şirketler için ortaktır, CompanyId taşımaz.
   Adres tabloları bu tablolara kod üzerinden FK verir; mahalle adreste QuarterName metin
   alanıdır (Nebim'de de öyle). Mahalle / köy listesi WmsQuarter'dadır (SeedWmsQuarters.sql).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsCountry', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCountry
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCountry PRIMARY KEY DEFAULT NEWID(),
        CountryCode                 NVARCHAR(10)   NOT NULL,
        CountryISOCode              NVARCHAR(10)     NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDistrictDesc UNIQUE (DistrictCode, LangCode),
        CONSTRAINT FK_WmsDistrictDesc_WmsDistrict FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDistrictDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsDistrictDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/*
    Türkiye mahalle ve köy listesi. QuarterCode: TR.M<kaynak no> mahalle, TR.K<kaynak no> köy. TownName: mahalle bir
    beldedeyse beldenin adı (aynı ilçedeki aynı adlı mahalleler bununla ayrılır). Veri SeedWmsQuarters.sql ile yüklenir.
*/
IF OBJECT_ID(N'dbo.WmsQuarter', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsQuarter
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsQuarter PRIMARY KEY DEFAULT NEWID(),
        QuarterCode                 NVARCHAR(30)     NOT NULL,
        DistrictCode                NVARCHAR(30)     NOT NULL,
        QuarterName                 NVARCHAR(100)    NOT NULL,
        TownName                    NVARCHAR(100)    NULL,
        PostalCode                  NVARCHAR(10)     NULL,
        IsVillage                   BIT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsQuarter_QuarterCode UNIQUE (QuarterCode),
        CONSTRAINT FK_WmsQuarter_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode),
        CONSTRAINT FK_WmsQuarter_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsQuarter_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsQuarter') AND name = N'IX_WmsQuarter_DistrictCode_QuarterName')
    CREATE INDEX IX_WmsQuarter_DistrictCode_QuarterName
        ON dbo.WmsQuarter (DistrictCode, QuarterName) INCLUDE (TownName, PostalCode, IsVillage, IsActive);
GO

/*
    Vergi daireleri (Nebim cdTaxOffice / cdTaxOfficeDesc). Tüm şirketler için ortaktır, CompanyId taşımaz.
    Cari ve adres tabloları vergi dairesini metin olarak değil TaxOfficeCode ile tutar.
    Başlangıç verisi SeedWmsTaxOffices.sql ile Nebim'den yüklenir; aktarımda eşleşmeyen vergi dairesi
    (ad üzerinden) yeni kodla açılır.
*/
IF OBJECT_ID(N'dbo.WmsTaxOffice', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsTaxOffice
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsTaxOffice PRIMARY KEY DEFAULT NEWID(),
        TaxOfficeCode       NVARCHAR(20)     NOT NULL,
        CityCode            NVARCHAR(10)     NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsTaxOffice_TaxOfficeCode UNIQUE (TaxOfficeCode),
        CONSTRAINT FK_WmsTaxOffice_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsTaxOffice_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsTaxOffice_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsTaxOffice_City ON dbo.WmsTaxOffice (CityCode);
END
GO

IF OBJECT_ID(N'dbo.WmsTaxOfficeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsTaxOfficeDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsTaxOfficeDesc PRIMARY KEY DEFAULT NEWID(),
        TaxOfficeCode       NVARCHAR(20)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        TaxOfficeDescription NVARCHAR(200)   NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsTaxOfficeDesc UNIQUE (TaxOfficeCode, LangCode),
        CONSTRAINT FK_WmsTaxOfficeDesc_TaxOffice FOREIGN KEY (TaxOfficeCode) REFERENCES dbo.WmsTaxOffice (TaxOfficeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsTaxOfficeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsTaxOfficeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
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
        Phone               NVARCHAR(50)     NULL,
        Email               NVARCHAR(200)    NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOffices_OfficeCode UNIQUE (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsOffices_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOffices_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOffices_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ofis adı dillere göre (Nebim cdOfficeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsOfficeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOfficeDesc
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOfficeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        OfficeCode         NVARCHAR(30)     NOT NULL,
        LangCode           NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        OfficeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId      UNIQUEIDENTIFIER NOT NULL,
        CreatedDate        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId  UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOfficeDesc UNIQUE (CompanyId, OfficeCode, LangCode),
        CONSTRAINT FK_WmsOfficeDesc_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOfficeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        StoreCode               NVARCHAR(30)      NULL,     -- deponun bağlı olduğu mağaza (dbo.WmsStores)
        WarehouseTypeCode       TINYINT          NOT NULL DEFAULT 1,
        IsDefault               BIT              NOT NULL DEFAULT 0,  -- sipariş aktarımında depo belirtilmezse kullanılır
        IsActive                BIT              NOT NULL DEFAULT 1,
        UseShelf                BIT              NOT NULL DEFAULT 1,  -- raf takibi var mı
        PermitNegativeStock     BIT              NOT NULL DEFAULT 0,  -- eksi stoğa izin ver
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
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

-- Depo adı dillere göre (Nebim cdWarehouseDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsWarehouseDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsWarehouseDesc
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsWarehouseDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode         NVARCHAR(30)     NOT NULL,
        LangCode              NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        WarehouseDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsWarehouseDesc UNIQUE (CompanyId, WarehouseCode, LangCode),
        CONSTRAINT FK_WmsWarehouseDesc_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, WarehouseCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsWarehouseDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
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
        ZipCode                     NVARCHAR(20)     NULL,
        Phone                       NVARCHAR(50)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        ZipCode                     NVARCHAR(20)     NULL,
        Phone                       NVARCHAR(50)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        MatchKeywords       NVARCHAR(500)    NULL,                -- sağlayıcının ham ödeme yöntemini otomatik eşlerken aranan kelimeler (virgülle)
        IsCashOnDelivery    BIT              NOT NULL DEFAULT 0,  -- yöntemin kendi niteliği; eşleme satırı bunu sağlayıcı bazında ezebilir
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        IsAutoCreated       BIT              NOT NULL DEFAULT 0,  -- aktarım sırasında açıldı; gözden geçirilmeli
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTypes_ItemTypeCode UNIQUE (ItemTypeCode),
        CONSTRAINT FK_WmsItemTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ürün tipi adı dillere göre (Nebim bsItemTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsItemTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTypeDesc
    (
        Id                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTypeDesc PRIMARY KEY DEFAULT NEWID(),
        ItemTypeCode         TINYINT          NOT NULL,
        LangCode             NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId        UNIQUEIDENTIFIER NOT NULL,
        CreatedDate          DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId    UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate          DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTypeDesc UNIQUE (ItemTypeCode, LangCode),
        CONSTRAINT FK_WmsItemTypeDesc_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        UnitOfMeasureCode1  NVARCHAR(10)     NULL,  -- ölçü birimi
        UnitOfMeasureCode2  NVARCHAR(10)     NULL,  -- ikinci birim (koli, düzine)
        UnitConvertRate     DECIMAL(18,6)    NULL,  -- bir ikinci birimde kaç birinci birim var
        ItemTaxGrCode       NVARCHAR(10)     NULL,  -- KDV grubu
        ProductTypeCode     TINYINT          NULL,  -- ürün türü
        ItemDimTypeCode     TINYINT          NULL,  -- varyant yapısı
        ProductHierarchyId  INT              NULL,  -- hiyerarşi dalı
        UsePOS              BIT              NOT NULL DEFAULT 1,  -- kasada satılır
        UseStore            BIT              NOT NULL DEFAULT 1,  -- mağazada kullanılır
        UseInternet         BIT              NOT NULL DEFAULT 1,  -- internette satılır
        UseSerialNumber     BIT              NOT NULL DEFAULT 0,  -- seri numarası takibi
        UseBatch            BIT              NOT NULL DEFAULT 0,  -- parti takibi
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        UseInternet         BIT              NOT NULL DEFAULT 1,  -- internet satışına açık mı
        IsActive            BIT              NOT NULL DEFAULT 1,
        IsSalesOrderClosed  BIT              NOT NULL DEFAULT 0,  -- satış siparişine kapalı
        IsPurchaseOrderClosed BIT              NOT NULL DEFAULT 0,  -- alış siparişine kapalı
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        ItemTypeCode        TINYINT          NULL,  -- özellik hangi ürün tipinin; boşsa hepsinin
        IsRequired          BIT              NOT NULL DEFAULT 0,  -- ürün kartında zorunlu mu
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemNotes UNIQUE (CompanyId, ItemCode, LineNumber),
        CONSTRAINT FK_WmsItemNotes_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemNotes_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemNotes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemNotes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ürün benzerlik tipleri (Benzer Ürün, Alternatif, Kombin ...): şirket tanımlar, benzer ürün bağı bir tipe bağlanır.
IF OBJECT_ID(N'dbo.WmsItemSimilarityType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemSimilarityType
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemSimilarityType PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SimilarityTypeCode          NVARCHAR(30)     NOT NULL,
        SimilarityTypeDescription   NVARCHAR(100)    NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemSimilarityType UNIQUE (CompanyId, SimilarityTypeCode),
        CONSTRAINT FK_WmsItemSimilarityType_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemSimilarityType_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemSimilarityType_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/*
    Benzer ürünler (ara tablo): ürün kodu bazındadır, varyanta inmez. Bağ yönlüdür (ürün → benzer ürün); karşılıklı eklenen bağ iki satır
    yazar. Benzer ürüne FK verilmez: ürün silinince kendi satırları cascade ile gider, başka ürünün listesindeki satırı servis temizler.
*/
IF OBJECT_ID(N'dbo.WmsItemSimilarities', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemSimilarities
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemSimilarities PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        SimilarItemCode     NVARCHAR(100)    NOT NULL,
        SimilarityTypeCode  NVARCHAR(30)     NOT NULL,
        SortOrder           INT              NOT NULL DEFAULT 0,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemSimilarities UNIQUE (CompanyId, ItemCode, SimilarItemCode, SimilarityTypeCode),
        CONSTRAINT CK_WmsItemSimilarities_NotSelf CHECK (ItemCode <> SimilarItemCode),
        CONSTRAINT FK_WmsItemSimilarities_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemSimilarities_SimilarityType FOREIGN KEY (CompanyId, SimilarityTypeCode) REFERENCES dbo.WmsItemSimilarityType (CompanyId, SimilarityTypeCode),
        CONSTRAINT FK_WmsItemSimilarities_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemSimilarities_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemSimilarities_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsItemSimilarities_Similar ON dbo.WmsItemSimilarities (CompanyId, SimilarItemCode);
END
GO

/*
    Tekstil bakım (yıkama talimatı), Nebim'deki gibi: sembol grubu (bsTextileCareSymbolGr) ve sembol (cdTextileCareSymbol) ortak
    tanımdır, kayıtlarını ve resimlerini Migrations/Wms/2026-12-21/3_AddTextileCare.sql yazar (Nebim'den). Hazır talimat
    (cdItemTextileCareTemplate) ve ürünün talimatı (prItemTextileCareSymbol) şirketindir. Ürünün talimatı ürün + renk + ülke + grup
    başına tek semboldür; renk boşsa bütün renklerindir.
*/
IF OBJECT_ID(N'dbo.WmsTextileCareSymbolGr', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsTextileCareSymbolGr
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsTextileCareSymbolGr PRIMARY KEY DEFAULT NEWID(),
        TextileCareSymbolGrCode     TINYINT          NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsTextileCareSymbolGr_TextileCareSymbolGrCode UNIQUE (TextileCareSymbolGrCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsTextileCareSymbolGrDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsTextileCareSymbolGrDesc
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsTextileCareSymbolGrDesc PRIMARY KEY DEFAULT NEWID(),
        TextileCareSymbolGrCode         TINYINT          NOT NULL,
        LangCode                        NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        TextileCareSymbolGrDescription  NVARCHAR(100)    NOT NULL,
        CreatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsTextileCareSymbolGrDesc UNIQUE (TextileCareSymbolGrCode, LangCode),
        CONSTRAINT FK_WmsTextileCareSymbolGrDesc_TextileCareSymbolGr FOREIGN KEY (TextileCareSymbolGrCode) REFERENCES dbo.WmsTextileCareSymbolGr (TextileCareSymbolGrCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsTextileCareSymbolGrDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsTextileCareSymbol', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsTextileCareSymbol
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsTextileCareSymbol PRIMARY KEY DEFAULT NEWID(),
        TextileCareSymbolGrCode     TINYINT          NOT NULL,
        TextileCareSymbolCode       SMALLINT         NOT NULL,
        TextileCareSymbolImage      VARBINARY(MAX)   NULL,  -- etiketteki resim (Nebim'den JPEG)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsTextileCareSymbol UNIQUE (TextileCareSymbolGrCode, TextileCareSymbolCode),
        CONSTRAINT FK_WmsTextileCareSymbol_TextileCareSymbolGr FOREIGN KEY (TextileCareSymbolGrCode) REFERENCES dbo.WmsTextileCareSymbolGr (TextileCareSymbolGrCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsTextileCareSymbolDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsTextileCareSymbolDesc
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsTextileCareSymbolDesc PRIMARY KEY DEFAULT NEWID(),
        TextileCareSymbolGrCode         TINYINT          NOT NULL,
        TextileCareSymbolCode           SMALLINT         NOT NULL,
        LangCode                        NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        TextileCareSymbolDescription    NVARCHAR(100)    NOT NULL,
        CreatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsTextileCareSymbolDesc UNIQUE (TextileCareSymbolGrCode, TextileCareSymbolCode, LangCode),
        CONSTRAINT FK_WmsTextileCareSymbolDesc_TextileCareSymbol FOREIGN KEY (TextileCareSymbolGrCode, TextileCareSymbolCode) REFERENCES dbo.WmsTextileCareSymbol (TextileCareSymbolGrCode, TextileCareSymbolCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsTextileCareSymbolDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemTextileCareTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTextileCareTemplate
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTextileCareTemplate PRIMARY KEY DEFAULT NEWID(),
        CompanyId                       UNIQUEIDENTIFIER NOT NULL,
        ItemTextileCareTemplateCode     NVARCHAR(30)     NOT NULL,
        IsActive                        BIT              NOT NULL DEFAULT 1,
        CreatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTextileCareTemplate UNIQUE (CompanyId, ItemTextileCareTemplateCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemTextileCareTemplateDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTextileCareTemplateDesc
    (
        Id                                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTextileCareTemplateDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                           UNIQUEIDENTIFIER NOT NULL,
        ItemTextileCareTemplateCode         NVARCHAR(30)     NOT NULL,
        LangCode                            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemTextileCareTemplateDescription  NVARCHAR(100)    NOT NULL,
        CreatedUserId                       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTextileCareTemplateDesc UNIQUE (CompanyId, ItemTextileCareTemplateCode, LangCode),
        CONSTRAINT FK_WmsItemTextileCareTemplateDesc_Template FOREIGN KEY (CompanyId, ItemTextileCareTemplateCode) REFERENCES dbo.WmsItemTextileCareTemplate (CompanyId, ItemTextileCareTemplateCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemTextileCareTemplateDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemTextileCareTemplateSymbols', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTextileCareTemplateSymbols
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTextileCareTemplateSymbols PRIMARY KEY DEFAULT NEWID(),
        CompanyId                       UNIQUEIDENTIFIER NOT NULL,
        ItemTextileCareTemplateCode     NVARCHAR(30)     NOT NULL,
        TextileCareSymbolGrCode         TINYINT          NOT NULL,
        TextileCareSymbolCode           SMALLINT         NOT NULL,
        CreatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTextileCareTemplateSymbols UNIQUE (CompanyId, ItemTextileCareTemplateCode, TextileCareSymbolGrCode),
        CONSTRAINT FK_WmsItemTextileCareTemplateSymbols_Template FOREIGN KEY (CompanyId, ItemTextileCareTemplateCode) REFERENCES dbo.WmsItemTextileCareTemplate (CompanyId, ItemTextileCareTemplateCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemTextileCareTemplateSymbols_TextileCareSymbol FOREIGN KEY (TextileCareSymbolGrCode, TextileCareSymbolCode) REFERENCES dbo.WmsTextileCareSymbol (TextileCareSymbolGrCode, TextileCareSymbolCode)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsItemTextileCareSymbols', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTextileCareSymbols
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTextileCareSymbols PRIMARY KEY DEFAULT NEWID(),
        CompanyId                       UNIQUEIDENTIFIER NOT NULL,
        ItemCode                        NVARCHAR(100)    NOT NULL,
        ColorCode                       NVARCHAR(30)     NULL,      -- NULL = bütün renkler
        CountryCode                     NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        TextileCareSymbolGrCode         TINYINT          NOT NULL,
        TextileCareSymbolCode           SMALLINT         NOT NULL,
        CreatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        -- SQL Server UNIQUE kısıtında NULL'lar eşit sayılır: bütün renklerin talimatında da grup başına tek sembol olur.
        CONSTRAINT UQ_WmsItemTextileCareSymbols UNIQUE (CompanyId, ItemCode, ColorCode, CountryCode, TextileCareSymbolGrCode),
        CONSTRAINT FK_WmsItemTextileCareSymbols_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemTextileCareSymbols_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsItemTextileCareSymbols_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsItemTextileCareSymbols_TextileCareSymbol FOREIGN KEY (TextileCareSymbolGrCode, TextileCareSymbolCode) REFERENCES dbo.WmsTextileCareSymbol (TextileCareSymbolGrCode, TextileCareSymbolCode)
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        BarcodeLength               TINYINT          NULL,      -- sabit uzunluklu tiplerde doğrulama için (EAN13 = 13)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemBarcodeTypes_BarcodeTypeCode UNIQUE (BarcodeTypeCode),
        CONSTRAINT FK_WmsItemBarcodeTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemBarcodeTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Barkod tipi adı dillere göre (Nebim cdBarcodeTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsItemBarcodeTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemBarcodeTypeDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemBarcodeTypeDesc PRIMARY KEY DEFAULT NEWID(),
        BarcodeTypeCode         NVARCHAR(20)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BarcodeTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemBarcodeTypeDesc UNIQUE (BarcodeTypeCode, LangCode),
        CONSTRAINT FK_WmsItemBarcodeTypeDesc_ItemBarcodeTypes FOREIGN KEY (BarcodeTypeCode) REFERENCES dbo.WmsItemBarcodeTypes (BarcodeTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemBarcodeTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        UnitOfMeasureCode   NVARCHAR(10)     NULL,  -- barkodun birimi (adet / koli barkodu)
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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

/*
    Ürün görselleri: ürün + renk + beden + parti bazında birden fazla görsel (SortOrder sırasıyla).
    Boş bırakılan boyut "tümü" anlamına gelir: yalnızca renk dolu satır o rengin tüm bedenlerinde,
    hepsi boş satır ürünün genel görselidir. En özel eşleşme kazanır (parti → beden → renk → ürün).
    Renk-beden kombinasyonu varyant olarak açılmamış olabileceği için FK varyanta değil boyut tablolarına verilir.
    Ürün görselinin tek kaynağıdır: varyant ve sipariş satırı görsel taşımaz.
*/
IF OBJECT_ID(N'dbo.WmsItemImages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemImages
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemImages PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ItemCode            NVARCHAR(100)    NOT NULL,
        ColorCode           NVARCHAR(30)     NULL,
        ItemDim1Code        NVARCHAR(30)     NULL,
        BatchCode           NVARCHAR(20)     NULL,
        SortOrder           INT              NOT NULL DEFAULT 1,
        ImageUrl            NVARCHAR(1000)   NOT NULL,
        IsDefault           BIT              NOT NULL DEFAULT 0,  -- listelerde gösterilecek kapak görseli
        IsActive            BIT              NOT NULL DEFAULT 1,
        SourceProvider      NVARCHAR(30)     NULL,  -- siteden aktarılan görselin mağaza kodu (TICIMAX, IKAS ...); boşsa elle eklendi, aktarım dokunmaz
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        -- SQL Server UNIQUE kısıtında NULL'lar eşit sayılır: aynı boyut kombinasyonunda sıra tekildir.
        CONSTRAINT UQ_WmsItemImages UNIQUE (CompanyId, ItemCode, ColorCode, ItemDim1Code, BatchCode, SortOrder),
        CONSTRAINT FK_WmsItemImages_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemImages_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsItemImages_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsItemImages_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsItemImages_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemImages_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemImages_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    -- Kapak görseli boyut kombinasyonu başına tektir.
    CREATE UNIQUE INDEX UX_WmsItemImages_Default ON dbo.WmsItemImages (CompanyId, ItemCode, ColorCode, ItemDim1Code, BatchCode) WHERE IsDefault = 1;
END
GO

-- Fiyat listesi tanımları (Perakende, Pazaryeri, Toptan ...); açıklamalar WmsBasePriceDesc'ta.
IF OBJECT_ID(N'dbo.WmsBasePrice', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBasePrice
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBasePrice PRIMARY KEY DEFAULT NEWID(),
        BasePriceCode           NVARCHAR(30)     NOT NULL,
        CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        IsVatIncluded           BIT              NOT NULL DEFAULT 1,
        IsActive                BIT              NOT NULL DEFAULT 1,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBasePrice_BasePriceCode UNIQUE (BasePriceCode),
        CONSTRAINT FK_WmsBasePrice_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsBasePrice_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsBasePrice_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Fiyat listesi açıklamaları (dil bazlı).
IF OBJECT_ID(N'dbo.WmsBasePriceDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBasePriceDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBasePriceDesc PRIMARY KEY DEFAULT NEWID(),
        BasePriceCode           NVARCHAR(30)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BasePriceDescription    NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBasePriceDesc UNIQUE (BasePriceCode, LangCode),
        CONSTRAINT FK_WmsBasePriceDesc_BasePrice FOREIGN KEY (BasePriceCode) REFERENCES dbo.WmsBasePrice (BasePriceCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsBasePriceDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsBasePriceDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsItemBasePrices_BasePrice FOREIGN KEY (BasePriceCode) REFERENCES dbo.WmsBasePrice (BasePriceCode),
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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

-- Anlık raf stoğu; her hareket (WmsShelfTransactions) sonrası güncellenir.
IF OBJECT_ID(N'dbo.WmsShelfStock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfStock
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfStock PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        StoreCode           NVARCHAR(30)      NULL,     -- rafın bağlı olduğu mağaza (dbo.WmsStores)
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        StoreCode           NVARCHAR(30)      NULL,     -- sayımı yapan mağaza (dbo.WmsStores)
        ToOfficeCode        NVARCHAR(30)     NULL,
        ToWarehouseCode     NVARCHAR(30)     NULL,
        ShelfCountTypeCode  NVARCHAR(30)     NOT NULL,
        CountNumber         NVARCHAR(50)     NOT NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Taslak, 1 Sayılıyor, 2 Tamamlandı, 3 Onaylandı (stok düzeltildi), 9 İptal
        Description         NVARCHAR(500)    NULL,
        StartedDate         DATETIME2        NULL,
        CompletedDate       DATETIME2        NULL,
        ApprovedByUserId    UNIQUEIDENTIFIER NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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

-- Raf fişi (Raf Takip'teki raf işlemi fişi): RAFTAKİP → Raf Takip menüsünün işlemleri (CI, CO, C, CP, CR, ST, OCI, SWT, S, SR;
-- API WmsShelfProcessCatalog). Satır okutulunca raf stoğu stok motoruyla değişir; PostsWarehouseStock açıkken depo stoğu da.
IF OBJECT_ID(N'dbo.WmsShelfProcesses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfProcesses
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfProcesses PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ProcessCode             NVARCHAR(10)     NOT NULL,                 -- CI, CO, C, CP, CR, ST, OCI, SWT, S, SR
        ProcessNumber           NVARCHAR(50)     NOT NULL,                 -- 1-RF-{sıra}
        OfficeCode              NVARCHAR(30)     NOT NULL,
        WarehouseCode           NVARCHAR(30)     NOT NULL,
        ToOfficeCode            NVARCHAR(30)     NULL,                     -- yalnız depolar arası transferde (SWT, S, SR)
        ToWarehouseCode         NVARCHAR(30)     NULL,
        Description             NVARCHAR(500)    NULL,
        InternalDescription     NVARCHAR(500)    NULL,
        PostsWarehouseStock     BIT              NOT NULL DEFAULT 0,       -- Raf Takip'teki "Nebim'e Gönder": depo stoğu da değişir
        IsCompleted             BIT              NOT NULL DEFAULT 0,
        CompletedDate           DATETIME2        NULL,
        CompletedUserId         UNIQUEIDENTIFIER NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsShelfProcesses_ProcessNumber UNIQUE (CompanyId, ProcessNumber),
        CONSTRAINT FK_WmsShelfProcesses_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsShelfProcesses_ToWarehouses FOREIGN KEY (CompanyId, ToOfficeCode, ToWarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT CK_WmsShelfProcesses_ToWarehouse CHECK ((ToOfficeCode IS NULL AND ToWarehouseCode IS NULL) OR (ToOfficeCode IS NOT NULL AND ToWarehouseCode IS NOT NULL))
    );
    CREATE INDEX IX_WmsShelfProcesses_Process ON dbo.WmsShelfProcesses (CompanyId, ProcessCode, CreatedDate);
END
GO

IF OBJECT_ID(N'dbo.WmsShelfProcessLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfProcessLines
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfProcessLines PRIMARY KEY DEFAULT NEWID(),
        ShelfProcessId          UNIQUEIDENTIFIER NOT NULL,
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ShelfCode               NVARCHAR(50)     NULL,                     -- rafsız depodan transferde boş
        ToShelfCode             NVARCHAR(50)     NULL,                     -- yalnız raflar arası transferde (ST)
        ItemCode                NVARCHAR(100)    NOT NULL,
        ColorCode               NVARCHAR(30)     NULL,
        ItemDim1Code            NVARCHAR(30)     NULL,
        Barcode                 NVARCHAR(100)    NULL,
        Quantity                INT              NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsShelfProcessLines_Processes FOREIGN KEY (ShelfProcessId) REFERENCES dbo.WmsShelfProcesses (Id) ON DELETE CASCADE,
        CONSTRAINT FK_WmsShelfProcessLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsShelfProcessLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsShelfProcessLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT CK_WmsShelfProcessLines_Quantity CHECK (Quantity > 0)
    );
    CREATE INDEX IX_WmsShelfProcessLines_Process ON dbo.WmsShelfProcessLines (ShelfProcessId);
END
GO

/*
    Kod üreteçleri. Şirket içinde sıralı kod gereken yerler (cari kodu 1-{CurrAccTypeCode}-{sıra})
    numarayı buradan alır: satır UPDLOCK ile kilitlenip LastNumber bir artırılır, böylece eşzamanlı
    aktarımlar aynı kodu üretemez. SequenceCode serbest metindir ('CurrAcc-3', 'Order' ...).
*/
IF OBJECT_ID(N'dbo.WmsCodeSequences', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCodeSequences
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCodeSequences PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SequenceCode        NVARCHAR(50)     NOT NULL,
        LastNumber          BIGINT           NOT NULL DEFAULT 0,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCodeSequences UNIQUE (CompanyId, SequenceCode),
        CONSTRAINT FK_WmsCodeSequences_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCodeSequences_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCodeSequences_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   CARİ HESAP (Nebim cdCurrAcc yapısı): müşteri, tedarikçi, mağaza... aynı kartta, tipiyle ayrılır
   Cari (CompanyId, CurrAccTypeCode, CurrAccCode) ile takip edilir; tüm bağlantılar bu üçlüyle kurulur.
   ═══════════════════════════════════════════════════════════════════════ */

-- Cari tipleri (Nebim bsCurrAccType); kodlar Nebim ile aynıdır, tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsCurrAccType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccType
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccType PRIMARY KEY DEFAULT NEWID(),
        CurrAccTypeCode             TINYINT          NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccTypeDesc UNIQUE (CurrAccTypeCode, LangCode),
        CONSTRAINT FK_WmsCurrAccTypeDesc_CurrAccType FOREIGN KEY (CurrAccTypeCode) REFERENCES dbo.WmsCurrAccType (CurrAccTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccTypeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccTypeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Cari hesap kartı (Nebim cdCurrAcc). Ünvan / görünen ad cdCurrAccDesc'te tutulur.
IF OBJECT_ID(N'dbo.WmsCurrAcc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAcc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAcc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL DEFAULT 4 CONSTRAINT FK_WmsCurrAcc_CurrAccType REFERENCES dbo.WmsCurrAccType (CurrAccTypeCode),  -- 4 Perakende Müşteri
        CurrAccCode                 NVARCHAR(30)     NOT NULL,   -- 1-{CurrAccTypeCode}-{sıra}; WmsCodeSequences'ten alınır
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        FirstName                   NVARCHAR(60)     NULL,
        LastName                    NVARCHAR(60)     NULL,
        FirstLastName               AS (LTRIM(RTRIM(ISNULL(FirstName, N'') + N' ' + ISNULL(LastName, N'')))) PERSISTED,
        IsIndividualAcc             BIT              NOT NULL DEFAULT 1,  -- 1 Bireysel, 0 Kurumsal
        TaxOfficeCode               NVARCHAR(20)     NULL,                -- WmsTaxOffice kodu
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        IsSubjectToEInvoice         BIT              NOT NULL DEFAULT 0,  -- e-fatura mükellefi mi (değilse e-arşiv)
        DataLanguageCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CurrencyCode                NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        IsSendAdvertSMS             BIT              NOT NULL DEFAULT 0,
        IsSendAdvertMail            BIT              NOT NULL DEFAULT 0,
        SourceProvider              NVARCHAR(50)     NOT NULL,
        ExternalCurrAccId           NVARCHAR(100)    NULL,                -- Trendyol customerId vb.; yoksa e-posta/telefonla eşlenir
        IsActive                    BIT              NOT NULL DEFAULT 1,
        PaymentTerm                 SMALLINT         NULL,  -- varsayılan vade (gün)
        CreditLimit                 MONEY            NULL,  -- kredi limiti; boşsa sınır yok
        BasePriceCode               NVARCHAR(30)     NULL,  -- cariye uygulanan fiyat tipi
        IsSubjectToEShipment        BIT              NOT NULL DEFAULT 0,  -- e-irsaliye mükellefi
        MersisNum                   NVARCHAR(20)     NULL,  -- MERSİS numarası
        IsVIP                       BIT              NOT NULL DEFAULT 0,  -- VIP müşteri
        IBAN                        NVARCHAR(34)     NULL,  -- carinin IBAN'ı (Nebim'de 30; uluslararası en uzun IBAN 34)
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAcc_CurrAccCode UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsCurrAcc_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsCurrAcc_TaxOffice FOREIGN KEY (TaxOfficeCode) REFERENCES dbo.WmsTaxOffice (TaxOfficeCode),
        CONSTRAINT FK_WmsCurrAcc_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsCurrAcc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAcc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAcc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsCurrAcc_External ON dbo.WmsCurrAcc (CompanyId, SourceProvider, ExternalCurrAccId)
        WHERE ExternalCurrAccId IS NOT NULL;
    CREATE INDEX IX_WmsCurrAcc_FirstLastName ON dbo.WmsCurrAcc (CompanyId, FirstLastName);
END
GO

-- Cari açıklaması / ünvanı, dil bazlı (Nebim cdCurrAccDesc).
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccDesc UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode, LangCode),
        CONSTRAINT FK_WmsCurrAccDesc_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Cari özellik tipleri (Nebim cdCurrAccAttributeType); şirkete ve cari tipine özeldir.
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccAttributeTypeDesc UNIQUE (CompanyId, CurrAccTypeCode, AttributeTypeCode, LangCode),
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WmsCurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Cari özellik değerleri kataloğu (Nebim cdCurrAccAttribute): Segment → A, B, C ...
IF OBJECT_ID(N'dbo.WmsCurrAccAttribute', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccAttribute
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccAttribute PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        AttributeCode               NVARCHAR(100)    NOT NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccAttribute UNIQUE (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode),
        CONSTRAINT FK_WmsCurrAccAttribute_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WmsCurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccAttribute_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccAttribute_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccAttribute_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Cari özellik değerinin adı, dil başına (Nebim cdCurrAccAttributeDesc).
IF OBJECT_ID(N'dbo.WmsCurrAccAttributeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccAttributeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccAttributeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        AttributeCode               NVARCHAR(100)    NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        AttributeDescription        NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccAttributeDesc UNIQUE (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode, LangCode),
        CONSTRAINT FK_WmsCurrAccAttributeDesc_Attribute FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode) REFERENCES dbo.WmsCurrAccAttribute (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccAttributeDesc_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccAttributeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccAttributeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Carinin özellik değerleri (Nebim prCurrAccAttribute): her cari + özellik tipi için tek değer.
IF OBJECT_ID(N'dbo.WmsCurrAccAttributes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccAttributes
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccAttributes PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        AttributeTypeCode           NVARCHAR(30)     NOT NULL,
        AttributeCode               NVARCHAR(100)    NULL,      -- WmsCurrAccAttribute kataloğundaki değer; boşsa serbest değer
        AttributeValue              NVARCHAR(500)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccAttributes UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode, AttributeTypeCode),
        CONSTRAINT FK_WmsCurrAccAttributes_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccAttributes_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WmsCurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode),
        CONSTRAINT FK_WmsCurrAccAttributes_Attribute FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode) REFERENCES dbo.WmsCurrAccAttribute (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode),
        CONSTRAINT FK_WmsCurrAccAttributes_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccAttributes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccAttributes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsCurrAccAttributes_Attribute ON dbo.WmsCurrAccAttributes (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode);
END
GO

-- İletişim tipleri tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsCommunicationTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCommunicationTypes
    (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCommunicationTypes PRIMARY KEY DEFAULT NEWID(),
        CommunicationTypeCode           TINYINT          NOT NULL,
        IsActive                        BIT              NOT NULL DEFAULT 1,
        CreatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCommunicationTypes_Code UNIQUE (CommunicationTypeCode),
        CONSTRAINT FK_WmsCommunicationTypes_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCommunicationTypes_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- İletişim tipi adı dillere göre (Nebim cdCommunicationTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsCommunicationTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCommunicationTypeDesc
    (
        Id                            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCommunicationTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CommunicationTypeCode         TINYINT          NOT NULL,
        LangCode                      NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CommunicationTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId                 UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                   DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId             UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                   DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCommunicationTypeDesc UNIQUE (CommunicationTypeCode, LangCode),
        CONSTRAINT FK_WmsCommunicationTypeDesc_CommunicationTypes FOREIGN KEY (CommunicationTypeCode) REFERENCES dbo.WmsCommunicationTypes (CommunicationTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCommunicationTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

-- Cari iletişim bilgileri (Nebim prCurrAccCommunication).
IF OBJECT_ID(N'dbo.WmsCurrAccCommunications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccCommunications
    (
        CommunicationId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccCommunications PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        CommunicationTypeCode       TINYINT          NOT NULL CONSTRAINT FK_WmsCurrAccCommunications_Types REFERENCES dbo.WmsCommunicationTypes (CommunicationTypeCode),
        CommAddress                 NVARCHAR(250)    NOT NULL,            -- e-posta adresi / telefon numarası
        CanSendAdvert               BIT              NOT NULL DEFAULT 0,
        IsConfirmed                 BIT              NOT NULL DEFAULT 0,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsCurrAccCommunications_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccCommunications_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccCommunications_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccCommunications_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsCurrAccCommunications ON dbo.WmsCurrAccCommunications (CompanyId, CurrAccTypeCode, CurrAccCode, CommunicationTypeCode, CommAddress);
    CREATE INDEX IX_WmsCurrAccCommunications_CommAddress ON dbo.WmsCurrAccCommunications (CompanyId, CommAddress);
END
GO

/*
    Cari adresleri (Nebim prCurrAccPostalAddress).
    Adres satırları değiştirilmez: farklı bir adres gelirse AddressHash farklı olur ve yeni satır açılır.
    Böylece siparişin bağlandığı adres geçmişe dönük bozulmaz (snapshot görevi görür).
    Nebim'den farklı olarak alıcı adı/telefonu da tutulur (pazaryerinde alıcı, müşteriden farklı olabilir).
*/
IF OBJECT_ID(N'dbo.WmsCurrAccPostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCurrAccPostalAddresses
    (
        PostalAddressId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCurrAccPostalAddresses PRIMARY KEY DEFAULT NEWID(),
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
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOfficeCode               NVARCHAR(20)     NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        RecipientFirstName          NVARCHAR(60)     NULL,
        RecipientLastName           NVARCHAR(60)     NULL,
        RecipientCompanyName        NVARCHAR(250)    NULL,
        RecipientPhone              NVARCHAR(50)     NULL,
        AddressHash                 CHAR(64)         NOT NULL,            -- SHA-256 (normalize edilmiş adres alanları)
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccPostalAddresses_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode),
        CONSTRAINT FK_WmsCurrAccPostalAddresses_TaxOffice FOREIGN KEY (TaxOfficeCode) REFERENCES dbo.WmsTaxOffice (TaxOfficeCode)
    );
    CREATE UNIQUE INDEX UX_WmsCurrAccPostalAddresses_Hash ON dbo.WmsCurrAccPostalAddresses (CompanyId, CurrAccTypeCode, CurrAccCode, AddressTypeCode, AddressHash);
END
GO

/*
    Carinin varsayılanları (Nebim prCurrAccDefault): her cari için tek satır.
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
        PostalAddressId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_PostalAddress REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
        ShippingAddressId               UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_ShippingAddress REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
        BillingAddressId                UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_BillingAddress REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
        CommunicationId                 UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_Communication REFERENCES dbo.WmsCurrAccCommunications (CommunicationId),
        PersonalMobileId                UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_PersonalMobile REFERENCES dbo.WmsCurrAccCommunications (CommunicationId),
        EArchiveEMailCommunicationId    UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_EArchiveEMail REFERENCES dbo.WmsCurrAccCommunications (CommunicationId),
        EArchiveMobileCommunicationId   UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsCurrAccDefault_EArchiveMobile REFERENCES dbo.WmsCurrAccCommunications (CommunicationId),
        CreatedUserId                   UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId               UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                     DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCurrAccDefault UNIQUE (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsCurrAccDefault_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCurrAccDefault_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCurrAccDefault_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCurrAccDefault_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   MAĞAZALAR (Nebim cdStore karşılığı)

   Mağaza, deponun ve belgelerin bağlandığı satış noktasıdır. Mağazanın cari kartı ayrı bir tablo
   değildir: kart dbo.WmsCurrAcc'ta durur ve buradan (CurrAccTypeCode = 5 Mağaza + CurrAccCode)
   bağlanır — mağaza adı/ünvanı bu tabloda tekrar edilmez.

   Depo ve belgeler (sipariş, fatura, iç sevk, stok, raf stoğu, raf sayımı, toplama emri) mağazaya
   yalnızca StoreCode ile bağlanır; FK'lar bu bölümün sonundaki ALTER TABLE bloğunda kurulur
   (tabloların bir kısmı bu noktadan önce oluşturulmuştur).
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsStores', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsStores
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsStores PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        StoreCode           NVARCHAR(30)     NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        StoreDescription    NVARCHAR(200)    NOT NULL,
        CurrAccTypeCode     TINYINT          NOT NULL DEFAULT 5,   -- mağazanın cari kartı: 5 Mağaza
        CurrAccCode         NVARCHAR(30)     NULL,                 -- dbo.WmsCurrAcc (CurrAccCode)
        Phone               NVARCHAR(50)     NULL,
        Email               NVARCHAR(200)    NULL,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsStores_StoreCode UNIQUE (CompanyId, StoreCode),
        CONSTRAINT FK_WmsStores_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsStores_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsStores_CurrAccType FOREIGN KEY (CurrAccTypeCode) REFERENCES dbo.WmsCurrAccType (CurrAccTypeCode),
        CONSTRAINT FK_WmsStores_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsStores_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsStores_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsStores_OfficeCode ON dbo.WmsStores (CompanyId, OfficeCode);
    CREATE INDEX IX_WmsStores_CurrAcc ON dbo.WmsStores (CompanyId, CurrAccTypeCode, CurrAccCode);
END
GO

-- Mağaza adresleri; depo adresleriyle aynı desendedir (bir mağaza birden fazla adres tipi taşıyabilir).
IF OBJECT_ID(N'dbo.WmsStorePostalAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsStorePostalAddresses
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsStorePostalAddresses PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        StoreCode           NVARCHAR(30)     NOT NULL,
        AddressTypeCode     TINYINT          NOT NULL DEFAULT 1,  -- 1 Yasal adres, 2 Sevkiyat, 3 Fatura
        Address             NVARCHAR(1000)   NOT NULL,
        CountryCode         NVARCHAR(10)     NULL,
        StateCode           NVARCHAR(10)     NULL,
        CityCode            NVARCHAR(10)     NULL,
        DistrictCode        NVARCHAR(30)     NULL,
        QuarterName         NVARCHAR(200)    NULL,
        ZipCode             NVARCHAR(20)     NULL,
        Phone               NVARCHAR(50)     NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsStorePostalAddresses UNIQUE (CompanyId, StoreCode, AddressTypeCode),
        CONSTRAINT FK_WmsStorePostalAddresses_Stores FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsStorePostalAddresses_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsStorePostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsStorePostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsStorePostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsStorePostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsStorePostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsStorePostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode)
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
        CurrAccTypeCode             TINYINT          NULL,                -- kargo firmasının cari kartı (Nebim'de 1 Tedarikçi)
        CurrAccCode                 NVARCHAR(30)     NULL,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDeliveryCompany_DeliveryCompanyCode UNIQUE (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsDeliveryCompany_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        IsAutoCreated               BIT              NOT NULL DEFAULT 0,  -- aktarım sırasında açıldı; gözden geçirilmeli
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
   Depo stoğu = SUM(In_Quantity) - SUM(Out_Quantity). Raf seviyesindeki hareketler WmsShelfTransactions'ta tutulur:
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

        -- Cari kart (sipariş sevkinde müşteri, mal kabulde tedarikçi)
        CurrAccTypeCode             TINYINT          NULL,
        CurrAccCode                 NVARCHAR(30)     NULL,

        -- Lokasyon
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        WarehouseCode               NVARCHAR(30)     NOT NULL,
        StoreCode                   NVARCHAR(30)      NULL,     -- hareketin mağazası (dbo.WmsStores)
        FromOfficeCode              NVARCHAR(30)     NULL,                -- depolar arası transferde çıkış yapılan ofis/depo
        FromWarehouseCode           NVARCHAR(30)     NULL,

        -- Miktar
        In_Quantity                 INT              NOT NULL DEFAULT 0,
        Out_Quantity                INT              NOT NULL DEFAULT 0,

        -- Kaynak belge
        ApplicationCode             NVARCHAR(10)     NOT NULL,            -- Order, Claim, Picking, Count, Manual
        ApplicationId               UNIQUEIDENTIFIER NULL,                -- OrderHeaderId / ClaimId / PickingId / ShelfCountId
        LineDescription             NVARCHAR(MAX)    NULL,

        ItemTypeCode                TINYINT          NULL,  -- ürün tipi
        InnerProcessCode            NVARCHAR(10)     NULL,  -- hareketi iç fiş yazdıysa iç fiş kodu
        FromStoreCode               NVARCHAR(30)     NULL,  -- transferde çıkış mağazası
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsStock_TransType CHECK (TransTypeCode IN (1, 2)),
        CONSTRAINT CK_WmsStock_Quantity CHECK (In_Quantity >= 0 AND Out_Quantity >= 0 AND (In_Quantity > 0 OR Out_Quantity > 0)),
        CONSTRAINT FK_WmsStock_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsStock_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsStock_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsStock_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsStock_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
   giriş deposuna In_Quantity). Raf seviyesindeki hareket bu belgede değil, WmsShelfTransactions'ta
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        StoreCode                   NVARCHAR(30)      NULL,     -- belgeyi açan mağaza (dbo.WmsStores)

        -- Giriş tarafı (yalnızca TransTypeCode = 3 transferde dolu)
        ToOfficeCode                NVARCHAR(30)     NULL,
        ToWarehouseCode             NVARCHAR(30)     NULL,

        -- Cari kart (tamir/tadilat, numune, konsinye gibi süreçlerde)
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

        Series                      NVARCHAR(5)      NULL,  -- belge serisi
        SeriesNumber                NUMERIC(19,0)    NULL,  -- seri sıra numarası
        ToStoreCode                 NVARCHAR(30)     NULL,  -- transferde alıcı mağaza
        IsInnerOrderBase            BIT              NOT NULL DEFAULT 0,  -- iç siparişten (ihtiyaç talebi) mi
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInnerHeaders_InnerNumber UNIQUE (CompanyId, InnerNumber),
        CONSTRAINT CK_WmsInnerHeaders_Transfer CHECK (TransTypeCode <> 3 OR ToWarehouseCode IS NOT NULL),
        CONSTRAINT CK_WmsInnerHeaders_TransType CHECK (TransTypeCode IN (1, 2, 3)),
        CONSTRAINT FK_WmsInnerHeaders_InnerProcess FOREIGN KEY (InnerProcessCode) REFERENCES dbo.WmsInnerProcess (InnerProcessCode),
        CONSTRAINT FK_WmsInnerHeaders_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsInnerHeaders_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsInnerHeaders_ToOffices FOREIGN KEY (CompanyId, ToOfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsInnerHeaders_ToWarehouses FOREIGN KEY (CompanyId, ToOfficeCode, ToWarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsInnerHeaders_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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

-- Belge satırı (Nebim trInnerLine). Depo seviyesindedir; raf bilgisi WmsShelfTransactions'ta tutulur.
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

        ScrapReasonCode             NVARCHAR(10)     NULL,  -- ıskarta nedeni
        InnerOrderLineId            UNIQUEIDENTIFIER NULL,  -- iç sipariş satırı; tablosu sonraki aşamada
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
/* ═══════════════════════════════════════════════════════════════════════
   SİPARİŞ TÜRÜ ve SÜREÇ KODLARI (Nebim bsOrderType / bsProcess karşılığı)

   Sipariş türü (alınan / verilen) ve süreç kodu (perakende satış, toptan satış, transfer ...)
   koddan değil bu tablolardan okunur; tüm şirketler için ortaktır, CompanyId taşımaz.
   WmsOrders ve WmsInvoices bu tablolara kod üzerinden FK verir.
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsOrderType', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderType
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderType PRIMARY KEY DEFAULT NEWID(),
        OrderTypeCode               TINYINT          NOT NULL,   -- 1 Alınan sipariş (satış), 3 Verilen sipariş (satın alma)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderType_OrderTypeCode UNIQUE (OrderTypeCode),
        CONSTRAINT FK_WmsOrderType_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderType_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsOrderTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderTypeDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderTypeDesc PRIMARY KEY DEFAULT NEWID(),
        OrderTypeCode               TINYINT          NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        OrderTypeDescription        NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderTypeDesc UNIQUE (OrderTypeCode, LangCode),
        CONSTRAINT FK_WmsOrderTypeDesc_OrderType FOREIGN KEY (OrderTypeCode) REFERENCES dbo.WmsOrderType (OrderTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOrderTypeDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderTypeDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsProcess', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProcess
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProcess PRIMARY KEY DEFAULT NEWID(),
        ProcessCode                 NVARCHAR(10)     NOT NULL,   -- R, RSD, WS, DS, S ...
        TransTypeCode               TINYINT          NOT NULL,   -- 1 Giriş (alış), 2 Çıkış (satış), 3 Dahili hareket
        IsOutOfCosting              BIT              NOT NULL DEFAULT 0,  -- maliyet dışı süreç (konsinye, sabit kıymet)
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProcess_ProcessCode UNIQUE (ProcessCode),
        CONSTRAINT CK_WmsProcess_TransType CHECK (TransTypeCode IN (1, 2, 3)),
        CONSTRAINT FK_WmsProcess_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsProcess_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsProcessDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsProcessDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsProcessDesc PRIMARY KEY DEFAULT NEWID(),
        ProcessCode                 NVARCHAR(10)     NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ProcessDescription          NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsProcessDesc UNIQUE (ProcessCode, LangCode),
        CONSTRAINT FK_WmsProcessDesc_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsProcessDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsProcessDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   DURUM KOD TABLOLARI

   Sipariş ve iade durumları koddan değil bu tablolardan okunur. Yeni durum eklemek için
   satır eklemek yeterlidir. Sağlayıcının ham durumu belgeye yazılmaz; çevrim
   WmsOrderStatusMappings / WmsClaimStatusMappings üzerinden yapılır.
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsOrderStatus', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderStatus
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderStatus PRIMARY KEY DEFAULT NEWID(),
        StatusCode                  TINYINT          NOT NULL,
        MatchKeywords               NVARCHAR(500)    NULL,                -- sağlayıcının ham durumunu otomatik eşlerken aranan kelimeler (virgülle)
        IsPickable                  BIT              NOT NULL DEFAULT 0,  -- bu durumdaki sipariş toplama emrine alınabilir mi
        IsClosed                    BIT              NOT NULL DEFAULT 0,  -- iş akışı bitmiş durum (teslim, iptal, iade)
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderStatus_StatusCode UNIQUE (StatusCode),
        CONSTRAINT FK_WmsOrderStatus_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderStatus_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsOrderStatusDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderStatusDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderStatusDesc PRIMARY KEY DEFAULT NEWID(),
        StatusCode                  TINYINT          NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        StatusDescription           NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderStatusDesc UNIQUE (StatusCode, LangCode),
        CONSTRAINT FK_WmsOrderStatusDesc_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsOrderStatus (StatusCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOrderStatusDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderStatusDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsClaimStatus', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsClaimStatus
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsClaimStatus PRIMARY KEY DEFAULT NEWID(),
        StatusCode                  TINYINT          NOT NULL,
        MatchKeywords               NVARCHAR(500)    NULL,                -- sağlayıcının ham iade durumunu otomatik eşlerken aranan kelimeler (virgülle)
        IsClosed                    BIT              NOT NULL DEFAULT 0,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsClaimStatus_StatusCode UNIQUE (StatusCode),
        CONSTRAINT FK_WmsClaimStatus_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaimStatus_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsClaimStatusDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsClaimStatusDesc
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsClaimStatusDesc PRIMARY KEY DEFAULT NEWID(),
        StatusCode                  TINYINT          NOT NULL,
        LangCode                    NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        StatusDescription           NVARCHAR(100)    NOT NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsClaimStatusDesc UNIQUE (StatusCode, LangCode),
        CONSTRAINT FK_WmsClaimStatusDesc_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsClaimStatus (StatusCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsClaimStatusDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaimStatusDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsOrderStatusMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderStatusMappings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderStatusMappings PRIMARY KEY DEFAULT NEWID(),
        SourceProvider      NVARCHAR(50)     NOT NULL,
        SourceStatus        NVARCHAR(100)    NOT NULL,
        StatusCode          TINYINT          NOT NULL,  -- WmsOrderStatus kodu
        IsAutoCreated       BIT              NOT NULL DEFAULT 0,  -- aktarım sırasında açıldı; gözden geçirilmeli
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderStatusMappings UNIQUE (SourceProvider, SourceStatus),
        CONSTRAINT FK_WmsOrderStatusMappings_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsOrderStatus (StatusCode),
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
        OrderNumber                 NVARCHAR(30)     NOT NULL,   -- 1-{ProcessCode}-{sıra}; WmsCodeSequences'ten alınır
        DocumentNumber              NVARCHAR(100)    NOT NULL,   -- sağlayıcıdaki sipariş numarası
        OrderTypeCode               TINYINT          NOT NULL DEFAULT 1,   -- WmsOrderType (1 Alınan sipariş)
        ProcessCode                 NVARCHAR(10)     NOT NULL,             -- WmsProcess (pazaryeri siparişi: RSD)
        IsCancelOrder               BIT              NOT NULL DEFAULT 0,
        OrderDate                   DATE             NOT NULL,
        OrderTime                   TIME             NOT NULL DEFAULT '00:00:00',
        Description                 NVARCHAR(MAX)    NULL,       -- müşteri notu
        InternalDescription         NVARCHAR(MAX)    NULL,       -- depo içi not

        -- Cari: yalnızca kod ile bağlanır. Ad / e-posta / telefon WmsCurrAcc, WmsCurrAccDesc ve
        -- WmsCurrAccCommunications'ta tutulur, burada tekrar edilmez.
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        ShippingPostalAddressId     UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsOrders_ShippingPostalAddress REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
        BillingPostalAddressId      UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsOrders_BillingPostalAddress REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
        IsCommercial                BIT              NOT NULL DEFAULT 0,

        -- Ofis / depo: zorunludur. Şirkette ofis/depo tanımlı değilse sipariş açılmaz.
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        WarehouseCode               NVARCHAR(30)     NOT NULL,
        StoreCode                   NVARCHAR(30)      NULL,     -- siparişi açan mağaza (dbo.WmsStores)

        -- Döviz. Ödeme bilgisi burada değil, WmsOrderPayments'tadır.
        Doc_CurrencyCode            NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        LocalCurrencyCode           NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        ExchangeRate                DECIMAL(18,6)    NOT NULL DEFAULT 1,
        IsVatIncluded               BIT              NOT NULL DEFAULT 1,
        IsSalesViaInternet          BIT              NOT NULL DEFAULT 1,
        IsCashOnDelivery            BIT              NOT NULL DEFAULT 0,  -- kargonun tahsilatlı gönderilmesi
        ShipmentMethodCode          NVARCHAR(10)     NULL,       -- pazaryeri siparişlerinde 2 (Kargo Şirketi İle)

        -- Kaynak (Nebim ApplicationCode/ApplicationID karşılığı)
        ExtensionCode               NVARCHAR(50)     NOT NULL,   -- dbo.ExtensionDefinitions (Code)
        CompanyExtensionId          UNIQUEIDENTIFIER NULL,       -- hangi mağaza/hesap (dbo.CompanyExtensions)
        SourceOrderKey              NVARCHAR(100)    NOT NULL,
        ExternalOrderId             NVARCHAR(100)    NULL,
        ExternalPackageId           NVARCHAR(100)    NULL,
        SalesChannel                NVARCHAR(50)     NULL,       -- Trendyol channelId, Shopify sales channel ...
        SyncSource                  TINYINT          NOT NULL DEFAULT 1,  -- 1 Servis (çekme), 2 Webhook, 3 Manuel
        PayloadHash                 CHAR(64)         NULL,       -- sağlayıcının son ham cevabının SHA-256'sı

        -- Durum: kod WmsOrderStatus'tan gelir; sağlayıcının ham durumu WmsOrderStatusMappings'te çevrilir.
        StatusCode                  TINYINT          NOT NULL DEFAULT 0,
        StatusDate                  DATETIME2        NULL,
        SourceLastModifiedDate      DATETIME2        NULL,       -- webhook/servis sırası karışırsa eski veri yeniyi ezmesin
        AgreedDeliveryDate          DATETIME2        NULL,       -- kargoya son teslim tarihi; toplama önceliği index'inde kullanılır

        -- Diğer
        IsGiftBoxRequested          BIT              NOT NULL DEFAULT 0,
        GiftMessage                 NVARCHAR(1000)   NULL,
        LastSyncedDate              DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),

        PaymentTerm                 SMALLINT         NULL,  -- vade (gün)
        AverageDueDate              DATE             NULL,  -- ortalama vade tarihi
        SalesUrl                    NVARCHAR(200)    NULL,  -- satışın yapıldığı site adresi
        PaymentAgent                NVARCHAR(100)    NULL,  -- ödeme aracısı (sanal POS, ödeme kuruluşu)
        SendDate                    DATE             NULL,  -- gönderim tarihi
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrders_OrderNumber UNIQUE (CompanyId, OrderNumber),
        CONSTRAINT UQ_WmsOrders_Source UNIQUE (CompanyId, ExtensionCode, SourceOrderKey),
        CONSTRAINT FK_WmsOrders_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsOrders_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsOrders_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsOrders_Doc_CurrencyCode FOREIGN KEY (Doc_CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrders_LocalCurrencyCode FOREIGN KEY (LocalCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrders_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsOrderStatus (StatusCode),
        CONSTRAINT FK_WmsOrders_OrderType FOREIGN KEY (OrderTypeCode) REFERENCES dbo.WmsOrderType (OrderTypeCode),
        CONSTRAINT FK_WmsOrders_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode),
        CONSTRAINT FK_WmsOrders_Extension FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions (Code),
        CONSTRAINT FK_WmsOrders_ShipmentMethod FOREIGN KEY (ShipmentMethodCode) REFERENCES dbo.WmsShipmentMethod (ShipmentMethodCode),
        CONSTRAINT FK_WmsOrders_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrders_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrders_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsOrders_DocumentNumber ON dbo.WmsOrders (CompanyId, DocumentNumber);
    CREATE INDEX IX_WmsOrders_Status ON dbo.WmsOrders (CompanyId, WarehouseCode, StatusCode, AgreedDeliveryDate);
    CREATE INDEX IX_WmsOrders_OrderDate ON dbo.WmsOrders (CompanyId, OrderDate);
    CREATE INDEX IX_WmsOrders_CurrAcc ON dbo.WmsOrders (CompanyId, CurrAccTypeCode, CurrAccCode);
    CREATE INDEX IX_WmsOrders_Extension ON dbo.WmsOrders (CompanyId, ExtensionCode, OrderDate);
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
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOfficeCode               NVARCHAR(20)     NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderPostalAddresses UNIQUE (OrderHeaderId, AddressTypeCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderPostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderPostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode),
        CONSTRAINT FK_WmsOrderPostalAddresses_TaxOffice FOREIGN KEY (TaxOfficeCode) REFERENCES dbo.WmsTaxOffice (TaxOfficeCode)
    );
END
GO

/*
    Siparişin ödemeleri. Ödeme yöntemi siparişte metin olarak tutulmaz; bir siparişte birden fazla
    ödeme (kredi kartı + hediye çeki gibi) olabildiği için ayrı tablodadır.
    Sağlayıcının ham ödeme yöntemi WmsPaymentMethodMappings ile koda çevrilir.
*/
IF OBJECT_ID(N'dbo.WmsOrderPayments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderPayments
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderPayments PRIMARY KEY DEFAULT NEWID(),
        OrderHeaderId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsOrderPayments_Orders REFERENCES dbo.WmsOrders (OrderHeaderId) ON DELETE CASCADE,
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 1,
        PaymentMethodCode           NVARCHAR(20)     NOT NULL,
        CurrencyCode                NVARCHAR(10)     NOT NULL DEFAULT N'TRY',
        Amount                      DECIMAL(18,4)    NOT NULL DEFAULT 0,   -- KDV dahil tahsil edilen tutar
        InstallmentCount            TINYINT          NULL,
        PaymentDate                 DATETIME2        NULL,
        DueDate                     DATE             NULL,  -- vade
        PaidAmount                  DECIMAL(18,4)    NOT NULL DEFAULT 0,  -- ödenen
        CanceledAmount              DECIMAL(18,4)    NOT NULL DEFAULT 0,  -- iptal edilen
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderPayments UNIQUE (OrderHeaderId, SortOrder),
        CONSTRAINT FK_WmsOrderPayments_PaymentMethod FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.WmsPaymentMethod (PaymentMethodCode),
        CONSTRAINT FK_WmsOrderPayments_CurrencyCode FOREIGN KEY (CurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrderPayments_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderPayments_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderPayments_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsOrderPayments_Method ON dbo.WmsOrderPayments (CompanyId, PaymentMethodCode);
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
        DeliveryCompanyCode         NVARCHAR(10)     NULL,       -- sağlayıcının ham firma adı WmsDeliveryCompanyMappings ile çevrilir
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        LineDescription             NVARCHAR(MAX)    NULL,       -- ürün adı/renk/beden burada değil WmsItemDescriptions, WmsColorDesc, WmsItemDim1Desc'tedir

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
        StatusCode                  TINYINT          NOT NULL DEFAULT 0,  -- WmsOrderStatus kodu

        ItemTypeCode                TINYINT          NULL,  -- ürün tipi
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderLines_SortOrder UNIQUE (OrderHeaderId, SortOrder),
        CONSTRAINT FK_WmsOrderLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsOrderLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsOrderLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsOrderLines_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsOrderStatus (StatusCode),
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
    Sağlayıcının ham tutar kırılımı saklanmaz; gerekirse sağlayıcıdan yeniden çekilir.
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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

-- İade sebepleri. Şirket kendi sebeplerini kendi kodu ve açıklamasıyla tanımlar;
-- belgeler (CompanyId, ReturnCode) ikilisiyle bağlanır.
IF OBJECT_ID(N'dbo.WmsReturnReasons', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnReasons
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnReasons PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ReturnCode                  NVARCHAR(10)     NOT NULL,
        ReturnReasonDescription     NVARCHAR(200)    NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnReasons_ReturnCode UNIQUE (CompanyId, ReturnCode),
        CONSTRAINT FK_WmsReturnReasons_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnReasons_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnReasons_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- İade paketi teslim alındığında yapılacak işlem (müşterinin iade talebinde seçtiği): para iadesi,
-- hediye çeki / mağaza puanı, ürün değişimi. Seçenekler tüm şirketler için ortaktır;
-- belgeler yalnızca ActionCode ile bağlanır.
IF OBJECT_ID(N'dbo.WmsAfterReturnClaimActions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsAfterReturnClaimActions
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsAfterReturnClaimActions PRIMARY KEY DEFAULT NEWID(),
        ActionCode                  NVARCHAR(10)     NOT NULL,
        ActionDescription           NVARCHAR(200)    NOT NULL,            -- müşteriye gösterilen metin
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsBlocked                   BIT              NOT NULL DEFAULT 0,  -- 1 ise seçenek müşteriye sunulmaz (geçmiş belgeler kodu kullanmaya devam eder)
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsAfterReturnClaimActions_ActionCode UNIQUE (ActionCode),
        CONSTRAINT FK_WmsAfterReturnClaimActions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsAfterReturnClaimActions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Sağlayıcının ham iade durumu → WmsClaimStatus kodu.
IF OBJECT_ID(N'dbo.WmsClaimStatusMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsClaimStatusMappings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsClaimStatusMappings PRIMARY KEY DEFAULT NEWID(),
        SourceProvider      NVARCHAR(50)     NOT NULL,
        SourceStatus        NVARCHAR(100)    NOT NULL,
        StatusCode          TINYINT          NOT NULL,
        IsAutoCreated       BIT              NOT NULL DEFAULT 0,  -- aktarım sırasında açıldı; gözden geçirilmeli
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsClaimStatusMappings UNIQUE (SourceProvider, SourceStatus),
        CONSTRAINT FK_WmsClaimStatusMappings_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsClaimStatus (StatusCode),
        CONSTRAINT FK_WmsClaimStatusMappings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaimStatusMappings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsClaims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsClaims
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsClaims PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        OfficeCode              NVARCHAR(30)     NOT NULL,
        WarehouseCode           NVARCHAR(30)     NOT NULL,
        OrderHeaderId           UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsClaims_Orders REFERENCES dbo.WmsOrders (OrderHeaderId),
        CurrAccTypeCode         TINYINT          NULL,
        CurrAccCode             NVARCHAR(30)     NULL,

        SourceProvider          NVARCHAR(50)     NOT NULL,
        CompanyExtensionId      UNIQUEIDENTIFIER NULL,
        ExternalClaimId         NVARCHAR(100)    NOT NULL,
        SourceOrderKey          NVARCHAR(100)    NULL,      -- sağlayıcıdaki sipariş anahtarı (WmsOrders ile eşleşme için)
        SyncSource              TINYINT          NOT NULL DEFAULT 1,  -- 1 Servis, 2 Webhook, 3 Manuel

        ClaimDate               DATETIME2        NOT NULL,
        StatusCode              TINYINT          NOT NULL DEFAULT 0,  -- WmsClaimStatus kodu
        SourceLastModifiedDate  DATETIME2        NULL,
        PayloadHash             CHAR(64)         NULL,       -- sağlayıcının son ham cevabının SHA-256'sı

        DeliveryCompanyCode     NVARCHAR(10)     NULL,       -- sağlayıcının ham firma adı WmsDeliveryCompanyMappings ile çevrilir
        CargoTrackingNumber     NVARCHAR(100)    NULL,
        CargoTrackingLink       NVARCHAR(1000)   NULL,
        CargoSenderNumber       NVARCHAR(100)    NULL,
        ReceivedDate            DATETIME2        NULL,
        ReceivedByUserId        UNIQUEIDENTIFIER NULL,
        Note                    NVARCHAR(2000)   NULL,
        LastSyncedDate          DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsClaims_Source UNIQUE (CompanyId, SourceProvider, ExternalClaimId),
        CONSTRAINT FK_WmsClaims_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsClaims_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsClaims_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsClaims_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsClaimStatus (StatusCode),
        CONSTRAINT FK_WmsClaims_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsClaims_ReceivedByUser FOREIGN KEY (ReceivedByUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaims_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsClaims_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsClaims_Status ON dbo.WmsClaims (CompanyId, StatusCode, ClaimDate);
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

        Quantity                INT              NOT NULL DEFAULT 1,
        AcceptedQuantity        INT              NOT NULL DEFAULT 0,
        RejectedQuantity        INT              NOT NULL DEFAULT 0,
        UnitPrice               DECIMAL(18,4)    NULL,

        ReasonCode              NVARCHAR(100)    NULL,                -- sağlayıcının ham sebebi (eşleme kaynağı)
        ReasonDescription       NVARCHAR(500)    NULL,
        ReturnReasonCode        NVARCHAR(10)     NULL,                -- WmsReturnReasons kodu (ham sebebin çevrilmiş hali)
        CustomerNote            NVARCHAR(2000)   NULL,
        StatusCode              TINYINT          NOT NULL DEFAULT 0,  -- satırın iade durumu (WmsClaimStatus)
        InspectionResult        TINYINT          NULL,                -- 1 Satılabilir, 2 Hasarlı, 3 Eksik/Yanlış ürün
        InspectionNote          NVARCHAR(1000)   NULL,
        PutAwayOfficeCode       NVARCHAR(30)     NULL,
        PutAwayWarehouseCode    NVARCHAR(30)     NULL,                -- iade ürünün yerleştirildiği raf
        PutAwayShelfCode        NVARCHAR(50)     NULL,

        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsClaimLines_External UNIQUE (ClaimId, ExternalClaimLineId),
        CONSTRAINT FK_WmsClaimLines_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsClaimStatus (StatusCode),
        CONSTRAINT FK_WmsClaimLines_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnReasons (CompanyId, ReturnCode),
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

-- E-ticaret sitesi (website) siparişleri için iade kaydı. WmsClaims pazaryerinden gelen iade talebini
-- taşır; bu belge ise kendi sitemizdeki bir siparişin iadesidir: sipariş zorunludur, belge numarası
-- WmsReturnClaimSequences'ten üretilir (1-RC-{sıra}), iade edilecek ürünler satırlardadır.
-- İade ürün satırı + adet bazındadır: bir siparişe birden çok belge açılabilir, ancak bir adet yalnızca
-- bir kez talep edilir (iptal edilmemiş her belge adedi tüketir; kontrol servistedir, sipariş kilidi altında).
IF OBJECT_ID(N'dbo.WmsReturnClaims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaims
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaims PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ClaimNumber             NVARCHAR(30)     NOT NULL,  -- WmsCodeSequences (SequenceCode = 'RC'): 1-RC-{sıra}

        -- Sipariş belgesine bağ tutulmaz: iade sağlayıcıdaki sipariş numarasıyla izlenir, müşteri
        -- kartı da belgede tekrar edilmez (siparişten okunur).
        OrderNumber             NVARCHAR(100)    NOT NULL,

        ExtensionCode           NVARCHAR(50)     NOT NULL,  -- dbo.ExtensionDefinitions (Code): ikas, shopify, ticimax ...
        SyncSource              TINYINT          NOT NULL DEFAULT 3,  -- 1 Servis, 2 Webhook, 3 Manuel

        ClaimDate               DATETIME2        NOT NULL,
        StatusCode              TINYINT          NOT NULL DEFAULT 0,  -- WmsReturnClaimStatus kodu
        ReturnReasonCode        NVARCHAR(10)     NULL,      -- belge geneli sebep; satır bazlı sebep satırdadır
        AfterReturnActionCode   NVARCHAR(10)     NULL,      -- paket teslim alınınca yapılacak işlem (WmsAfterReturnClaimActions)
        CustomerNote            NVARCHAR(2000)   NULL,      -- müşterinin iade talebine eklediği not
        -- Para iadesi için müşterinin bildirdiği hesap bilgisi ve talepte verdiği ad/ünvan
        -- (belgede müşteri kartı tutulmaz; bu alanlar müşterinin talep ekranında yazdıklarıdır).
        Iban                    NVARCHAR(34)     NULL,
        IbanAccountDescription  NVARCHAR(200)    NULL,
        CustomerDescription     NVARCHAR(200)    NULL,
        SourceLastModifiedDate  DATETIME2        NULL,

        CargoExtensionId        UNIQUEIDENTIFIER NULL,      -- iade paketinin gönderileceği kargo firması: dbo.ExtensionDefinitions (Id)
        -- Açık gönderinin kargo firmasına giden referans numarası (dbo.WmsReturnClaimCargos.ReferenceNumber);
        -- gönderi iptal edilince takip numarasıyla birlikte düşer.
        CargoReferenceId        NVARCHAR(50)     NULL,
        CargoTrackingNumber     NVARCHAR(100)    NULL,
        ReceivedDate            DATETIME2        NULL,
        DecidedDate             DATETIME2        NULL,      -- onay / ret anı; UpdatedDate kargo işleminde de değişir
        ApprovalRuleName        NVARCHAR(100)    NULL,      -- talebi kendiliğinden onaylayan kural (dbo.WmsReturnClaimAutoApprovalRules)
        -- Talebin sonucunda sitede açılan kayıtlar. SiteActionDate: kayıt açma işlemi sürüyor, aynı anda ikincisi açılmaz.
        ExchangeOrderNumber     NVARCHAR(100)    NULL,
        ExchangeOrderDate       DATETIME2        NULL,
        GiftVoucherCode         NVARCHAR(100)    NULL,
        GiftVoucherAmount       DECIMAL(18,2)    NULL,
        GiftVoucherDate         DATETIME2        NULL,
        SiteActionDate          DATETIME2        NULL,

        Note                    NVARCHAR(2000)   NULL,
        LastSyncedDate          DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        -- Belgeyi müşteri açar; oturum kullanıcısı yoktur, iz olarak isteğin IP'si tutulur.
        CreatedIp               NVARCHAR(45)     NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaims_Number UNIQUE (CompanyId, ClaimNumber),
        CONSTRAINT FK_WmsReturnClaims_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsReturnClaimStatus (StatusCode),
        CONSTRAINT FK_WmsReturnClaims_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnClaimReasons (CompanyId, ReturnCode),
        CONSTRAINT FK_WmsReturnClaims_AfterReturnActions FOREIGN KEY (AfterReturnActionCode) REFERENCES dbo.WmsAfterReturnClaimActions (ActionCode),
        CONSTRAINT FK_WmsReturnClaims_Extension FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions (Code),
        CONSTRAINT FK_WmsReturnClaims_CargoExtension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnClaims_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
    CREATE INDEX IX_WmsReturnClaims_Order ON dbo.WmsReturnClaims (CompanyId, OrderNumber);
    CREATE INDEX IX_WmsReturnClaims_Status ON dbo.WmsReturnClaims (CompanyId, StatusCode, ClaimDate);
END
GO

-- Siparişten iade edilecek ürünler: yalnızca ürün, adet ve sebep. Tutar sipariş satırından,
-- depo/yerleştirme bilgisi iade kabul edildiğinde açılan depo belgesinden okunur; burada tekrar edilmez.
-- Sebep satır bazındadır: aynı iadede farklı ürünler farklı sebeple dönebilir.
IF OBJECT_ID(N'dbo.WmsReturnClaimLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimLines
    (
        ReturnClaimLineId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimLines PRIMARY KEY DEFAULT NEWID(),
        ClaimHeaderId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsReturnClaimLines_Headers REFERENCES dbo.WmsReturnClaims (Id) ON DELETE CASCADE,
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        SortOrder               INT              NOT NULL,

        -- Sağlayıcıdaki sipariş satırının kimliği (Ticimax WebSiparisUrun.ID): satırın kalan iade adedi
        -- bununla hesaplanır (satın alınan − iptal edilmemiş taleplerdeki adet).
        ExternalClaimLineId     NVARCHAR(100)    NULL,

        -- Ürün: kod sitenin birleşik tedarikçi kodundan (NEBIMV3|EH-6023|017|M) ayrıştırılır, barkod
        -- verilmişse WMS kataloğundan çözülür. Ürün henüz aktarılmamış olabileceği için katalog
        -- tablolarına FK verilmez; kod sitede ne ise o yazılır.
        ItemCode                NVARCHAR(100)    NULL,
        ColorCode               NVARCHAR(30)     NULL,
        ItemDim1Code            NVARCHAR(30)     NULL,
        BatchCode               NVARCHAR(20)     NULL,
        Barcode                 NVARCHAR(100)    NULL,
        -- Siparişten yazılır: ürün WMS'e aktarılmamış olabilir, ekran ve rapor adı buradan okur.
        ItemDescription         NVARCHAR(250)    NULL,
        VariantDescription      NVARCHAR(250)    NULL,      -- "Renk: Siyah / Beden: M"
        UnitPrice               DECIMAL(18,2)    NULL,      -- KDV dahil birim fiyat
        -- Değişimde müşterinin yerine istediği beden / renk (sitedeki seçenek kimliği ve adı).
        ExchangeVariantId       NVARCHAR(100)    NULL,
        ExchangeVariantDescription NVARCHAR(250) NULL,

        Quantity                INT              NOT NULL DEFAULT 1,

        ReturnReasonCode        NVARCHAR(10)     NULL,      -- dbo.WmsReturnReasons (ReturnCode)
        StatusCode              TINYINT          NOT NULL DEFAULT 0,  -- WmsClaimStatus kodu

        -- Satırı müşteri seçer; kullanıcı yerine isteğin IP'si tutulur.
        CreatedIp               NVARCHAR(45)     NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimLines_SortOrder UNIQUE (ClaimHeaderId, SortOrder),
        CONSTRAINT FK_WmsReturnClaimLines_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnReasons (CompanyId, ReturnCode),
        CONSTRAINT FK_WmsReturnClaimLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
    CREATE INDEX IX_WmsReturnClaimLines_Item ON dbo.WmsReturnClaimLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
END
GO

-- Müşteriye açık sipariş takip / iade ekranının ayarları. Ayarın varlığı, tipi, giriş biçimi ve
-- varsayılanı tanım tablosundadır (ExtensionSettingDefinition deseni); şirketin verdiği değer ayrı tablodadır.
-- Yeni ayar eklemek satır eklemektir, şema değişmez.
IF OBJECT_ID(N'dbo.WmsOrderTrackingSettingDefinitions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderTrackingSettingDefinitions
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderTrackingSettingDefinitions PRIMARY KEY DEFAULT NEWID(),
        SettingKey                  NVARCHAR(100)    NOT NULL,
        DisplayName                 NVARCHAR(150)    NOT NULL,
        Description                 NVARCHAR(500)    NULL,
        DataType                    NVARCHAR(20)     NOT NULL DEFAULT N'string',  -- string, int, decimal, bool
        InputType                   NVARCHAR(40)     NOT NULL DEFAULT N'text',    -- text, url, select ...
        IsRequired                  BIT              NOT NULL DEFAULT 0,
        Placeholder                 NVARCHAR(300)    NULL,
        DefaultValue                NVARCHAR(1000)   NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderTrackingSettingDefinitions_SettingKey UNIQUE (SettingKey),
        CONSTRAINT CK_WmsOrderTrackingSettingDefinitions_DataType CHECK (DataType IN (N'string', N'int', N'decimal', N'bool')),
        CONSTRAINT FK_WmsOrderTrackingSettingDefinitions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderTrackingSettingDefinitions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Şirketin tanım başına verdiği değer. Değer yoksa tanımın DefaultValue'su geçerlidir.
IF OBJECT_ID(N'dbo.WmsOrderTrackingSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderTrackingSettings
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderTrackingSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SettingKey                  NVARCHAR(100)    NOT NULL,
        SettingValue                NVARCHAR(1000)   NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderTrackingSettings_Company UNIQUE (CompanyId, SettingKey),
        CONSTRAINT FK_WmsOrderTrackingSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderTrackingSettings_Definition FOREIGN KEY (SettingKey) REFERENCES dbo.WmsOrderTrackingSettingDefinitions (SettingKey) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOrderTrackingSettings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderTrackingSettings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Müşterinin sipariş takip sayfasındaki kampanya şeridi ve önerilen ürünler (bkz. Wms/2026-12-14/AddOrderTrackingPromotions.sql).
IF OBJECT_ID(N'dbo.WmsOrderTrackingPromotions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderTrackingPromotions
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderTrackingPromotions PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        IsBannerEnabled   BIT              NOT NULL DEFAULT 0,
        BannerTitle       NVARCHAR(80)     NULL,
        BannerText        NVARCHAR(200)    NULL,
        BannerButtonText  NVARCHAR(30)     NULL,
        BannerUrl         NVARCHAR(500)    NULL,
        BannerImageUrl    NVARCHAR(500)    NULL,
        BannerEndDate     DATE             NULL,          -- bu gün dahil (Türkiye günü); boşsa süresiz
        IsProductsEnabled BIT              NOT NULL DEFAULT 0,
        ProductsTitle     NVARCHAR(80)     NULL,
        ProductSource     NVARCHAR(20)     NOT NULL DEFAULT N'related',
        CreatedUserId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderTrackingPromotions_Company UNIQUE (CompanyId),
        CONSTRAINT FK_WmsOrderTrackingPromotions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderTrackingPromotions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderTrackingPromotions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- İade talebi açılamayan ürünler (bkz. Wms/2026-12-16/AddReturnClaimExcludedProducts.sql).
IF OBJECT_ID(N'dbo.WmsReturnClaimExcludedProducts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimExcludedProducts
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimExcludedProducts PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        MatchType         NVARCHAR(10)     NOT NULL,      -- code: stok kodu ya da barkod birebir, name: ürün adında geçen kelime
        MatchValue        NVARCHAR(100)    NOT NULL,
        CreatedUserId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsReturnClaimExcludedProducts_MatchType CHECK (MatchType IN (N'code', N'name')),
        CONSTRAINT FK_WmsReturnClaimExcludedProducts_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimExcludedProducts_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimExcludedProducts_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsReturnClaimExcludedProducts_Company ON dbo.WmsReturnClaimExcludedProducts (CompanyId);
END
GO

-- İade kuralları: değişim, fotoğraf, hediye çeki ve otomatik onay (bkz. Wms/2026-12-14/AddReturnClaimPolicies.sql).
IF OBJECT_ID(N'dbo.WmsReturnClaimPolicies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimPolicies
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimPolicies PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        IsExchangeEnabled       BIT              NOT NULL DEFAULT 0,
        IsPhotoEnabled          BIT              NOT NULL DEFAULT 0,
        IsPhotoRequired         BIT              NOT NULL DEFAULT 0,
        PhotoReasonCodes        NVARCHAR(500)    NULL,          -- virgülle; boşsa bütün nedenler
        IsGiftVoucherEnabled    BIT              NOT NULL DEFAULT 0,
        GiftVoucherBonusPercent INT              NOT NULL DEFAULT 0,
        GiftVoucherValidDays    INT              NOT NULL DEFAULT 180,
        IsAutoApprovalEnabled   BIT              NOT NULL DEFAULT 0,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimPolicies_Company UNIQUE (CompanyId),
        CONSTRAINT FK_WmsReturnClaimPolicies_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimPolicies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimPolicies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimAutoApprovalRules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimAutoApprovalRules
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimAutoApprovalRules PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        Name              NVARCHAR(100)    NOT NULL,
        ReasonCodes       NVARCHAR(500)    NULL,                -- virgülle; boşsa bütün nedenler
        ActionCodes       NVARCHAR(200)    NULL,                -- virgülle (REFUND, EXCHANGE ...); boşsa bütün işlemler
        MaxOrderAgeDays   INT              NULL,                -- sipariş tarihinden itibaren
        MaxAmount         DECIMAL(18, 2)   NULL,                -- talebin toplam tutarı
        SortOrder         INT              NOT NULL DEFAULT 0,
        IsActive          BIT              NOT NULL DEFAULT 1,
        CreatedUserId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        INDEX IX_WmsReturnClaimAutoApprovalRules_Company (CompanyId, SortOrder),
        CONSTRAINT FK_WmsReturnClaimAutoApprovalRules_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimAutoApprovalRules_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimAutoApprovalRules_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- İade talebi numarasının sayacı (1-RC-{sıra}), şirket başına tek satır. Sipariş Takip & İade'nindir, ana veritabanında
-- durur; WMS'in sayaç tablosu (WmsCodeSequences) firma veritabanındadır. Satır ilk talepte açılır; sayaç geride kalırsa
-- servis şirketin en büyük talep numarasından devam eder.
IF OBJECT_ID(N'dbo.WmsReturnClaimSequences', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimSequences
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimSequences PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        LastNumber          BIGINT           NOT NULL DEFAULT 0,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimSequences_Company UNIQUE (CompanyId),
        CONSTRAINT FK_WmsReturnClaimSequences_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimSequences_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimSequences_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimPhotos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimPhotos
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimPhotos PRIMARY KEY DEFAULT NEWID(),
        CompanyId      UNIQUEIDENTIFIER NOT NULL,
        ClaimHeaderId  UNIQUEIDENTIFIER NOT NULL,
        ClaimLineId    UNIQUEIDENTIFIER NOT NULL,               -- satır belgeyle birlikte silinir, ayrıca FK verilmez
        SortOrder      INT              NOT NULL DEFAULT 0,
        Url            NVARCHAR(1000)   NOT NULL,
        FileId         NVARCHAR(500)    NOT NULL,               -- dosya deposundaki kimlik; talep silinince dosya bununla silinir
        CreatedDate    DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate    DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        INDEX IX_WmsReturnClaimPhotos_Claim (ClaimHeaderId, SortOrder),
        CONSTRAINT FK_WmsReturnClaimPhotos_Claims FOREIGN KEY (ClaimHeaderId) REFERENCES dbo.WmsReturnClaims (Id) ON DELETE CASCADE,
        CONSTRAINT FK_WmsReturnClaimPhotos_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

-- İade talebi açılınca / sonuçlanınca e-ticaret sitesindeki siparişin geçeceği durum. Kodlar sitenin kendi durum kodudur
-- (Ticimax: 11 İade talebi alındı); boş kod "değiştirme" demektir, satır yoksa ayar kapalıdır.
IF OBJECT_ID(N'dbo.WmsReturnClaimOrderStatusSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimOrderStatusSettings
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimOrderStatusSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ExtensionId                 UNIQUEIDENTIFIER NOT NULL,
        IsEnabled                   BIT              NOT NULL DEFAULT 0,
        RequestedStatusCode         NVARCHAR(50)     NULL,
        PartialRequestedStatusCode  NVARCHAR(50)     NULL,
        ApprovedStatusCode          NVARCHAR(50)     NULL,
        RejectedStatusCode          NVARCHAR(50)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimOrderStatusSettings_Site UNIQUE (CompanyId, ExtensionId),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_Extension FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- İade ekranında müşteriye sunulan kargo şirketleri. Ad WmsDeliveryCompanyDesc'ten gelir, burada tekrar
-- edilmez; bu tablo yalnızca iade gönderimine özel bilgileri taşır (anlaşmalı müşteri no, hesap ünvanı, logo).
IF OBJECT_ID(N'dbo.WmsReturnCargoCompanies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnCargoCompanies
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnCargoCompanies PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,  -- dbo.WmsDeliveryCompany (kod + ad)
        CargoExtensionId            UNIQUEIDENTIFIER NULL,      -- entegrasyonu varsa dbo.ExtensionDefinitions (Id)
        LogoUrl                     NVARCHAR(1000)   NULL,
        CustomerNo                  NVARCHAR(50)     NULL,      -- müşterinin kargo fişine yazacağı anlaşmalı gönderi no
        AccountTitle                NVARCHAR(200)    NULL,      -- gönderinin kesileceği hesap ünvanı
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnCargoCompanies UNIQUE (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsReturnCargoCompanies_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsReturnCargoCompanies_Extension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnCargoCompanies_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnCargoCompanies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnCargoCompanies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- İade talebi açılmadan önce müşteriye gösterilen maddeler (kargo koşulları, paketleme kuralları ...).
-- Metin kodda tutulmaz; şirket kendi maddelerini sırasıyla girer.
IF OBJECT_ID(N'dbo.WmsBeforeClaimInstructions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBeforeClaimInstructions
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBeforeClaimInstructions PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        SortOrder               INT              NOT NULL,  -- maddenin gösterim sırası
        Content                 NVARCHAR(1000)   NOT NULL,  -- maddenin metni
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBeforeClaimInstructions_SortOrder UNIQUE (CompanyId, SortOrder),
        CONSTRAINT FK_WmsBeforeClaimInstructions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsBeforeClaimInstructions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsBeforeClaimInstructions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        StoreCode           NVARCHAR(30)      NULL,     -- emri açan mağaza (dbo.WmsStores)
        PickingTypeCode     NVARCHAR(30)     NOT NULL,
        PickingNumber       NVARCHAR(50)     NOT NULL,
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Oluşturuldu, 1 Atandı, 2 Başladı, 3 Tamamlandı, 4 Kısmi tamamlandı, 9 İptal
        Priority            INT              NOT NULL DEFAULT 0,
        AssignedUserId      UNIQUEIDENTIFIER NULL,
        StartedDate         DATETIME2        NULL,
        CompletedDate       DATETIME2        NULL,
        Description         NVARCHAR(500)    NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
IF OBJECT_ID(N'dbo.WmsShelfTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsShelfTransactions
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsShelfTransactions PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        OfficeCode          NVARCHAR(30)     NOT NULL,
        WarehouseCode       NVARCHAR(30)     NOT NULL,
        PickingId           UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsShelfTransactions_Pickings REFERENCES dbo.WmsPickings (Id),
        PickingLineId       UNIQUEIDENTIFIER NULL     CONSTRAINT FK_WmsShelfTransactions_PickingLines REFERENCES dbo.WmsPickingLines (PickingLineId),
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsShelfTransactions_Shelf CHECK (FromShelfCode IS NOT NULL OR ToShelfCode IS NOT NULL),
        CONSTRAINT FK_WmsShelfTransactions_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsShelfTransactions_FromShelf FOREIGN KEY (CompanyId, WarehouseCode, FromShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsShelfTransactions_ToShelf FOREIGN KEY (CompanyId, WarehouseCode, ToShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsShelfTransactions_Baskets FOREIGN KEY (CompanyId, BasketCode) REFERENCES dbo.WmsPickingBaskets (CompanyId, BasketCode),
        CONSTRAINT FK_WmsShelfTransactions_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsShelfTransactions_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsShelfTransactions_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsShelfTransactions_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsShelfTransactions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsShelfTransactions_User FOREIGN KEY (UserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfTransactions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsShelfTransactions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsShelfTransactions_Picking ON dbo.WmsShelfTransactions (PickingId);
    CREATE INDEX IX_WmsShelfTransactions_Item ON dbo.WmsShelfTransactions (CompanyId, ItemCode, ColorCode, ItemDim1Code, MovementDate);
    CREATE INDEX IX_WmsShelfTransactions_Reference ON dbo.WmsShelfTransactions (ReferenceType, ReferenceId);
END
GO

/*
    Toplama sırasında faturaya okutulan barkodlar (Nebim ZTMSG_PickingInvoiceLine karşılığı).
    Bir satır = bir okutma: hangi toplama emrinde (PickingNumber), hangi sipariş için (OrderNumber),
    hangi varyanttan kaç adet okutulduğu. Nebim'deki int UserId yerine okutmayı yapan kullanıcı
    CreatedUserId'dedir; barkod ve ürün bilgisi metin olarak tekrar edilmez, kodla bağlanır.
*/
IF OBJECT_ID(N'dbo.WmsPickingInvoiceLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPickingInvoiceLines
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPickingInvoiceLines PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        PickingNumber           NVARCHAR(50)     NOT NULL,
        OrderNumber             NVARCHAR(30)     NOT NULL,
        Barcode                 NVARCHAR(100)    NOT NULL,
        ItemCode                NVARCHAR(100)    NOT NULL,
        ColorCode               NVARCHAR(30)     NULL,
        ItemDim1Code            NVARCHAR(30)     NULL,
        BatchCode               NVARCHAR(20)     NULL,
        Quantity                INT              NOT NULL DEFAULT 1,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsPickingInvoiceLines_Pickings FOREIGN KEY (CompanyId, PickingNumber) REFERENCES dbo.WmsPickings (CompanyId, PickingNumber),
        CONSTRAINT FK_WmsPickingInvoiceLines_Orders FOREIGN KEY (CompanyId, OrderNumber) REFERENCES dbo.WmsOrders (CompanyId, OrderNumber),
        CONSTRAINT FK_WmsPickingInvoiceLines_Barcodes FOREIGN KEY (CompanyId, Barcode) REFERENCES dbo.WmsItemBarcodes (CompanyId, Barcode),
        CONSTRAINT FK_WmsPickingInvoiceLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsPickingInvoiceLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsPickingInvoiceLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsPickingInvoiceLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsPickingInvoiceLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsPickingInvoiceLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPickingInvoiceLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsPickingInvoiceLines_Picking ON dbo.WmsPickingInvoiceLines (CompanyId, PickingNumber);
    CREATE INDEX IX_WmsPickingInvoiceLines_Order ON dbo.WmsPickingInvoiceLines (CompanyId, OrderNumber);
END
GO

/*
    Pivot (ayrıştırma) rafında faturaya okutulan barkodlar (Nebim ZTMSG_PivotingInvoiceLine karşılığı).
    Toplama okutmasından farkı, ürünün hangi pivot gözüne bırakıldığıdır (ShelfCode).
*/
IF OBJECT_ID(N'dbo.WmsPivotingInvoiceLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPivotingInvoiceLines
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPivotingInvoiceLines PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        OfficeCode              NVARCHAR(30)     NOT NULL,
        WarehouseCode           NVARCHAR(30)     NOT NULL,
        ShelfCode               NVARCHAR(50)     NOT NULL,   -- Nebim ShelfNo
        PickingNumber           NVARCHAR(50)     NOT NULL,
        OrderNumber             NVARCHAR(30)     NOT NULL,
        Barcode                 NVARCHAR(100)    NOT NULL,
        ItemCode                NVARCHAR(100)    NOT NULL,
        ColorCode               NVARCHAR(30)     NULL,
        ItemDim1Code            NVARCHAR(30)     NULL,
        BatchCode               NVARCHAR(20)     NULL,
        Quantity                INT              NOT NULL DEFAULT 1,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Warehouses FOREIGN KEY (CompanyId, OfficeCode, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, OfficeCode, WarehouseCode),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Shelves FOREIGN KEY (CompanyId, WarehouseCode, ShelfCode) REFERENCES dbo.WmsShelves (CompanyId, WarehouseCode, ShelfCode),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Pickings FOREIGN KEY (CompanyId, PickingNumber) REFERENCES dbo.WmsPickings (CompanyId, PickingNumber),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Orders FOREIGN KEY (CompanyId, OrderNumber) REFERENCES dbo.WmsOrders (CompanyId, OrderNumber),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Barcodes FOREIGN KEY (CompanyId, Barcode) REFERENCES dbo.WmsItemBarcodes (CompanyId, Barcode),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsPivotingInvoiceLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsPivotingInvoiceLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsPivotingInvoiceLines_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsPivotingInvoiceLines_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsPivotingInvoiceLines_Shelf ON dbo.WmsPivotingInvoiceLines (CompanyId, WarehouseCode, ShelfCode);
    CREATE INDEX IX_WmsPivotingInvoiceLines_Order ON dbo.WmsPivotingInvoiceLines (CompanyId, OrderNumber);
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
        ProcessCode                 NVARCHAR(10)     NOT NULL,            -- WmsProcess kodu (R perakende satış, WS toptan satış ...)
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
        SendInvoiceByEMail          BIT              NOT NULL DEFAULT 0,   -- adres WmsCurrAccCommunications'tan okunur
        SendInvoiceBySMS            BIT              NOT NULL DEFAULT 0,

        Description                 NVARCHAR(MAX)    NULL,
        InternalDescription         NVARCHAR(MAX)    NULL,

        -- Cari / adres
        CurrAccTypeCode             TINYINT          NOT NULL,
        CurrAccCode                 NVARCHAR(30)     NOT NULL,
        ShippingPostalAddressId     UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsInvoices_ShippingPostalAddress REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
        BillingPostalAddressId      UNIQUEIDENTIFIER NULL CONSTRAINT FK_WmsInvoices_BillingPostalAddress REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),

        -- Sevk
        ShipmentMethodCode          NVARCHAR(10)     NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NULL,
        DeliveryCompanyBarcode      NVARCHAR(30)     NULL,

        -- Ofis / depo: zorunludur.
        OfficeCode                  NVARCHAR(30)     NOT NULL,
        WarehouseCode               NVARCHAR(30)     NOT NULL,
        StoreCode                   NVARCHAR(30)      NULL,     -- faturayı kesen mağaza (dbo.WmsStores)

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

        PaymentTerm                 SMALLINT         NULL,  -- vade (gün)
        AverageDueDate              DATE             NULL,  -- ortalama vade tarihi
        SalesUrl                    NVARCHAR(200)    NULL,  -- satışın yapıldığı site adresi
        PaymentAgent                NVARCHAR(100)    NULL,  -- ödeme aracısı (sanal POS, ödeme kuruluşu)
        PaymentDate                 DATE             NULL,  -- ödeme tarihi
        SendDate                    DATE             NULL,  -- gönderim tarihi
        IsShipmentBase              BIT              NOT NULL DEFAULT 0,  -- irsaliyeden mi kesildi; 1 ise depo stoğunu değiştirmez
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsInvoices_TransType CHECK (TransTypeCode IN (1, 2)),
        CONSTRAINT UQ_WmsInvoices_InvoiceNumber UNIQUE (CompanyId, InvoiceNumber),
        CONSTRAINT FK_WmsInvoices_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsInvoices_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode),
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
        ZipCode                     NVARCHAR(20)     NULL,
        TaxOfficeCode               NVARCHAR(20)     NULL,
        TaxNumber                   NVARCHAR(20)     NULL,
        IdentityNum                 NVARCHAR(20)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInvoicePostalAddresses_InvoiceHeaderId UNIQUE (InvoiceHeaderId),
        CONSTRAINT FK_WmsInvoicePostalAddresses_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInvoicePostalAddresses_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsInvoicePostalAddresses_Country FOREIGN KEY (CountryCode) REFERENCES dbo.WmsCountry (CountryCode),
        CONSTRAINT FK_WmsInvoicePostalAddresses_State FOREIGN KEY (StateCode) REFERENCES dbo.WmsState (StateCode),
        CONSTRAINT FK_WmsInvoicePostalAddresses_City FOREIGN KEY (CityCode) REFERENCES dbo.WmsCity (CityCode),
        CONSTRAINT FK_WmsInvoicePostalAddresses_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode),
        CONSTRAINT FK_WmsInvoicePostalAddresses_TaxOffice FOREIGN KEY (TaxOfficeCode) REFERENCES dbo.WmsTaxOffice (TaxOfficeCode)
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

        ItemTypeCode                TINYINT          NULL,  -- ürün tipi
        ShipmentLineId              UNIQUEIDENTIFIER NULL,  -- hangi irsaliye satırından
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsInvoiceLines_SortOrder UNIQUE (InvoiceHeaderId, SortOrder),
        CONSTRAINT FK_WmsInvoiceLines_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnReasons (CompanyId, ReturnCode),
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
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        PayloadHash         CHAR(64)         NOT NULL,  -- ham JSON saklanmaz; aynı içerik tekrar gelirse iki kez işlenmez
        Status              TINYINT          NOT NULL DEFAULT 0,  -- 0 Bekliyor, 1 İşlendi, 2 Hata, 3 Yok sayıldı
        RetryCount          INT              NOT NULL DEFAULT 0,
        ErrorMessage        NVARCHAR(MAX)    NULL,
        ReceivedDate        DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        ProcessedDate       DATETIME2        NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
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
        -- Açıkken aktarımın tek yolu (WmsSyncSource): 1 Arka plan servisi, 2 Webhook, 3 Manuel. Biri seçilince ötekiler çalışmaz.
        TransferModeCode    TINYINT          NOT NULL CONSTRAINT DF_WmsSyncStates_TransferModeCode DEFAULT 1,
        -- "Şimdi aktar" ya da webhook'ta ilk aktarım istendi; Webhook / Manuel mağazayı arka plan işi yalnız bu doluyken tarar, iş bitince boşalır.
        RunRequestedDate    DATETIME2        NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsSyncStates UNIQUE (CompanyExtensionId, EntityType),
        CONSTRAINT FK_WmsSyncStates_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsSyncStates_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsSyncStates_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/*
    Ürün aktarımının sonucu (RAFTAKİP → Ürünler → Ürün Aktarımları): siteden gelen her ürün kartının son aktarımı. Satır başına bir ürün
    (sağlayıcı + sitedeki ürün anahtarı); ürün yeniden aktarıldıkça aynı satır güncellenir, tablo katalog kadar büyür. Aktarım servisi ve
    elle aktarım yazar (WmsItemTransferRecorder); yazılamazsa aktarım durmaz.
*/
IF OBJECT_ID(N'dbo.WmsItemTransfers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTransfers
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTransfers PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SourceProvider      NVARCHAR(30)     NOT NULL,  -- ticimax, ikas, shopify
        ExternalProductId   NVARCHAR(100)    NOT NULL,  -- sitedeki ürün anahtarı
        ItemCode            NVARCHAR(100)    NULL,      -- WMS'teki ürün kodu; aktarılamayan üründe sitenin verdiği kod
        ProductName         NVARCHAR(200)    NULL,
        StatusCode          TINYINT          NOT NULL,  -- 1 Aktarıldı, 2 Uyarıyla aktarıldı, 3 Aktarılamadı
        Message             NVARCHAR(1000)   NULL,      -- hata ya da uyarılar
        IsCreated           BIT              NOT NULL DEFAULT 0,  -- son aktarım ürünü WMS'te yeni açtı
        VariantCount        INT              NOT NULL DEFAULT 0,
        CreatedVariantCount INT              NOT NULL DEFAULT 0,
        CreatedBarcodeCount INT              NOT NULL DEFAULT 0,
        AttemptCount        INT              NOT NULL DEFAULT 1,
        FailCount           INT              NOT NULL DEFAULT 0,  -- art arda aktarılamadığı deneme
        LastAttemptDate     DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        LastSuccessDate     DATETIME2        NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTransfers UNIQUE (CompanyId, SourceProvider, ExternalProductId),
        CONSTRAINT FK_WmsItemTransfers_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemTransfers_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemTransfers_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsItemTransfers_Date ON dbo.WmsItemTransfers (CompanyId, LastAttemptDate DESC);
    CREATE INDEX IX_WmsItemTransfers_Status ON dbo.WmsItemTransfers (CompanyId, StatusCode, LastAttemptDate DESC);
END
GO

/*
    Ürün aktarım servisinin mağaza başına her çalışması: kaç ürün okundu, kaçı yeni açıldı / güncellendi / aktarılamadı. Ürün okunmayan
    tarama yazılmaz; 90 günden eski satırlar yeni satır yazılırken silinir.
*/
IF OBJECT_ID(N'dbo.WmsItemTransferRuns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTransferRuns
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTransferRuns PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
        SourceProvider      NVARCHAR(30)     NOT NULL,
        RunTypeCode         TINYINT          NOT NULL,  -- 1 İlk aktarım (bütün ürünler), 2 Yeni ve değişen ürünler
        StartedDate         DATETIME2        NOT NULL,
        FinishedDate        DATETIME2        NOT NULL,
        FetchedCount        INT              NOT NULL DEFAULT 0,
        CreatedCount        INT              NOT NULL DEFAULT 0,
        UpdatedCount        INT              NOT NULL DEFAULT 0,
        WarningCount        INT              NOT NULL DEFAULT 0,
        FailedCount         INT              NOT NULL DEFAULT 0,
        StatusCode          TINYINT          NOT NULL,  -- 1 Başarılı, 2 Bazı ürünler aktarılamadı, 3 Başarısız (mağazadan okunamadı)
        ErrorMessage        NVARCHAR(1000)   NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsItemTransferRuns_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemTransferRuns_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemTransferRuns_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsItemTransferRuns_Date ON dbo.WmsItemTransferRuns (CompanyId, StartedDate DESC);
END
GO

-- Şirket + extension bazlı sipariş aktarım ayarları: her mağaza kendi süreç kodunu, ofis/deposunu ve
-- müşteri eşleştirme kurallarını taşır. KDV, senkron penceresi gibi diğer değerler appsettings'ten gelir.
-- Çözümleme sırası: (CompanyId, ExtensionCode) satırı → (CompanyId, NULL) şirket geneli satırı → appsettings "WmsOrderSync".
-- ExtensionCode NULL olan satır şirketin tüm mağazaları için varsayılandır (UNIQUE kısıtı şirket başına tek NULL satıra izin verir).
IF OBJECT_ID(N'dbo.WmsOrderImportSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderImportSettings
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderImportSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ExtensionCode               NVARCHAR(50)     NULL,      -- dbo.ExtensionDefinitions (Code); NULL = şirket geneli varsayılan
        IsActive                    BIT              NOT NULL DEFAULT 1,

        -- Belge: süreç, tür, ofis, depo, sevkiyat yöntemi. Boş bırakılan alan bir üst seviyeden çözülür.
        ProcessCode                 NVARCHAR(10)     NULL,      -- sipariş numarası da bu kodu taşır: 1-{ProcessCode}-{sıra}
        OrderTypeCode               TINYINT          NULL,      -- 1 Alınan sipariş, 3 Verilen sipariş
        OfficeCode                  NVARCHAR(30)     NULL,      -- boşsa şirketin varsayılan deposunun ofisi
        WarehouseCode               NVARCHAR(30)     NULL,      -- boşsa WmsWarehouses.IsDefault olan depo

        -- Cari kart: eşleştirme kuralları mağazaya göre değişir (ör. pazaryeri maskeli e-posta verir).
        CurrAccTypeCode             TINYINT          NULL,      -- boşsa 4 Perakende Müşteri
        IsNewCurrAccPerOrder        BIT              NOT NULL DEFAULT 0,  -- 1: her siparişte yeni kart açılır, eşleştirme yapılmaz
        IsMatchCurrAccByExternalId BIT              NOT NULL DEFAULT 1,
        IsMatchCurrAccByEmail       BIT              NOT NULL DEFAULT 1,

        -- Para birimi
        DefaultCurrencyCode         NVARCHAR(10)     NULL,      -- sipariş para birimi tanımsızsa yazılacak kod

        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderImportSettings UNIQUE (CompanyId, ExtensionCode),
        CONSTRAINT FK_WmsOrderImportSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderImportSettings_Extension FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions (Code),
        CONSTRAINT FK_WmsOrderImportSettings_Process FOREIGN KEY (ProcessCode) REFERENCES dbo.WmsProcess (ProcessCode),
        CONSTRAINT FK_WmsOrderImportSettings_OrderType FOREIGN KEY (OrderTypeCode) REFERENCES dbo.WmsOrderType (OrderTypeCode),
        CONSTRAINT FK_WmsOrderImportSettings_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode),
        CONSTRAINT FK_WmsOrderImportSettings_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, WarehouseCode),
        CONSTRAINT FK_WmsOrderImportSettings_CurrAccType FOREIGN KEY (CurrAccTypeCode) REFERENCES dbo.WmsCurrAccType (CurrAccTypeCode),
        CONSTRAINT FK_WmsOrderImportSettings_Currency FOREIGN KEY (DefaultCurrencyCode) REFERENCES dbo.WmsCurrency (CurrencyCode),
        CONSTRAINT FK_WmsOrderImportSettings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderImportSettings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsOrderImportSettings_CompanyId ON dbo.WmsOrderImportSettings (CompanyId, IsActive);
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   İŞLEM GÜNLÜĞÜ (tüm WMS modülleri için ortak)

   Sipariş aktarımı, fatura, stok, iade gibi her modül hata ve uyarılarını aynı tabloya yazar;
   modül ModuleCode ile ayrılır, kayda sebep olan belge Nebim'deki gibi ApplicationCode +
   ApplicationId ile bağlanır. Böylece her modül için ayrı log tablosu açılmaz.
   Kayıtlar işin transaction'ı dışında yazılır: belge geri alınsa bile hata izi kalır.
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsOperationModule', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOperationModule
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOperationModule PRIMARY KEY DEFAULT NEWID(),
        ModuleCode          NVARCHAR(30)     NOT NULL,   -- ORDERIMPORT, ORDERSYNC, INVOICE, STOCK, CLAIM, PRODUCT, CUSTOMER, PICKING
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOperationModule_ModuleCode UNIQUE (ModuleCode),
        CONSTRAINT FK_WmsOperationModule_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOperationModule_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsOperationModuleDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOperationModuleDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOperationModuleDesc PRIMARY KEY DEFAULT NEWID(),
        ModuleCode          NVARCHAR(30)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ModuleDescription   NVARCHAR(100)    NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOperationModuleDesc UNIQUE (ModuleCode, LangCode),
        CONSTRAINT FK_WmsOperationModuleDesc_Module FOREIGN KEY (ModuleCode) REFERENCES dbo.WmsOperationModule (ModuleCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOperationModuleDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOperationModuleDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsLogSeverity', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsLogSeverity
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsLogSeverity PRIMARY KEY DEFAULT NEWID(),
        SeverityCode        TINYINT          NOT NULL,   -- 1 Bilgi, 2 Uyarı, 3 Hata
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsLogSeverity_SeverityCode UNIQUE (SeverityCode),
        CONSTRAINT FK_WmsLogSeverity_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsLogSeverity_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsLogSeverityDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsLogSeverityDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsLogSeverityDesc PRIMARY KEY DEFAULT NEWID(),
        SeverityCode        TINYINT          NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        SeverityDescription NVARCHAR(100)    NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsLogSeverityDesc UNIQUE (SeverityCode, LangCode),
        CONSTRAINT FK_WmsLogSeverityDesc_Severity FOREIGN KEY (SeverityCode) REFERENCES dbo.WmsLogSeverity (SeverityCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsLogSeverityDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsLogSeverityDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsOperationLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOperationLogs
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOperationLogs PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ModuleCode          NVARCHAR(30)     NOT NULL,   -- hangi modül: ORDERIMPORT, INVOICE, STOCK ...
        SeverityCode        TINYINT          NOT NULL DEFAULT 2,
        Phase               NVARCHAR(30)     NULL,       -- modül içindeki adım: Fetch, Mapping, Geography, Customer, Item, Order, Line, Payment, Cargo
        Code                NVARCHAR(50)     NULL,       -- MAPPING_CREATED, MAPPING_MISSING, GEO_CREATED, ITEM_MISSING, IMPORT_FAILED ...
        Message             NVARCHAR(1000)   NOT NULL,
        Detail              NVARCHAR(MAX)    NULL,       -- exception türü + stacktrace
        -- Kaydı doğuran belge (Nebim ApplicationCode / ApplicationID deseni): Order, Invoice, Stock, Claim ...
        ApplicationCode     NVARCHAR(10)     NULL,
        ApplicationId       UNIQUEIDENTIFIER NULL,
        ExtensionCode       NVARCHAR(50)     NULL,       -- dbo.ExtensionDefinitions (Code); dış kaynaklı işlerde
        CompanyExtensionId  UNIQUEIDENTIFIER NULL,
        InboxId             UNIQUEIDENTIFIER NULL,       -- ham kaydın gelen kutusu satırı
        ExternalReference   NVARCHAR(100)    NULL,       -- sağlayıcıdaki paket / sipariş / fatura anahtarı
        DurationMs          BIGINT           NULL,
        OccurredDate        DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_WmsOperationLogs_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOperationLogs_Module FOREIGN KEY (ModuleCode) REFERENCES dbo.WmsOperationModule (ModuleCode),
        CONSTRAINT FK_WmsOperationLogs_Severity FOREIGN KEY (SeverityCode) REFERENCES dbo.WmsLogSeverity (SeverityCode),
        CONSTRAINT FK_WmsOperationLogs_Extension FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions (Code),
        CONSTRAINT FK_WmsOperationLogs_Inbox FOREIGN KEY (InboxId) REFERENCES dbo.WmsIntegrationInbox (Id),
        CONSTRAINT FK_WmsOperationLogs_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOperationLogs_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsOperationLogs_Company_Date ON dbo.WmsOperationLogs (CompanyId, ModuleCode, OccurredDate DESC);
    CREATE INDEX IX_WmsOperationLogs_Severity ON dbo.WmsOperationLogs (CompanyId, SeverityCode, OccurredDate DESC);
    CREATE INDEX IX_WmsOperationLogs_Application ON dbo.WmsOperationLogs (ApplicationCode, ApplicationId) WHERE ApplicationId IS NOT NULL;
    CREATE INDEX IX_WmsOperationLogs_External ON dbo.WmsOperationLogs (CompanyId, ExternalReference) WHERE ExternalReference IS NOT NULL;
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   WMS AYARLARI (kategori → tanım → şirket değeri)

   Ayarın kendisi koda gömülmez: hangi ayarın var olduğu WmsSettingDefinitions'ta, şirketin verdiği
   değer WmsCompanySettings'te durur. Yeni ayar eklemek satır eklemektir; uygulama yeniden derlenmez.
   Değer okunurken sıra: şirket değeri → tanımdaki DefaultValue.

   Sipariş aktarımının tipli ayarları (süreç kodu, ofis/depo, müşteri kuralları) ayrı ve FK'lı
   WmsOrderImportSettings tablosundadır; burası modül bağımsız, serbest anahtar/değer ayarlarıdır.
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.WmsSettingCategories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsSettingCategories
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsSettingCategories PRIMARY KEY DEFAULT NEWID(),
        CategoryCode        NVARCHAR(30)     NOT NULL,   -- ORDER, STOCK, PICKING, INVOICE, INTEGRATION, GENERAL
        ModuleCode          NVARCHAR(30)     NULL,       -- kategorinin bağlı olduğu modül (dbo.WmsOperationModule)
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsSettingCategories_CategoryCode UNIQUE (CategoryCode),
        CONSTRAINT FK_WmsSettingCategories_Module FOREIGN KEY (ModuleCode) REFERENCES dbo.WmsOperationModule (ModuleCode),
        CONSTRAINT FK_WmsSettingCategories_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsSettingCategories_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsSettingCategoryDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsSettingCategoryDesc
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsSettingCategoryDesc PRIMARY KEY DEFAULT NEWID(),
        CategoryCode        NVARCHAR(30)     NOT NULL,
        LangCode            NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CategoryDescription NVARCHAR(150)    NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsSettingCategoryDesc UNIQUE (CategoryCode, LangCode),
        CONSTRAINT FK_WmsSettingCategoryDesc_Category FOREIGN KEY (CategoryCode) REFERENCES dbo.WmsSettingCategories (CategoryCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsSettingCategoryDesc_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsSettingCategoryDesc_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Ayarın ne olduğu: anahtarı, tipi, varsayılanı ve doğrulama kuralları. Tüm şirketler için ortaktır.
IF OBJECT_ID(N'dbo.WmsSettingDefinitions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsSettingDefinitions
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsSettingDefinitions PRIMARY KEY DEFAULT NEWID(),
        CategoryCode        NVARCHAR(30)     NOT NULL,
        SettingKey          NVARCHAR(100)    NOT NULL,   -- ör. Order.AutoApprove, Picking.MaxLinesPerBasket
        DisplayName         NVARCHAR(150)    NOT NULL,
        Description         NVARCHAR(500)    NULL,
        DataType            NVARCHAR(20)     NOT NULL DEFAULT N'string',  -- string, int, decimal, bool, date, select
        InputType           NVARCHAR(40)     NOT NULL DEFAULT N'text',    -- text, number, switch, select, date, textarea
        IsRequired          BIT              NOT NULL DEFAULT 0,
        DefaultValue        NVARCHAR(1000)   NULL,       -- şirket değeri yoksa bu kullanılır
        MinValue            DECIMAL(18,4)    NULL,       -- sayısal tipler için alt sınır
        MaxValue            DECIMAL(18,4)    NULL,
        ValidationRegex     NVARCHAR(300)    NULL,       -- metin tipleri için kalıp
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsSettingDefinitions_SettingKey UNIQUE (SettingKey),
        CONSTRAINT CK_WmsSettingDefinitions_DataType CHECK (DataType IN (N'string', N'int', N'decimal', N'bool', N'date', N'select')),
        CONSTRAINT FK_WmsSettingDefinitions_Category FOREIGN KEY (CategoryCode) REFERENCES dbo.WmsSettingCategories (CategoryCode),
        CONSTRAINT FK_WmsSettingDefinitions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsSettingDefinitions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsSettingDefinitions_Category ON dbo.WmsSettingDefinitions (CategoryCode, IsActive, SortOrder);
END
GO

-- "select" tipli ayarların seçenekleri; seçenek listesi de koda gömülmez.
IF OBJECT_ID(N'dbo.WmsSettingDefinitionOptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsSettingDefinitionOptions
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsSettingDefinitionOptions PRIMARY KEY DEFAULT NEWID(),
        SettingKey          NVARCHAR(100)    NOT NULL,
        OptionValue         NVARCHAR(100)    NOT NULL,
        OptionLabel         NVARCHAR(150)    NOT NULL,
        SortOrder           INT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsSettingDefinitionOptions UNIQUE (SettingKey, OptionValue),
        CONSTRAINT FK_WmsSettingDefinitionOptions_Definition FOREIGN KEY (SettingKey) REFERENCES dbo.WmsSettingDefinitions (SettingKey) ON DELETE CASCADE,
        CONSTRAINT FK_WmsSettingDefinitionOptions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsSettingDefinitionOptions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Şirketin verdiği değer. Satır yoksa tanımdaki DefaultValue geçerlidir.
IF OBJECT_ID(N'dbo.WmsCompanySettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCompanySettings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCompanySettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        SettingKey          NVARCHAR(100)    NOT NULL,
        Value               NVARCHAR(4000)   NOT NULL,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCompanySettings UNIQUE (CompanyId, SettingKey),
        CONSTRAINT FK_WmsCompanySettings_Definition FOREIGN KEY (SettingKey) REFERENCES dbo.WmsSettingDefinitions (SettingKey),
        CONSTRAINT FK_WmsCompanySettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsCompanySettings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsCompanySettings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Mağaza bağları. Kolonlar kendi tablolarında tanımlıdır; FK'lar mağaza tablosu açıldıktan sonra kurulur.
IF OBJECT_ID(N'dbo.FK_WmsWarehouses_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsWarehouses ADD CONSTRAINT FK_WmsWarehouses_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsOrders_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsOrders ADD CONSTRAINT FK_WmsOrders_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsInvoices_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsInvoices ADD CONSTRAINT FK_WmsInvoices_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsInnerHeaders_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsInnerHeaders ADD CONSTRAINT FK_WmsInnerHeaders_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsStock_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsStock ADD CONSTRAINT FK_WmsStock_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsShelfStock_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsShelfStock ADD CONSTRAINT FK_WmsShelfStock_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsShelfCounts_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsShelfCounts ADD CONSTRAINT FK_WmsShelfCounts_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
GO
IF OBJECT_ID(N'dbo.FK_WmsPickings_Stores', N'F') IS NULL
    ALTER TABLE dbo.WmsPickings ADD CONSTRAINT FK_WmsPickings_Stores
        FOREIGN KEY (CompanyId, StoreCode) REFERENCES dbo.WmsStores (CompanyId, StoreCode);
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
        CONSTRAINT FK_WmsReserves_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsShipments_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsShipments_ShippingPostalAddress FOREIGN KEY (ShippingPostalAddressId) REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
        CONSTRAINT FK_WmsShipments_BillingPostalAddress FOREIGN KEY (BillingPostalAddressId) REFERENCES dbo.WmsCurrAccPostalAddresses (PostalAddressId),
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
        IsActive                 BIT              NOT NULL DEFAULT 1,
        CreatedUserId            UNIQUEIDENTIFIER NOT NULL,
        CreatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId        UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate              DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentTypes_PaymentTypeCode UNIQUE (PaymentTypeCode)
    );
END
GO

-- Ödeme tipi adı dillere göre (Nebim bsPaymentTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsPaymentTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentTypeDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentTypeDesc PRIMARY KEY DEFAULT NEWID(),
        PaymentTypeCode         TINYINT          NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        PaymentTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentTypeDesc UNIQUE (PaymentTypeCode, LangCode),
        CONSTRAINT FK_WmsPaymentTypeDesc_PaymentTypes FOREIGN KEY (PaymentTypeCode) REFERENCES dbo.WmsPaymentTypes (PaymentTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsPaymentTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        IsActive                           BIT              NOT NULL DEFAULT 1,
        CreatedUserId                      UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                  UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCreditCardPaymentTypes_CreditCardPaymentTypeCode UNIQUE (CreditCardPaymentTypeCode)
    );
END
GO

-- Kredi kartı işlem tipi adı dillere göre (Nebim bsCreditCardPaymentTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsCreditCardPaymentTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCreditCardPaymentTypeDesc
    (
        Id                                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCreditCardPaymentTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CreditCardPaymentTypeCode         TINYINT          NOT NULL,
        LangCode                          NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CreditCardPaymentTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId                     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                 UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCreditCardPaymentTypeDesc UNIQUE (CreditCardPaymentTypeCode, LangCode),
        CONSTRAINT FK_WmsCreditCardPaymentTypeDesc_CreditCardPaymentTypes FOREIGN KEY (CreditCardPaymentTypeCode) REFERENCES dbo.WmsCreditCardPaymentTypes (CreditCardPaymentTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCreditCardPaymentTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        IsActive                   BIT              NOT NULL DEFAULT 1,
        CreatedUserId              UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId          UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCashTransTypes_CashTransTypeCode UNIQUE (CashTransTypeCode)
    );
END
GO

-- Kasa işlem tipi adı dillere göre (Nebim bsCashTransTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsCashTransTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCashTransTypeDesc
    (
        Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCashTransTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CashTransTypeCode         TINYINT          NOT NULL,
        LangCode                  NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CashTransTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId             UNIQUEIDENTIFIER NOT NULL,
        CreatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId         UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCashTransTypeDesc UNIQUE (CashTransTypeCode, LangCode),
        CONSTRAINT FK_WmsCashTransTypeDesc_CashTransTypes FOREIGN KEY (CashTransTypeCode) REFERENCES dbo.WmsCashTransTypes (CashTransTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCashTransTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        IsActive                   BIT              NOT NULL DEFAULT 1,
        CreatedUserId              UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId          UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBankTransTypes_BankTransTypeCode UNIQUE (BankTransTypeCode)
    );
END
GO

-- Banka işlem tipi adı dillere göre (Nebim bsBankTransTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsBankTransTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBankTransTypeDesc
    (
        Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBankTransTypeDesc PRIMARY KEY DEFAULT NEWID(),
        BankTransTypeCode         TINYINT          NOT NULL,
        LangCode                  NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BankTransTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId             UNIQUEIDENTIFIER NOT NULL,
        CreatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId         UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBankTransTypeDesc UNIQUE (BankTransTypeCode, LangCode),
        CONSTRAINT FK_WmsBankTransTypeDesc_BankTransTypes FOREIGN KEY (BankTransTypeCode) REFERENCES dbo.WmsBankTransTypes (BankTransTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsBankTransTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        IsActive               BIT              NOT NULL DEFAULT 1,
        CreatedUserId          UNIQUEIDENTIFIER NOT NULL,
        CreatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId      UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate            DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDebitTypes_DebitTypeCode UNIQUE (DebitTypeCode)
    );
END
GO

-- Dekont tipi adı dillere göre (Nebim bsDebitTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsDebitTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDebitTypeDesc
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDebitTypeDesc PRIMARY KEY DEFAULT NEWID(),
        DebitTypeCode         TINYINT          NOT NULL,
        LangCode              NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        DebitTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDebitTypeDesc UNIQUE (DebitTypeCode, LangCode),
        CONSTRAINT FK_WmsDebitTypeDesc_DebitTypes FOREIGN KEY (DebitTypeCode) REFERENCES dbo.WmsDebitTypes (DebitTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDebitTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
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
        CONSTRAINT FK_WmsCreditCardPayments_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsCreditCardPaymentLines_BankCurrAcc FOREIGN KEY (CompanyId, BankCurrAccTypeCode, BankCurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsCashTransactions_CashCurrAcc FOREIGN KEY (CompanyId, CashCurrAccTypeCode, CashCurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsCashTransactionLines_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsBankTransactionLines_BankCurrAcc FOREIGN KEY (CompanyId, BankCurrAccTypeCode, BankCurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
        CONSTRAINT FK_WmsBankTransactionLines_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsDebits_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsPayments_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
        CONSTRAINT FK_WmsCurrAccBook_CurrAcc FOREIGN KEY (CompanyId, CurrAccTypeCode, CurrAccCode) REFERENCES dbo.WmsCurrAcc (CompanyId, CurrAccTypeCode, CurrAccCode),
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
IF OBJECT_ID(N'dbo.FK_WmsCurrAcc_BasePrice', N'F') IS NULL
    ALTER TABLE dbo.WmsCurrAcc ADD CONSTRAINT FK_WmsCurrAcc_BasePrice
        FOREIGN KEY (BasePriceCode) REFERENCES dbo.WmsBasePrice (BasePriceCode);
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
   BAŞLANGIÇ VERİLERİ

   Audit kolonları NOT NULL olduğu için başlangıç verisi de bir kullanıcıya yazılır:
   dbo.Users'taki en eski kullanıcı "sistem kullanıcısı" kabul edilir. Kullanıcı yoksa
   script durur — önce uygulamadan bir kullanıcı açılmalıdır.

   Bu bölüm tek batch'tir (GO yok): @SystemUserId tüm MERGE'lerde kullanılır.
   ═══════════════════════════════════════════════════════════════════════ */

DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 u.Id FROM dbo.Users u ORDER BY u.CreatedDate, u.Id);
IF @SystemUserId IS NULL
BEGIN
    RAISERROR(N'Başlangıç verisi yazılamadı: dbo.Users boş. WMS kayıtlarının sahibi olacak en az bir kullanıcı gerekir.', 16, 1);
    SET NOEXEC ON;
END

-- Diller (Nebim cdDataLanguage ile aynı kodlar). Açıklama kayıtları ve cari bu kodlara bağlıdır: önce bunlar yazılır.
MERGE dbo.WmsDataLanguage AS target
USING (VALUES
    (N'TR', 1), (N'EN', 0), (N'DE', 0), (N'FR', 0), (N'RU', 0), (N'AR', 0)
) AS source (DataLanguageCode, IsRequired)
ON target.DataLanguageCode = source.DataLanguageCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, DataLanguageCode, IsRequired) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.DataLanguageCode, source.IsRequired);

MERGE dbo.WmsDataLanguageDesc AS target
USING (VALUES
    (N'TR', N'TR', N'Türkçe'), (N'EN', N'TR', N'İngilizce'), (N'DE', N'TR', N'Almanca'),
    (N'FR', N'TR', N'Fransızca'), (N'RU', N'TR', N'Rusça'), (N'AR', N'TR', N'Arapça'),
    (N'TR', N'EN', N'Turkish'), (N'EN', N'EN', N'English'), (N'DE', N'EN', N'German'),
    (N'FR', N'EN', N'French'), (N'RU', N'EN', N'Russian'), (N'AR', N'EN', N'Arabic')
) AS source (DataLanguageCode, LangCode, DataLanguageDescription)
ON target.DataLanguageCode = source.DataLanguageCode AND target.LangCode = source.LangCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, DataLanguageCode, LangCode, DataLanguageDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.DataLanguageCode, source.LangCode, source.DataLanguageDescription);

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, WarehouseTypeCode, WarehouseTypeDescription) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.WarehouseTypeCode, source.WarehouseTypeDescription);

-- Her şirket için varsayılan ofis ve depo. Sipariş/fatura/iade ofis ve depo olmadan açılamaz,
-- bu yüzden kurulumda her şirkete bir merkez ofis + merkez depo tanımlanır.
MERGE dbo.WmsOffices AS target
USING (SELECT c.Id AS CompanyId, N'M' AS OfficeCode FROM dbo.Companies c) AS source
ON target.CompanyId = source.CompanyId AND target.OfficeCode = source.OfficeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CompanyId, OfficeCode, IsActive)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CompanyId, source.OfficeCode, 1);

INSERT INTO dbo.WmsOfficeDesc (CompanyId, OfficeCode, LangCode, OfficeDescription, CreatedUserId, LastUpdatedUserId)
SELECT o.CompanyId, o.OfficeCode, N'TR', N'Merkez Ofis', @SystemUserId, @SystemUserId
FROM dbo.WmsOffices o
WHERE o.OfficeCode = N'M'
  AND NOT EXISTS (SELECT 1 FROM dbo.WmsOfficeDesc d WHERE d.CompanyId = o.CompanyId AND d.OfficeCode = o.OfficeCode AND d.LangCode = N'TR');

-- Depo kodu cari kodu / sipariş numarasıyla aynı desendedir: 1-{WarehouseTypeCode}-{sıra}.
-- Kurulumdaki merkez depo bu yüzden 1-1-1'dir; sıra numarası aşağıda WmsCodeSequences'e yazılır.
MERGE dbo.WmsWarehouses AS target
USING (SELECT o.CompanyId, o.OfficeCode, N'1-1-1' AS WarehouseCode
       FROM dbo.WmsOffices o WHERE o.OfficeCode = N'M') AS source
ON target.CompanyId = source.CompanyId AND target.WarehouseCode = source.WarehouseCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CompanyId, OfficeCode, WarehouseCode, WarehouseTypeCode, IsDefault, IsActive)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CompanyId, source.OfficeCode, source.WarehouseCode, 1, 1, 1);

INSERT INTO dbo.WmsWarehouseDesc (CompanyId, WarehouseCode, LangCode, WarehouseDescription, CreatedUserId, LastUpdatedUserId)
SELECT w.CompanyId, w.WarehouseCode, N'TR', N'Merkez Depo', @SystemUserId, @SystemUserId
FROM dbo.WmsWarehouses w
WHERE w.WarehouseCode = N'1-1-1'
  AND NOT EXISTS (SELECT 1 FROM dbo.WmsWarehouseDesc d WHERE d.CompanyId = w.CompanyId AND d.WarehouseCode = w.WarehouseCode AND d.LangCode = N'TR');

-- Merkez depo 1. sırayı kullandı; bir sonraki depo 1-1-2 olarak açılsın.
MERGE dbo.WmsCodeSequences AS target
USING (SELECT w.CompanyId, N'Warehouse-1' AS SequenceCode FROM dbo.WmsWarehouses w WHERE w.WarehouseCode = N'1-1-1') AS source
ON target.CompanyId = source.CompanyId AND target.SequenceCode = source.SequenceCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CompanyId, SequenceCode, LastNumber)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CompanyId, source.SequenceCode, 1);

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CurrencyCode) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CurrencyCode);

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CurrencyCode, LangCode, CurrencyDescription) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CurrencyCode, N'TR', source.CurrencyDescription);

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, PaymentMethodCode) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.PaymentMethodCode);

-- Sağlayıcının ham ödeme yöntemi eşleme tablosunda yoksa bu kelimelerle otomatik eşlenir;
-- hiçbiri tutmazsa ham değerden yeni bir yöntem kodu açılır (bkz. WmsOrderImportSettings.IsCreateMissingMapping).
UPDATE dbo.WmsPaymentMethod SET MatchKeywords = N'cash,cod,cashondelivery,payondelivery,kapidaodeme,kapida', IsCashOnDelivery = 1
WHERE PaymentMethodCode = N'CASH' AND MatchKeywords IS NULL;
UPDATE dbo.WmsPaymentMethod SET MatchKeywords = N'anticip,prepaid,paidinadvance,transfer,wiretransfer,eft,havale,moneyorder,banktransfer,onlinepayment,creditcard,card,kredikarti'
WHERE PaymentMethodCode = N'ANTICIP' AND MatchKeywords IS NULL;
UPDATE dbo.WmsPaymentMethod SET MatchKeywords = N'nopay,free,giftcard,none,odemeyok'
WHERE PaymentMethodCode = N'NOPAY' AND MatchKeywords IS NULL;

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, PaymentMethodCode, LangCode, PaymentMethodDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.PaymentMethodCode, source.LangCode, source.PaymentMethodDescription);

-- Sevk yöntemleri ve açıklamaları Nebim cdShipmentMethod / cdShipmentMethodDesc ile aynıdır.
MERGE dbo.WmsShipmentMethod AS target
USING (VALUES (N'1'), (N'2'), (N'3')) AS source (ShipmentMethodCode)
ON target.ShipmentMethodCode = source.ShipmentMethodCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ShipmentMethodCode) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ShipmentMethodCode);

MERGE dbo.WmsShipmentMethodDesc AS target
USING (VALUES
    (N'1', N'Anında Teslim'),
    (N'2', N'Kargo Şirketi İle'),
    (N'3', N'Teslimatçı İle')
) AS source (ShipmentMethodCode, ShipmentMethodDescription)
ON target.ShipmentMethodCode = source.ShipmentMethodCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ShipmentMethodCode, LangCode, ShipmentMethodDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ShipmentMethodCode, N'TR', source.ShipmentMethodDescription);

MERGE dbo.WmsCurrAccType AS target
USING (VALUES (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS source (CurrAccTypeCode)
ON target.CurrAccTypeCode = source.CurrAccTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CurrAccTypeCode) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CurrAccTypeCode);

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CurrAccTypeCode, LangCode, CurrAccTypeDescription) VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CurrAccTypeCode, N'TR', source.CurrAccTypeDescription);

INSERT INTO dbo.WmsCommunicationTypes (CommunicationTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'E-posta'), (2, N'Cep Telefonu'), (3, N'Sabit Telefon'), (4, N'Faks'), (5, N'Web Sitesi')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCommunicationTypes t WHERE t.CommunicationTypeCode = s.Code);
INSERT INTO dbo.WmsCommunicationTypeDesc (CommunicationTypeCode, LangCode, CommunicationTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'E-posta'), (2, N'Cep Telefonu'), (3, N'Sabit Telefon'), (4, N'Faks'), (5, N'Web Sitesi')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCommunicationTypeDesc d WHERE d.CommunicationTypeCode = s.Code AND d.LangCode = N'TR');

INSERT INTO dbo.WmsItemTypes (ItemTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Ürün'), (2, N'Malzeme'), (3, N'Karma Koli'), (4, N'Hizmet')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemTypes t WHERE t.ItemTypeCode = s.Code);
INSERT INTO dbo.WmsItemTypeDesc (ItemTypeCode, LangCode, ItemTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Ürün'), (2, N'Malzeme'), (3, N'Karma Koli'), (4, N'Hizmet')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemTypeDesc d WHERE d.ItemTypeCode = s.Code AND d.LangCode = N'TR');

INSERT INTO dbo.WmsItemBarcodeTypes (BarcodeTypeCode, BarcodeLength, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.Extra, @SystemUserId, @SystemUserId
FROM (VALUES (N'EAN13', N'EAN-13', 13), (N'EAN8', N'EAN-8', 8), (N'UPC', N'UPC-A', 12), (N'CODE128', N'Code 128', NULL),
             (N'INTERNAL', N'Dahili Barkod', NULL), (N'MARKET', N'Pazaryeri Barkodu', NULL)) s (Code, Name, Extra)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemBarcodeTypes t WHERE t.BarcodeTypeCode = s.Code);
INSERT INTO dbo.WmsItemBarcodeTypeDesc (BarcodeTypeCode, LangCode, BarcodeTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (N'EAN13', N'EAN-13', 13), (N'EAN8', N'EAN-8', 8), (N'UPC', N'UPC-A', 12), (N'CODE128', N'Code 128', NULL),
             (N'INTERNAL', N'Dahili Barkod', NULL), (N'MARKET', N'Pazaryeri Barkodu', NULL)) s (Code, Name, Extra)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsItemBarcodeTypeDesc d WHERE d.BarcodeTypeCode = s.Code AND d.LangCode = N'TR');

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, PickingTypeCode, PickingTypeDescription, Direction)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.PickingTypeCode, source.PickingTypeDescription, source.Direction);

MERGE dbo.WmsShelfCountTypes AS target
USING (VALUES
    (N'FULL',  N'Genel Sayım', 0),
    (N'SHELF', N'Raf Sayımı',  0),
    (N'BLIND', N'Kör Sayım',   1)
) AS source (ShelfCountTypeCode, ShelfCountTypeDescription, IsBlind)
ON target.ShelfCountTypeCode = source.ShelfCountTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ShelfCountTypeCode, ShelfCountTypeDescription, IsBlind)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ShelfCountTypeCode, source.ShelfCountTypeDescription, source.IsBlind);

-- Sipariş türleri (Nebim bsOrderType / bsOrderTypeDesc).
MERGE dbo.WmsOrderType AS target
USING (VALUES (1), (3)) AS source (OrderTypeCode)
ON target.OrderTypeCode = source.OrderTypeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, OrderTypeCode, IsActive)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.OrderTypeCode, 1);

MERGE dbo.WmsOrderTypeDesc AS target
USING (VALUES
    (1, N'Alınan Sipariş'),
    (3, N'Verilen Sipariş')
) AS source (OrderTypeCode, OrderTypeDescription)
ON target.OrderTypeCode = source.OrderTypeCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, OrderTypeCode, LangCode, OrderTypeDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.OrderTypeCode, N'TR', source.OrderTypeDescription);

-- Süreç kodları (Nebim bsProcess / bsProcessDesc). TransTypeCode: 1 Giriş, 2 Çıkış, 3 Dahili.
MERGE dbo.WmsProcess AS target
USING (VALUES
    (N'BP',    1, 0), (N'CP',  1, 1), (N'EP',  1, 0), (N'FAP', 1, 1), (N'IP',  1, 0),
    (N'CS',    2, 0), (N'DS',  2, 0), (N'ES',  2, 0), (N'EXS', 2, 0), (N'FAS', 2, 1),
    (N'R',     2, 0), (N'RI',  2, 0), (N'RSD', 2, 0), (N'SS',  2, 0), (N'WS',  2, 0),
    (N'RFS',   3, 0), (N'S',   3, 0)
) AS source (ProcessCode, TransTypeCode, IsOutOfCosting)
ON target.ProcessCode = source.ProcessCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ProcessCode, TransTypeCode, IsOutOfCosting, IsActive)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ProcessCode, source.TransTypeCode, source.IsOutOfCosting, 1);

MERGE dbo.WmsProcessDesc AS target
USING (VALUES
    (N'BP',  N'Toptan Alış'),            (N'CP',  N'Konsinye Alış'),
    (N'EP',  N'Masraf Alış'),            (N'FAP', N'Sabit Kıymet Alış'),
    (N'IP',  N'İthalat'),                (N'CS',  N'Konsinye Satış'),
    (N'DS',  N'Bayi Satış'),             (N'ES',  N'İhracat'),
    (N'EXS', N'Masraf Satış'),           (N'FAS', N'Sabit Kıymet Satışı'),
    (N'R',   N'Peşin Satış'),            (N'RI',  N'Taksitli Satış'),
    (N'RSD', N'Perakende Sonra Teslim'), (N'SS',  N'Servis Satış'),
    (N'WS',  N'Toptan Satış'),           (N'RFS', N'Mağazadan Ürün Talep'),
    (N'S',   N'Mağazaya Transfer')
) AS source (ProcessCode, ProcessDescription)
ON target.ProcessCode = source.ProcessCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ProcessCode, LangCode, ProcessDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ProcessCode, N'TR', source.ProcessDescription);

-- Sipariş durumları (WmsOrders.StatusCode). Yeni durum eklemek için satır eklemek yeterlidir.
-- MatchKeywords: sağlayıcının ham durumu eşleme tablosunda yoksa bu kelimelerle otomatik eşlenir
-- (ör. ikas "READY_FOR_SHIPMENT" → 4 Paketlendi). Yeni sağlayıcı için kod değişmez, kelime eklenir.
MERGE dbo.WmsOrderStatus AS target
USING (VALUES
    (0, N'new,created,pending,unfulfilled,awaiting,waiting,receivedorder,yeni', 1, 0, 10),
    (1, N'approved,confirmed,accepted,processing,inprogress,onaylandi', 1, 0, 20),
    (2, N'picking,preparing,inpicking,toplaniyor', 1, 0, 30),
    (3, N'picked,readytopack,toplandi', 1, 0, 40),
    (4, N'packed,packaging,readyforshipment,readytoship,invoiced,paketlendi', 1, 0, 50),
    (5, N'shipped,shipment,intransit,dispatched,attransfercenter,kargoda,kargoyaverildi', 0, 0, 60),
    (6, N'delivered,fulfilled,completed,teslim,teslimedildi', 0, 1, 70),
    (7, N'cancelled,canceled,cancel,unsupplied,rejected,iptal', 0, 1, 80),
    (8, N'returned,refunded,refund,return,claim,iade', 0, 1, 90)
) AS source (StatusCode, MatchKeywords, IsPickable, IsClosed, SortOrder)
ON target.StatusCode = source.StatusCode
WHEN MATCHED AND target.MatchKeywords IS NULL THEN
    UPDATE SET MatchKeywords = source.MatchKeywords
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, StatusCode, MatchKeywords, IsPickable, IsClosed, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.StatusCode, source.MatchKeywords, source.IsPickable, source.IsClosed, source.SortOrder);

MERGE dbo.WmsOrderStatusDesc AS target
USING (VALUES
    (0, N'Yeni'), (1, N'Onaylandı'), (2, N'Toplanıyor'), (3, N'Toplandı'), (4, N'Paketlendi'),
    (5, N'Kargoda'), (6, N'Teslim Edildi'), (7, N'İptal'), (8, N'İade')
) AS source (StatusCode, StatusDescription)
ON target.StatusCode = source.StatusCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, StatusCode, LangCode, StatusDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.StatusCode, N'TR', source.StatusDescription);

-- İade durumları (WmsClaims.StatusCode). Ara taşıma durumları (1, 2, 3) pasiftir: iade talebi
-- yalnızca Kabul (4) veya Red (5) ile sonuçlanır; pazaryeri eşlemeleri bozulmasın diye satırlar durur.
MERGE dbo.WmsClaimStatus AS target
USING (VALUES
    (0, N'created,new,opened,olustu', 0, 1, 10),
    (1, N'intransit,shipped,onway,yolda', 0, 0, 20),
    (2, N'received,arrived,delivered,depoyaulasti', 0, 0, 30),
    (3, N'inanalysis,waitinginaction,analyzing,kontrol', 0, 0, 40),
    (4, N'accepted,approved,resolved,kabul', 1, 1, 50),
    (5, N'rejected,declined,unresolved,red', 1, 1, 60),
    (9, N'cancelled,canceled,iptal', 1, 1, 90)
) AS source (StatusCode, MatchKeywords, IsClosed, IsActive, SortOrder)
ON target.StatusCode = source.StatusCode
WHEN MATCHED AND target.MatchKeywords IS NULL THEN
    UPDATE SET MatchKeywords = source.MatchKeywords
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, StatusCode, MatchKeywords, IsClosed, IsActive, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.StatusCode, source.MatchKeywords, source.IsClosed, source.IsActive, source.SortOrder);

MERGE dbo.WmsClaimStatusDesc AS target
USING (VALUES
    (0, N'Oluştu'), (1, N'Yolda'), (2, N'Depoya Ulaştı'), (3, N'Kontrol Edildi'),
    (4, N'Kabul'), (5, N'Red'), (9, N'İptal')
) AS source (StatusCode, StatusDescription)
ON target.StatusCode = source.StatusCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, StatusCode, LangCode, StatusDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.StatusCode, N'TR', source.StatusDescription);

-- Sipariş takip ekranı ayar tanımları (değerler şirket bazında WmsOrderTrackingSettings'tedir).
MERGE dbo.WmsOrderTrackingSettingDefinitions AS target
USING (VALUES
    (N'brand_name',         N'Marka Adı',            N'Doğrulama ekranında gösterilen ad; boşsa şirketin adı kullanılır.', N'string', N'text',   0, 10),
    (N'logo_url',           N'Logo Adresi',          N'Doğrulama ekranında gösterilen logonun URL''si.',                    N'string', N'url',    0, 20),
    (N'sms_extension_code', N'SMS Sağlayıcı Kodu',   N'Doğrulama SMS''ini gönderecek extension kodu (netgsm, telsam).',     N'string', N'select', 0, 30),
    (N'return_shipping_day_limit', N'İade Gönderim Süresi (gün)', N'İade talebinden sonra paketin kargoya verilmesi için tanınan gün sayısı.', N'int', N'number', 0, N'7', 40),
    (N'return_claim_valid_day_limit', N'Talep Geçerlilik Süresi (gün)', N'İade talebinin geçerli kalacağı gün sayısı; müşteriye gösterilen son tarih bundan hesaplanır.', N'int', N'number', 0, N'15', 45)
) AS source (SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
ON target.SettingKey = source.SettingKey
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.SettingKey, source.DisplayName, source.Description,
            source.DataType, source.InputType, source.IsRequired, source.DefaultValue, source.SortOrder);

-- İade sebepleri: her şirkete varsayılan katalog açılır; şirket sonradan kendi sebeplerini ekler.
MERGE dbo.WmsReturnReasons AS target
USING (
    SELECT c.Id AS CompanyId, r.ReturnCode, r.ReturnReasonDescription, r.SortOrder
    FROM dbo.Companies AS c
    CROSS JOIN (VALUES
        (N'BEDEN',     N'Beden / Ölçü Uymadı',            10),
        (N'RENK',      N'Renk Beklenenden Farklı',        20),
        (N'BEGENMEDI', N'Beğenmedi / Vazgeçti',           30),
        (N'KALITE',    N'Kalite Beklentiyi Karşılamadı',  40),
        (N'FARKLI',    N'Yanlış / Farklı Ürün Gönderildi',50),
        (N'EKSIK',     N'Eksik Ürün veya Parça',          60),
        (N'HATALI',    N'Ürün Hatalı / Defolu',           70),
        (N'HASARLI',   N'Kargoda Hasar Gördü',            80),
        (N'GECTESLIM', N'Geç Teslimat',                   90),
        (N'DIGER',     N'Diğer',                          99)
    ) AS r(ReturnCode, ReturnReasonDescription, SortOrder)
) AS source
ON target.CompanyId = source.CompanyId AND target.ReturnCode = source.ReturnCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CompanyId, ReturnCode, ReturnReasonDescription, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CompanyId, source.ReturnCode,
            source.ReturnReasonDescription, source.SortOrder);

-- İade paketi teslim alınınca yapılacak işlem: varsayılan seçenekler (tüm şirketler için ortak).
MERGE dbo.WmsAfterReturnClaimActions AS target
USING (VALUES
    (N'REFUND',   N'Kredi kartıma para iadesi yapılmasını istiyorum.',  10),
    (N'GIFTCARD', N'Hediye çeki / mağaza puanı olarak iade edilsin.',   20),
    (N'EXCHANGE', N'Ürünü farklı bir beden ile değiştirmek istiyorum.', 30)
) AS source (ActionCode, ActionDescription, SortOrder)
ON target.ActionCode = source.ActionCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ActionCode, ActionDescription, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ActionCode,
            source.ActionDescription, source.SortOrder);

-- Trendyol paket durumları → WMS durumu (diğer sağlayıcılar aynı şekilde eklenir).
MERGE dbo.WmsOrderStatusMappings AS target
USING (VALUES
    (N'trendyol', N'Created',     0),
    (N'trendyol', N'Picking',     2),
    (N'trendyol', N'Invoiced',    4),
    (N'trendyol', N'Shipped',     5),
    (N'trendyol', N'Delivered',   6),
    (N'trendyol', N'UnDelivered', 5),
    (N'trendyol', N'Cancelled',   7),
    (N'trendyol', N'UnSupplied',  7),
    (N'trendyol', N'Returned',    8)
) AS source (SourceProvider, SourceStatus, StatusCode)
ON target.SourceProvider = source.SourceProvider AND target.SourceStatus = source.SourceStatus
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SourceProvider, SourceStatus, StatusCode)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.SourceProvider, source.SourceStatus, source.StatusCode);

-- Trendyol iade durumları → WMS iade durumu.
MERGE dbo.WmsClaimStatusMappings AS target
USING (VALUES
    (N'trendyol', N'Created',          0),
    (N'trendyol', N'WaitingInAction',  1),
    (N'trendyol', N'InAnalysis',       3),
    (N'trendyol', N'Accepted',         4),
    (N'trendyol', N'Rejected',         5),
    (N'trendyol', N'Cancelled',        9)
) AS source (SourceProvider, SourceStatus, StatusCode)
ON target.SourceProvider = source.SourceProvider AND target.SourceStatus = source.SourceStatus
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SourceProvider, SourceStatus, StatusCode)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.SourceProvider, source.SourceStatus, source.StatusCode);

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, InnerProcessCode, TransTypeCode, IsStockAffecting)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.InnerProcessCode, source.TransTypeCode, source.IsStockAffecting);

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
    INSERT (Id, CreatedUserId, LastUpdatedUserId, InnerProcessCode, LangCode, InnerProcessDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.InnerProcessCode, N'TR', source.InnerProcessDescription);

-- İşlem günlüğü modülleri: yeni bir modül log yazacaksa buraya satır eklenir, kod değişmez.
MERGE dbo.WmsOperationModule AS target
USING (VALUES
    (N'ORDERIMPORT'), (N'ORDERSYNC'), (N'ORDER'), (N'INVOICE'), (N'STOCK'),
    (N'CLAIM'), (N'PRODUCT'), (N'CUSTOMER'), (N'PICKING'), (N'INNER')
) AS source (ModuleCode)
ON target.ModuleCode = source.ModuleCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ModuleCode)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ModuleCode);

MERGE dbo.WmsOperationModuleDesc AS target
USING (VALUES
    (N'ORDERIMPORT', N'Sipariş Aktarımı'),
    (N'ORDERSYNC',   N'Sipariş Senkronizasyonu'),
    (N'ORDER',       N'Sipariş'),
    (N'INVOICE',     N'Fatura'),
    (N'STOCK',       N'Stok'),
    (N'CLAIM',       N'İade'),
    (N'PRODUCT',     N'Ürün'),
    (N'CUSTOMER',    N'Müşteri'),
    (N'PICKING',     N'Toplama'),
    (N'INNER',       N'İç Sevk')
) AS source (ModuleCode, ModuleDescription)
ON target.ModuleCode = source.ModuleCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, ModuleCode, LangCode, ModuleDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ModuleCode, N'TR', source.ModuleDescription);

MERGE dbo.WmsLogSeverity AS target
USING (VALUES (1), (2), (3)) AS source (SeverityCode)
ON target.SeverityCode = source.SeverityCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SeverityCode)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.SeverityCode);

MERGE dbo.WmsLogSeverityDesc AS target
USING (VALUES (1, N'Bilgi'), (2, N'Uyarı'), (3, N'Hata')) AS source (SeverityCode, SeverityDescription)
ON target.SeverityCode = source.SeverityCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SeverityCode, LangCode, SeverityDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.SeverityCode, N'TR', source.SeverityDescription);

-- WMS ayar kategorileri ve ilk tanımlar. Yeni ayar eklemek = buraya satır eklemek.
MERGE dbo.WmsSettingCategories AS target
USING (VALUES
    (N'GENERAL',     NULL,          10),
    (N'ORDER',       N'ORDER',      20),
    (N'STOCK',       N'STOCK',      30),
    (N'PICKING',     N'PICKING',    40),
    (N'INVOICE',     N'INVOICE',    50),
    (N'INTEGRATION', N'ORDERSYNC',  60)
) AS source (CategoryCode, ModuleCode, SortOrder)
ON target.CategoryCode = source.CategoryCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CategoryCode, ModuleCode, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CategoryCode, source.ModuleCode, source.SortOrder);

MERGE dbo.WmsSettingCategoryDesc AS target
USING (VALUES
    (N'GENERAL',     N'Genel'),
    (N'ORDER',       N'Sipariş'),
    (N'STOCK',       N'Stok'),
    (N'PICKING',     N'Toplama'),
    (N'INVOICE',     N'Fatura'),
    (N'INTEGRATION', N'Entegrasyon')
) AS source (CategoryCode, CategoryDescription)
ON target.CategoryCode = source.CategoryCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CategoryCode, LangCode, CategoryDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CategoryCode, N'TR', source.CategoryDescription);

MERGE dbo.WmsSettingDefinitions AS target
USING (VALUES
    (N'GENERAL', N'General.LangCode',              N'Varsayılan dil',                  N'Açıklama tablolarında kullanılacak dil kodu.',                          N'string',  N'text',   N'TR',   NULL, NULL, 10),
    (N'GENERAL', N'General.DecimalScale',          N'Tutar ondalık basamağı',          N'Ekranlarda gösterilecek ondalık basamak sayısı.',                       N'int',     N'number', N'2',    0,    6,    20),
    (N'ORDER',   N'Order.AutoApproveOnImport',     N'Aktarımda siparişi onayla',       N'Aktarılan sipariş "Yeni" yerine "Onaylandı" durumunda açılır.',         N'bool',    N'switch', N'false', NULL, NULL, 10),
    (N'ORDER',   N'Order.AllowNegativeStock',      N'Stoksuz sipariş kabul et',        N'Stok yetersizken de sipariş toplama emrine alınabilir.',                N'bool',    N'switch', N'false', NULL, NULL, 20),
    (N'STOCK',   N'Stock.CountVarianceTolerance',  N'Sayım fark toleransı (%)',        N'Bu oranın altındaki sayım farkı uyarı üretmez.',                        N'decimal', N'number', N'1',    0,    100,  10),
    (N'PICKING', N'Picking.MaxLinesPerBasket',     N'Sepet başına en fazla satır',     N'Bir toplama sepetine konulabilecek en fazla satır sayısı.',             N'int',     N'number', N'50',   1,    1000, 10),
    (N'INVOICE', N'Invoice.AutoCreateOnShipment',  N'Sevkiyatta fatura oluştur',       N'Sipariş kargoya verildiğinde fatura belgesi otomatik açılır.',          N'bool',    N'switch', N'false', NULL, NULL, 10),
    (N'INTEGRATION', N'ItemImport.ColorVariantKeywords', N'Renk varyant tipi anahtar kelimeleri', N'Ürün aktarımında adı bu kelimelerden birini içeren varyant tipi (virgüllü) renk sayılır.',  N'string', N'text', N'renk,color,colour',        NULL, NULL, 10),
    (N'INTEGRATION', N'ItemImport.SizeVariantKeywords',  N'Beden varyant tipi anahtar kelimeleri', N'Ürün aktarımında adı bu kelimelerden birini içeren varyant tipi (virgüllü) beden sayılır.', N'string', N'text', N'beden,size,numara,olcu',   NULL, NULL, 20),
    (N'STOCK',       N'Stock.ReturnWarehouseCode',       N'İade deposu',                         N'İade kabul edilen ürünün girdiği depo.',                                                     N'string', N'text', NULL, NULL, NULL, 20),
    (N'STOCK',       N'Stock.DefectWarehouseCode',       N'Defolu deposu',                       N'Defolu çıkan ürünün ayrıldığı depo.',                                                        N'string', N'text', NULL, NULL, NULL, 30)
) AS source (CategoryCode, SettingKey, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
ON target.SettingKey = source.SettingKey
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CategoryCode, SettingKey, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CategoryCode, source.SettingKey, source.DisplayName, source.Description,
            source.DataType, source.InputType, source.DefaultValue, source.MinValue, source.MaxValue, source.SortOrder);

-- Her şirkete bir "şirket geneli" sipariş aktarım ayarı satırı (ExtensionCode NULL) açılır.
-- Mağazaya özel davranış gerektiğinde ExtensionCode dolu ikinci bir satır eklenir, o satır bunu ezer.
-- Ofis/depo şirketin varsayılan deposundan gelir.
MERGE dbo.WmsOrderImportSettings AS target
USING (
    SELECT w.CompanyId, w.OfficeCode, w.WarehouseCode
    FROM (
        SELECT w.CompanyId, w.OfficeCode, w.WarehouseCode,
               ROW_NUMBER() OVER (PARTITION BY w.CompanyId ORDER BY w.IsDefault DESC, w.WarehouseCode) AS RowNo
        FROM dbo.WmsWarehouses w
        WHERE w.IsActive = 1
    ) w
    WHERE w.RowNo = 1
) AS source
ON target.CompanyId = source.CompanyId AND target.ExtensionCode IS NULL
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId,
            CompanyId, ExtensionCode, IsActive,
            ProcessCode, OrderTypeCode, OfficeCode, WarehouseCode,
            CurrAccTypeCode, IsNewCurrAccPerOrder, IsMatchCurrAccByExternalId, IsMatchCurrAccByEmail,
            DefaultCurrencyCode)
    VALUES (NEWID(), @SystemUserId, @SystemUserId,
            source.CompanyId, NULL, 1,
            N'RSD',                 -- perakende sonra teslim; sipariş numarası 1-RSD-{sıra}
            1,                      -- alınan sipariş
            source.OfficeCode, source.WarehouseCode,
            4,                      -- perakende müşteri
            0,                      -- her siparişte yeni müşteri kartı açılmaz
            1, 1,                   -- müşteri eşleştirme: sağlayıcı kimliği → e-posta
            N'TRY');

/* ═══════════════════════════════════════════════════════════════════════
   TANIM KAYITLARI

   Kodlar Nebim ile aynıdır. Şirkete ait tanımlar ofisi olan her şirkete yazılır; var olan kayıt değişmez.
   ═══════════════════════════════════════════════════════════════════════ */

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
INSERT INTO dbo.WmsPaymentTypes (PaymentTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Nakit'), (2, N'Kredi Kartı'), (3, N'Hediye Kartı'), (4, N'Havale / EFT'), (5, N'İade Sebebi İle Kapama'), (6, N'Para Üstü'), (7, N'Kredi Çeki'),
             (8, N'Personel Borcuna Kaydetme'), (9, N'Erken Ödeme İndirimi'), (10, N'Alacak Seneti'), (20, N'Alacak Çeki'), (40, N'Borç Seneti'), (50, N'Borç Çeki'),
             (60, N'Sipariş Taksit İadesi Farkı'), (61, N'Fazla Ödemeden Doğan Fark'), (62, N'Avans İle Kapama'), (63, N'Kabul Edilebilir Eksik Ödeme'), (70, N'Diğer')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsPaymentTypes t WHERE t.PaymentTypeCode = s.Code);
INSERT INTO dbo.WmsPaymentTypeDesc (PaymentTypeCode, LangCode, PaymentTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Nakit'), (2, N'Kredi Kartı'), (3, N'Hediye Kartı'), (4, N'Havale / EFT'), (5, N'İade Sebebi İle Kapama'), (6, N'Para Üstü'), (7, N'Kredi Çeki'),
             (8, N'Personel Borcuna Kaydetme'), (9, N'Erken Ödeme İndirimi'), (10, N'Alacak Seneti'), (20, N'Alacak Çeki'), (40, N'Borç Seneti'), (50, N'Borç Çeki'),
             (60, N'Sipariş Taksit İadesi Farkı'), (61, N'Fazla Ödemeden Doğan Fark'), (62, N'Avans İle Kapama'), (63, N'Kabul Edilebilir Eksik Ödeme'), (70, N'Diğer')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsPaymentTypeDesc d WHERE d.PaymentTypeCode = s.Code AND d.LangCode = N'TR');

INSERT INTO dbo.WmsCreditCardPaymentTypes (CreditCardPaymentTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Ödeme'), (2, N'Ödeme İadesi'), (3, N'Alınan Ödeme'), (4, N'Alınan Ödeme İadesi')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCreditCardPaymentTypes t WHERE t.CreditCardPaymentTypeCode = s.Code);
INSERT INTO dbo.WmsCreditCardPaymentTypeDesc (CreditCardPaymentTypeCode, LangCode, CreditCardPaymentTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Ödeme'), (2, N'Ödeme İadesi'), (3, N'Alınan Ödeme'), (4, N'Alınan Ödeme İadesi')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCreditCardPaymentTypeDesc d WHERE d.CreditCardPaymentTypeCode = s.Code AND d.LangCode = N'TR');

INSERT INTO dbo.WmsCashTransTypes (CashTransTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Tahsil'), (2, N'Tediye'), (3, N'Kasalar Arası Virman'), (4, N'Personel'), (5, N'Para Üstü'), (8, N'Kur Farkı'), (10, N'Devir')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCashTransTypes t WHERE t.CashTransTypeCode = s.Code);
INSERT INTO dbo.WmsCashTransTypeDesc (CashTransTypeCode, LangCode, CashTransTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Tahsil'), (2, N'Tediye'), (3, N'Kasalar Arası Virman'), (4, N'Personel'), (5, N'Para Üstü'), (8, N'Kur Farkı'), (10, N'Devir')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsCashTransTypeDesc d WHERE d.CashTransTypeCode = s.Code AND d.LangCode = N'TR');

INSERT INTO dbo.WmsBankTransTypes (BankTransTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Açılış'), (2, N'Para Yatırma / Çekme'), (3, N'Virman'), (4, N'Gelen Havale / EFT'), (5, N'Gönderilen Havale / EFT'), (6, N'Personel'),
             (9, N'Kur Farkı'), (10, N'Şirket Kartı İle Ödeme'), (11, N'Şirket Kartına Ödeme')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsBankTransTypes t WHERE t.BankTransTypeCode = s.Code);
INSERT INTO dbo.WmsBankTransTypeDesc (BankTransTypeCode, LangCode, BankTransTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Açılış'), (2, N'Para Yatırma / Çekme'), (3, N'Virman'), (4, N'Gelen Havale / EFT'), (5, N'Gönderilen Havale / EFT'), (6, N'Personel'),
             (9, N'Kur Farkı'), (10, N'Şirket Kartı İle Ödeme'), (11, N'Şirket Kartına Ödeme')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsBankTransTypeDesc d WHERE d.BankTransTypeCode = s.Code AND d.LangCode = N'TR');

INSERT INTO dbo.WmsDebitTypes (DebitTypeCode, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Diğer'), (2, N'Fatura'), (3, N'İade Fatura'), (4, N'Geri Ödeme'), (5, N'Virman'), (6, N'Erken Ödeme İskontosu'), (7, N'Erken Ödeme İskontosu İadesi'),
             (8, N'Kabul Edilebilir Eksik Ödeme Kapatması'), (9, N'Sipariş'), (10, N'İptal Edilen Sipariş'), (11, N'Avukat / İcra')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsDebitTypes t WHERE t.DebitTypeCode = s.Code);
INSERT INTO dbo.WmsDebitTypeDesc (DebitTypeCode, LangCode, DebitTypeDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, N'TR', s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (1, N'Diğer'), (2, N'Fatura'), (3, N'İade Fatura'), (4, N'Geri Ödeme'), (5, N'Virman'), (6, N'Erken Ödeme İskontosu'), (7, N'Erken Ödeme İskontosu İadesi'),
             (8, N'Kabul Edilebilir Eksik Ödeme Kapatması'), (9, N'Sipariş'), (10, N'İptal Edilen Sipariş'), (11, N'Avukat / İcra')) s (Code, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsDebitTypeDesc d WHERE d.DebitTypeCode = s.Code AND d.LangCode = N'TR');

GO

/* ═══════════════════════════════════════════════════════════════════════
   DİL BAĞLANTILARI

   Nebim'deki gibi her LangCode kolonu ve carinin dili (DataLanguageCode) WmsDataLanguage'a bağlıdır.
   Başlangıç dilleri yazıldıktan sonra kurulur. Yeni açıklama tablosu açılınca buraya da bir satır eklenir.
   ═══════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.FK_WmsBasePriceDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsBasePriceDesc ADD CONSTRAINT FK_WmsBasePriceDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsBatchDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsBatchDesc ADD CONSTRAINT FK_WmsBatchDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCityDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCityDesc ADD CONSTRAINT FK_WmsCityDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsColorDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsColorDesc ADD CONSTRAINT FK_WmsColorDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCountryDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCountryDesc ADD CONSTRAINT FK_WmsCountryDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCurrAccAttributeDesc ADD CONSTRAINT FK_WmsCurrAccAttributeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCurrAccAttributeTypeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCurrAccAttributeTypeDesc ADD CONSTRAINT FK_WmsCurrAccAttributeTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCurrAccDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCurrAccDesc ADD CONSTRAINT FK_WmsCurrAccDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCurrAccTypeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCurrAccTypeDesc ADD CONSTRAINT FK_WmsCurrAccTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCurrencyDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCurrencyDesc ADD CONSTRAINT FK_WmsCurrencyDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsDeliveryCompanyDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsDeliveryCompanyDesc ADD CONSTRAINT FK_WmsDeliveryCompanyDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsDistrictDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsDistrictDesc ADD CONSTRAINT FK_WmsDistrictDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsInnerProcessDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsInnerProcessDesc ADD CONSTRAINT FK_WmsInnerProcessDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsItemAttributeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsItemAttributeDesc ADD CONSTRAINT FK_WmsItemAttributeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsItemAttributeTypeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsItemAttributeTypeDesc ADD CONSTRAINT FK_WmsItemAttributeTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsItemDescriptions_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsItemDescriptions ADD CONSTRAINT FK_WmsItemDescriptions_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsItemDim1Desc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsItemDim1Desc ADD CONSTRAINT FK_WmsItemDim1Desc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsItemDimTypeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsItemDimTypeDesc ADD CONSTRAINT FK_WmsItemDimTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsItemTaxGrDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsItemTaxGrDesc ADD CONSTRAINT FK_WmsItemTaxGrDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsItemTestTypeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsItemTestTypeDesc ADD CONSTRAINT FK_WmsItemTestTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsLogSeverityDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsLogSeverityDesc ADD CONSTRAINT FK_WmsLogSeverityDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsOperationModuleDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsOperationModuleDesc ADD CONSTRAINT FK_WmsOperationModuleDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsOrderStatusDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsOrderStatusDesc ADD CONSTRAINT FK_WmsOrderStatusDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsOrderTypeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsOrderTypeDesc ADD CONSTRAINT FK_WmsOrderTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsPaymentMethodDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsPaymentMethodDesc ADD CONSTRAINT FK_WmsPaymentMethodDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsProcessDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsProcessDesc ADD CONSTRAINT FK_WmsProcessDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsProcessFlowDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsProcessFlowDesc ADD CONSTRAINT FK_WmsProcessFlowDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsProductHierarchyLevelDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsProductHierarchyLevelDesc ADD CONSTRAINT FK_WmsProductHierarchyLevelDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsProductHierarchyLevelNames_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsProductHierarchyLevelNames ADD CONSTRAINT FK_WmsProductHierarchyLevelNames_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsProductTypeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsProductTypeDesc ADD CONSTRAINT FK_WmsProductTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsScrapReasonDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsScrapReasonDesc ADD CONSTRAINT FK_WmsScrapReasonDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsSettingCategoryDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsSettingCategoryDesc ADD CONSTRAINT FK_WmsSettingCategoryDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsShipmentMethodDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsShipmentMethodDesc ADD CONSTRAINT FK_WmsShipmentMethodDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsStateDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsStateDesc ADD CONSTRAINT FK_WmsStateDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsTaxOfficeDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsTaxOfficeDesc ADD CONSTRAINT FK_WmsTaxOfficeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsUnitOfMeasureDesc_LangCode', N'F') IS NULL
    ALTER TABLE dbo.WmsUnitOfMeasureDesc ADD CONSTRAINT FK_WmsUnitOfMeasureDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
IF OBJECT_ID(N'dbo.FK_WmsCurrAcc_DataLanguageCode', N'F') IS NULL
    ALTER TABLE dbo.WmsCurrAcc ADD CONSTRAINT FK_WmsCurrAcc_DataLanguageCode FOREIGN KEY (DataLanguageCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode);
GO

-- Guard açıksa kapat (kurulum iptal edilmişse buraya kadar hiçbir şey çalışmadı).
SET NOEXEC OFF;
GO
