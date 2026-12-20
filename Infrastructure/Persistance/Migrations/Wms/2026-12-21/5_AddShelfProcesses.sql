/*
    RAFTAKİP → Raf Takip: raf fişleri (Raf Takip panelindeki /ecza-shelf-count-list ve /ecza-shelf-count-detail'in karşılığı).

      Raf Takip                          Bizde (firma veritabanında Wms öneki yok)
      zt_Ecza_ShelfCountHeaders          dbo.WmsShelfProcesses       fişin başlığı: işlem kodu, depo, (transferde) hedef depo, açıklamalar
      zt_Ecza_ShelfCountLines            dbo.WmsShelfProcessLines    okutulan satırlar: raf, (raflar arası transferde) hedef raf, ürün, adet

    - İşlem kodları Raf Takip'tekilerdir (API WmsShelfProcessCatalog): CI Rafa Ürün Ekle, CO Raftan Ürün Çıkar, C Raf Sayımı (Komple),
      CP Raf Sayımı (Ürün Bazında), CR Raf Sıfırla, ST Raflar Arası Transfer, OCI İptal/İade/Değişim Sipariş Yerleştirme,
      SWT Mağaza Depoları Arası Transfer, S Mağaza Transfer İrsaliyesi, SR Merkeze İade.
    - PostsWarehouseStock Raf Takip'teki "Nebim'e Gönder"in karşılığıdır: açıkken rafla birlikte depo stoğu da değişir.
    - Stok yalnız stok motorundan değişir (WmsStockService); bu tablolar fişin kaydıdır, stok tablosu değildir.
    - Fiş numarası WmsCodeSequences'ten (SequenceCode 'ShelfProcess', biçim 1-RF-{sıra}).

    Firma veritabanlarında ve şablonda çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>

    SIRA: yeni API yayınlanmadan ÖNCE (raf fişi uçları bu tabloları okur). Yalnız ekler, idempotenttir. Tablolar CreateWmsDatabase.sql'deki
    tanımla aynıdır; dbo.Users / dbo.Companies'e yabancı anahtar kurulmaz (API CLAUDE.md 5.8).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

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
