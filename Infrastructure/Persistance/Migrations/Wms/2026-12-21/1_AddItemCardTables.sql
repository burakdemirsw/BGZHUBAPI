/*
    RAFTAKİP ürün kartı: fotoğrafın kaynağı ve benzer ürünler.

    - dbo.WmsItemImages.SourceProvider: siteden aktarılan fotoğrafın mağaza kodu (ticimax, ikas, shopify). Boşsa fotoğraf elle
      eklenmiştir; ürün aktarımı elle eklenen fotoğrafı silmez, sırasını ve kapağını değiştirmez. Kolon açılırken var olan satırlar
      aktarımdan geldiği için 'site' ile doldurulur (elle fotoğraf ekleme ekranı bu sürümle açılıyor); script yeniden çalışınca
      elle eklenen fotoğrafa dokunulmaz.
    - dbo.WmsItemSimilarityType: benzerlik tipleri (Benzer Ürün, Alternatif, Kombin ...). Şirketin ilk tipleri ekran ilk açıldığında API
      tarafından yazılır; bu script tip eklemez.
    - dbo.WmsItemSimilarities: benzer ürünler ara tablosu, ürün kodu bazında.

    Firma veritabanlarında çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>

    SIRA: yeni API yayınlanmadan ÖNCE (API yeni kolonu okur). Yalnız ekler, idempotenttir. Tablolar CreateWmsDatabase.sql'deki tanımla
    aynıdır; dbo.Users / dbo.Companies'e yabancı anahtar kurulmaz (API CLAUDE.md 5.8).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.WmsItemImages', N'SourceProvider') IS NULL
BEGIN
    ALTER TABLE dbo.WmsItemImages ADD SourceProvider NVARCHAR(30) NULL;

    -- Kolon yeni açıldı: bugüne kadarki fotoğrafların hepsi ürün / sipariş aktarımından geldi, aktarım onları güncellemeye devam etsin.
    -- Yalnız kolon açılırken çalışır; sonradan elle eklenen (boş kaynaklı) fotoğraf işaretlenmez.
    EXEC (N'UPDATE dbo.WmsItemImages SET SourceProvider = N''site'' WHERE SourceProvider IS NULL;');
    PRINT N'Fotoğraf kaynağı kolonu açıldı, var olan fotoğraflar aktarımdan geldi olarak işaretlendi.';
END
GO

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
        CONSTRAINT UQ_WmsItemSimilarityType UNIQUE (CompanyId, SimilarityTypeCode)
    );
END
GO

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
        CONSTRAINT FK_WmsItemSimilarities_SimilarityType FOREIGN KEY (CompanyId, SimilarityTypeCode) REFERENCES dbo.WmsItemSimilarityType (CompanyId, SimilarityTypeCode)
    );
    CREATE INDEX IX_WmsItemSimilarities_Similar ON dbo.WmsItemSimilarities (CompanyId, SimilarItemCode);
END
GO

SELECT
    CASE WHEN COL_LENGTH(N'dbo.WmsItemImages', N'SourceProvider') IS NULL THEN 0 ELSE 1 END AS ImageSourceColumn,
    CASE WHEN OBJECT_ID(N'dbo.WmsItemSimilarityType', N'U') IS NULL THEN 0 ELSE 1 END AS SimilarityTypeTable,
    CASE WHEN OBJECT_ID(N'dbo.WmsItemSimilarities', N'U') IS NULL THEN 0 ELSE 1 END AS SimilaritiesTable;
GO
