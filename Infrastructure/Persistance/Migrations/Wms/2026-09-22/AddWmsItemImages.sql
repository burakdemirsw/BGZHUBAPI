/* ═══════════════════════════════════════════════════════════════════════
   Ürün görselleri (ürün + renk + beden + parti) — kurulu veritabanını günceller.
   Tablo tanımı CreateWmsDatabase.sql ile aynıdır. Varyanttaki eski görsel (WmsItemVariants.ImageUrl)
   yeni tabloya taşınır ve kolon kaldırılır: görselin tek kaynağı WmsItemImages'tır.
   İdempotenttir. Çalıştırma: sqlcmd -f 65001, ardından CreateWmsViews.sql (view'lar yeni tabloyu okur).
   ═══════════════════════════════════════════════════════════════════════ */

SET NOCOUNT ON;
-- Filtreli index (UX_WmsItemImages_Default) olan tabloya yazmak için gereklidir; sqlcmd varsayılanı OFF'tur.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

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
        IsDefault           BIT              NOT NULL DEFAULT 0,
        IsActive            BIT              NOT NULL DEFAULT 1,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemImages UNIQUE (CompanyId, ItemCode, ColorCode, ItemDim1Code, BatchCode, SortOrder),
        CONSTRAINT FK_WmsItemImages_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemImages_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsItemImages_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsItemImages_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsItemImages_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsItemImages_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsItemImages_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE UNIQUE INDEX UX_WmsItemImages_Default ON dbo.WmsItemImages (CompanyId, ItemCode, ColorCode, ItemDim1Code, BatchCode) WHERE IsDefault = 1;
END
GO

-- Varyant görselleri varyantın renk + beden anahtarıyla, kapak görseli olarak taşınır.
IF COL_LENGTH(N'dbo.WmsItemVariants', N'ImageUrl') IS NOT NULL
BEGIN
    EXEC (N'
    INSERT dbo.WmsItemImages (Id, CompanyId, ItemCode, ColorCode, ItemDim1Code, BatchCode, SortOrder, ImageUrl, IsDefault, IsActive,
                              CreatedUserId, CreatedDate, LastUpdatedUserId, UpdatedDate)
    SELECT NEWID(), v.CompanyId, v.ItemCode, v.ColorCode, v.ItemDim1Code, NULL, 1, v.ImageUrl, 1, 1,
           v.CreatedUserId, v.CreatedDate, v.LastUpdatedUserId, v.UpdatedDate
    FROM dbo.WmsItemVariants v
    WHERE NULLIF(LTRIM(RTRIM(v.ImageUrl)), N'''') IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM dbo.WmsItemImages m
          WHERE m.CompanyId = v.CompanyId AND m.ItemCode = v.ItemCode AND m.BatchCode IS NULL
            AND (m.ColorCode = v.ColorCode OR (m.ColorCode IS NULL AND v.ColorCode IS NULL))
            AND (m.ItemDim1Code = v.ItemDim1Code OR (m.ItemDim1Code IS NULL AND v.ItemDim1Code IS NULL)));

    ALTER TABLE dbo.WmsItemVariants DROP COLUMN ImageUrl;');
END
GO
