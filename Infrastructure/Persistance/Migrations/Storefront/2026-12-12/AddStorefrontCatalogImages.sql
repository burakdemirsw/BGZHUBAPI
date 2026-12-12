/*
    E-Ticaret AI Asistanı (Storefront) — resimle arama: taranan ürün görselleri.

      dbo.StorefrontCatalogImages   ürünlerin taranacak / taranmış görselleri. Görselin vektörü Qdrant'tadır; oradaki kimliği
                                    bu satırın Id'sidir. Ürün senkronu (STOREFRONT_CATALOG_SYNC) görselleri sıraya yazar,
                                    STOREFRONT_IMAGE_INDEX işi tarar.
                                    StatusCode: 1 bekliyor, 2 tarandı, 3 okunamadı (yeniden denenir), 4 üründen kaldırıldı
                                    (vektörüyle silinecek).
                                    SmallImageUrl: aynı görselin sitedeki küçük kopyası; tarama onu indirir.

    Önkoşul: AddStorefrontCatalogAndKnowledge.sql.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.StorefrontCatalogImages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCatalogImages
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCatalogImages PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ExternalProductId  NVARCHAR(50)     NOT NULL,
        ImageUrl           NVARCHAR(500)    NOT NULL,
        SmallImageUrl      NVARCHAR(500)    NULL,
        SortOrder          INT              NOT NULL CONSTRAINT DF_StorefrontCatalogImages_SortOrder DEFAULT 0,
        StatusCode         TINYINT          NOT NULL CONSTRAINT DF_StorefrontCatalogImages_StatusCode DEFAULT 1,
        AttemptCount       INT              NOT NULL CONSTRAINT DF_StorefrontCatalogImages_AttemptCount DEFAULT 0,
        NextAttemptDate    DATETIME2        NULL,
        ModelVersion       NVARCHAR(50)     NULL,
        IndexedDate        DATETIME2        NULL,
        LastErrorMessage   NVARCHAR(500)    NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCatalogImages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCatalogImages_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCatalogImages_Image UNIQUE (CompanyExtensionId, ExternalProductId, ImageUrl),
        CONSTRAINT CK_StorefrontCatalogImages_Status CHECK (StatusCode IN (1, 2, 3, 4)),
        CONSTRAINT FK_StorefrontCatalogImages_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
    CREATE INDEX IX_StorefrontCatalogImages_Status ON dbo.StorefrontCatalogImages (CompanyExtensionId, StatusCode)
        INCLUDE (ExternalProductId, SortOrder, ModelVersion, AttemptCount, NextAttemptDate);
END
GO

IF COL_LENGTH(N'dbo.StorefrontCatalogImages', N'SmallImageUrl') IS NULL
    ALTER TABLE dbo.StorefrontCatalogImages ADD SmallImageUrl NVARCHAR(500) NULL;
GO
