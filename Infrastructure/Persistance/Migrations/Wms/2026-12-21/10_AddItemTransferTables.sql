/*
    RAFTAKİP ürün aktarımının sonuçları (Ürünler → Ürün Aktarımları).

    - dbo.WmsItemTransfers: siteden gelen her ürün kartının son aktarımı (aktarıldı / uyarıyla aktarıldı / aktarılamadı, neden).
      Satır başına bir ürün; ürün yeniden aktarıldıkça aynı satır güncellenir.
    - dbo.WmsItemTransferRuns: ürün aktarım servisinin mağaza başına her çalışması (okunan, yeni, güncellenen, aktarılamayan ürün).
      Ürün okunmayan tarama yazılmaz; 90 günden eski satırları API siler.

    Firma veritabanlarında çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>

    SIRA: yeni API yayınlanmadan ÖNCE (API aktarım sonucunu bu tablolara yazar; tablo yoksa aktarım sürer, yalnız sonuç yazılamaz).
    Yalnız ekler, idempotenttir. Tablolar CreateWmsDatabase.sql'deki tanımla aynıdır; dbo.Users / dbo.Companies'e yabancı anahtar
    kurulmaz (API CLAUDE.md 5.8).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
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
        CONSTRAINT UQ_WmsItemTransfers UNIQUE (CompanyId, SourceProvider, ExternalProductId)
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
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WmsItemTransferRuns_Date ON dbo.WmsItemTransferRuns (CompanyId, StartedDate DESC);
END
GO
