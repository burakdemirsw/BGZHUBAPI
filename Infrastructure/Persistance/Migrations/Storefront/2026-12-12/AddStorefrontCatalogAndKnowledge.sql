/*
    Site Chatbotu (Storefront) — 2. aşama: ürün arama dizini, mağaza bilgileri, widget'ın AI modeli.

      dbo.StorefrontCatalogProducts     e-ticaret sitesindeki ürünlerin arama dizini. Ticimax'in ürün servisinde ada göre
                                        arama yoktur; ürünler STOREFRONT_CATALOG_SYNC işiyle buraya yazılır ve sohbet
                                        ürünü SearchText üzerinden bulur. Fiyat / stok buradan gösterilmez: kart açılırken
                                        Ticimax'ten canlı okunur (MinPrice yalnız aramada fikir verir).
      dbo.StorefrontCatalogSyncStates   eklenti başına dizin senkronunun son durumu (ürün sayısı, son çalışma, hata)
      dbo.StorefrontKnowledgeEntries    şirketin sohbete verdiği ön bilgiler (kargo, iade, ödeme, beden tablosu…);
                                        aktif kayıtlar SortOrder sırasıyla AI talimatına girer
      dbo.StorefrontWidgets             + AiProviderId / AiModelId: boşsa şirketin varsayılan AI asistanının modeli.
                                        FK yoktur (Soru & Cevap'taki gibi): model pasife alınırsa servis bunu görür.

    Önkoşul: CreateStorefrontTables.sql.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'AiProviderId') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD AiProviderId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'AiModelId') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD AiModelId UNIQUEIDENTIFIER NULL;
GO

IF OBJECT_ID(N'dbo.StorefrontCatalogProducts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCatalogProducts
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCatalogProducts PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ExternalProductId  NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(300)    NOT NULL,
        Brand              NVARCHAR(150)    NULL,
        Category           NVARCHAR(200)    NULL,
        ProductUrl         NVARCHAR(500)    NULL,
        ImageUrl           NVARCHAR(500)    NULL,
        MinPrice           DECIMAL(18, 2)   NULL,
        CurrencyCode       NVARCHAR(3)      NULL,
        TotalStock         DECIMAL(18, 2)   NOT NULL CONSTRAINT DF_StorefrontCatalogProducts_TotalStock DEFAULT 0,
        SearchText         NVARCHAR(1000)   NOT NULL,
        IsActive           BIT              NOT NULL CONSTRAINT DF_StorefrontCatalogProducts_IsActive DEFAULT 1,
        LastSyncedDate     DATETIME2        NOT NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCatalogProducts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCatalogProducts_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCatalogProducts_External UNIQUE (CompanyExtensionId, ExternalProductId),
        CONSTRAINT FK_StorefrontCatalogProducts_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
    CREATE INDEX IX_StorefrontCatalogProducts_Active ON dbo.StorefrontCatalogProducts (CompanyExtensionId, IsActive) INCLUDE (TotalStock);
END
GO

IF OBJECT_ID(N'dbo.StorefrontCatalogSyncStates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCatalogSyncStates
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCatalogSyncStates PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ProductCount       INT              NOT NULL CONSTRAINT DF_StorefrontCatalogSyncStates_ProductCount DEFAULT 0,
        LastSyncedDate     DATETIME2        NULL,
        LastRunDate        DATETIME2        NULL,
        LastRunStatus      TINYINT          NULL,
        LastErrorMessage   NVARCHAR(1000)   NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCatalogSyncStates_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCatalogSyncStates_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCatalogSyncStates_Extension UNIQUE (CompanyExtensionId),
        CONSTRAINT CK_StorefrontCatalogSyncStates_Status CHECK (LastRunStatus IS NULL OR LastRunStatus IN (1, 2)),
        CONSTRAINT FK_StorefrontCatalogSyncStates_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.StorefrontKnowledgeEntries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontKnowledgeEntries
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontKnowledgeEntries PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        Title             NVARCHAR(150)    NOT NULL,
        Content           NVARCHAR(4000)   NOT NULL,
        SortOrder         INT              NOT NULL CONSTRAINT DF_StorefrontKnowledgeEntries_SortOrder DEFAULT 0,
        IsActive          BIT              NOT NULL CONSTRAINT DF_StorefrontKnowledgeEntries_IsActive DEFAULT 1,
        CreatedUserId     UNIQUEIDENTIFIER NULL,
        LastUpdatedUserId UNIQUEIDENTIFIER NULL,
        CreatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontKnowledgeEntries_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontKnowledgeEntries_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_StorefrontKnowledgeEntries_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
    CREATE INDEX IX_StorefrontKnowledgeEntries_Company ON dbo.StorefrontKnowledgeEntries (CompanyId, SortOrder);
END
GO
