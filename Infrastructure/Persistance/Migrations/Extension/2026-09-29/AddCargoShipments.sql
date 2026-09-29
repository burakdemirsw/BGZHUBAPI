/*
    dbo.CargoShipments: kargo firmasında açılmış gönderiler.

    Neden yeni tablo:
      - dbo.CargoLogs her denemeyi (başarılı/hatalı) ham istek/cevabıyla tutuyordu; ham HTTP kaydı
        zaten dbo.ExtensionRequestLogs'ta olduğu için aynı veri iki yerde duruyordu.
      - Bu tablo log değil belge kaydıdır: bir satır = firmada gerçekten oluşmuş bir gönderi.
        Başarısız denemeler satır açmaz, iptal yeni satır açmaz — mevcut satır işaretlenir.

    Tekillik: (CompanyId, ReferenceId) — referans numarası dbo.CargoReferenceNumbers üretecinden gelir.

    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.CargoShipments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CargoShipments
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CargoShipments PRIMARY KEY,
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        ExtensionId       UNIQUEIDENTIFIER NOT NULL,
        OrderNumber       NVARCHAR(100)    NULL,
        ReferenceId       NVARCHAR(100)    NOT NULL,
        IsReturn          BIT              NOT NULL CONSTRAINT DF_CargoShipments_IsReturn DEFAULT (0),
        TrackingNumber    NVARCHAR(100)    NULL,
        TrackingUrl       NVARCHAR(500)    NULL,
        BarcodeZplCode    NVARCHAR(MAX)    NULL,
        PackagingType     INT              NOT NULL CONSTRAINT DF_CargoShipments_PackagingType DEFAULT (3),
        PaymentType       INT              NOT NULL CONSTRAINT DF_CargoShipments_PaymentType DEFAULT (1),
        IsCashOnDelivery  BIT              NOT NULL CONSTRAINT DF_CargoShipments_IsCashOnDelivery DEFAULT (0),
        CodAmount         DECIMAL(18, 2)   NOT NULL CONSTRAINT DF_CargoShipments_CodAmount DEFAULT (0),
        PieceCount        INT              NOT NULL CONSTRAINT DF_CargoShipments_PieceCount DEFAULT (1),
        Desi              INT              NOT NULL CONSTRAINT DF_CargoShipments_Desi DEFAULT (0),
        Kg                INT              NOT NULL CONSTRAINT DF_CargoShipments_Kg DEFAULT (0),
        IsCancelled       BIT              NOT NULL CONSTRAINT DF_CargoShipments_IsCancelled DEFAULT (0),
        CancelledDate     DATETIME2(7)     NULL,
        CreatedDate       DATETIME2(7)     NOT NULL,
        UpdatedDate       DATETIME2(7)     NOT NULL,

        CONSTRAINT FK_CargoShipments_Companies
            FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_CargoShipments_ExtensionDefinitions
            FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions (Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_CargoShipments_Company_ReferenceId' AND object_id = OBJECT_ID(N'dbo.CargoShipments'))
    CREATE UNIQUE INDEX UQ_CargoShipments_Company_ReferenceId
        ON dbo.CargoShipments (CompanyId, ReferenceId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_CargoShipments_Company_OrderNumber' AND object_id = OBJECT_ID(N'dbo.CargoShipments'))
    CREATE INDEX idx_CargoShipments_Company_OrderNumber
        ON dbo.CargoShipments (CompanyId, OrderNumber);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_CargoShipments_Extension_IsCancelled_CreatedDate' AND object_id = OBJECT_ID(N'dbo.CargoShipments'))
    CREATE INDEX idx_CargoShipments_Extension_IsCancelled_CreatedDate
        ON dbo.CargoShipments (ExtensionId, IsCancelled, CreatedDate);
GO

-- Eski log tabloları: kod artık yazmıyor, ham çağrı kaydı ExtensionRequestLogs'ta.
IF OBJECT_ID(N'dbo.CargoLogs', N'U') IS NOT NULL
    DROP TABLE dbo.CargoLogs;
GO

IF OBJECT_ID(N'dbo.CargoLogOperations', N'U') IS NOT NULL
    DROP TABLE dbo.CargoLogOperations;
GO
