/*
    Dil tablosu (Nebim cdDataLanguage / cdDataLanguageDesc) ve bağlantıları: açıklama tablolarının LangCode kolonu
    (35 tablo) ve carinin dili (WmsCurrAcc.DataLanguageCode) WmsDataLanguage'a bağlanır. Nebim'de bu kolonların hepsi
    cdDataLanguage'a bağlıdır; bizde dil tablosu yoktu, kolonlara herhangi bir kod yazılabiliyordu.

    Nerede çalışır: ana veritabanında (BgzHub) bu hâliyle; açık firma veritabanlarında tools/company-db/Update-CompanyDatabases.ps1
    aynı script'i "Wms" önekini atarak çalıştırır. Dil tablosu ortak tanımdır (CompanyId yok): ana veritabanında durur, firma
    veritabanında kopyası bulunur.

    - Yalnız ekler: var olan kolon ve kayıt değişmez. İdempotenttir. Bugün kullanılan dil kodları yalnız TR ve EN'dir.
    - Yeni tablolardan dbo.Users / dbo.Companies'e yabancı anahtar kurulmaz (API CLAUDE.md 5.8).
    - Tablolar ve bağlantılar CreateWmsDatabase.sql'deki tanımla aynıdır.
*/
USE BgzHub;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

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

-- ── Diller (Nebim cdDataLanguage ile aynı kodlar; Türkçe açıklaması zorunlu dil) ──
-- Firma veritabanında dbo.Users yoktur: yeni tanımların sahibi var olan tanımların sahibidir.
DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 t.CreatedUserId FROM dbo.WmsItemTypes t ORDER BY t.ItemTypeCode);
IF @SystemUserId IS NULL THROW 50001, N'dbo.WmsItemTypes boş: önce temel WMS tanımları yazılmalı.', 1;

INSERT INTO dbo.WmsDataLanguage (DataLanguageCode, IsRequired, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.IsRequired, @SystemUserId, @SystemUserId
FROM (VALUES (N'TR', 1), (N'EN', 0), (N'DE', 0), (N'FR', 0), (N'RU', 0), (N'AR', 0)) s (Code, IsRequired)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsDataLanguage t WHERE t.DataLanguageCode = s.Code);

INSERT INTO dbo.WmsDataLanguageDesc (DataLanguageCode, LangCode, DataLanguageDescription, CreatedUserId, LastUpdatedUserId)
SELECT s.Code, s.LangCode, s.Name, @SystemUserId, @SystemUserId
FROM (VALUES (N'TR', N'TR', N'Türkçe'), (N'EN', N'TR', N'İngilizce'), (N'DE', N'TR', N'Almanca'),
             (N'FR', N'TR', N'Fransızca'), (N'RU', N'TR', N'Rusça'), (N'AR', N'TR', N'Arapça'),
             (N'TR', N'EN', N'Turkish'), (N'EN', N'EN', N'English'), (N'DE', N'EN', N'German'),
             (N'FR', N'EN', N'French'), (N'RU', N'EN', N'Russian'), (N'AR', N'EN', N'Arabic')) s (Code, LangCode, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsDataLanguageDesc t WHERE t.DataLanguageCode = s.Code AND t.LangCode = s.LangCode);
GO

-- ── Bağlantılar: her LangCode kolonu ve carinin dili ──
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
