/*
    RAFTAKİP cari tanımları: Nebim'in cari / döviz tanım tablolarında olup bizde olmayanlar (kullanıcı isteği, 2026-12-21).

      Nebim                         Bizde (firma veritabanında Wms öneki yok)
      cdCurrAcc                     dbo.WmsCurrAcc                       vardı
      cdCurrAccDesc                 dbo.WmsCurrAccDesc                   vardı
      cdCurrAccAttributeType        dbo.WmsCurrAccAttributeType          vardı
      cdCurrAccAttributeTypeDesc    dbo.WmsCurrAccAttributeTypeDesc      vardı
      cdCurrAccAttribute            dbo.WmsCurrAccAttribute              YENİ: özellik tipinin değerleri (Segment → A, B, C ...)
      cdCurrAccAttributeDesc        dbo.WmsCurrAccAttributeDesc          YENİ: değerin adı, dil başına (LangCode → WmsDataLanguage)
      cdCurrency                    dbo.WmsCurrency                      vardı
      cdCurrencyDesc                dbo.WmsCurrencyDesc                  vardı
      prCurrAccAttribute            dbo.WmsCurrAccAttributes             vardı; AttributeCode artık WmsCurrAccAttribute'a bağlı

    Ürün özelliklerindeki yapının aynısıdır (WmsItemAttributeType → WmsItemAttribute → WmsItemAttributes). Nebim'de özellik tipi
    kodu tinyint'tir; bizde ürün özelliklerindeki gibi metindir (NVARCHAR(30)). Nebim'in cdCurrAccAttribute.Description (serbest
    not) kolonu ürün özelliklerinde olduğu gibi alınmadı; ad Desc tablosundadır.

    Firma veritabanlarında ve şablonda çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>

    SIRA: yeni API yayınlanmadan ÖNCE ya da sonra basılabilir (eski API yeni tablolara dokunmaz; WmsCurrAccAttributes'a yazan
    servis yok). Yalnız ekler, idempotenttir. Tablolar CreateWmsDatabase.sql'deki tanımla aynıdır; dbo.Users / dbo.Companies'e
    yabancı anahtar kurulmaz (API CLAUDE.md 5.8).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.WmsCurrAccAttributeType', N'U') IS NULL OR OBJECT_ID(N'dbo.WmsDataLanguage', N'U') IS NULL
BEGIN
    RAISERROR(N'İptal edildi: bu script firma veritabanına ve şablona basılır (Update-CompanyDatabases.ps1).', 16, 1);
    SET NOEXEC ON;
END
GO

/* ── Cari özellik değerleri (Nebim cdCurrAccAttribute) ─────────────────────────────────────────── */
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
        CONSTRAINT FK_WmsCurrAccAttribute_Type FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode) REFERENCES dbo.WmsCurrAccAttributeType (CompanyId, CurrAccTypeCode, AttributeTypeCode) ON DELETE CASCADE
    );
END
GO

/* ── Cari özellik değerinin adı, dil başına (Nebim cdCurrAccAttributeDesc) ─────────────────────── */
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
        CONSTRAINT FK_WmsCurrAccAttributeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

/* ── Carinin özellik değeri artık tanımlı değere bağlı (Nebim prCurrAccAttribute.AttributeCode) ──── */
-- AttributeCode boş bırakılabilir (serbest değer AttributeValue'da); doluysa WmsCurrAccAttribute'ta bulunmalıdır.
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_WmsCurrAccAttributes_Attribute')
    ALTER TABLE dbo.WmsCurrAccAttributes ADD CONSTRAINT FK_WmsCurrAccAttributes_Attribute FOREIGN KEY (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode) REFERENCES dbo.WmsCurrAccAttribute (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WmsCurrAccAttributes_Attribute' AND object_id = OBJECT_ID(N'dbo.WmsCurrAccAttributes'))
    CREATE INDEX IX_WmsCurrAccAttributes_Attribute ON dbo.WmsCurrAccAttributes (CompanyId, CurrAccTypeCode, AttributeTypeCode, AttributeCode);
GO

SET NOEXEC OFF;
GO
