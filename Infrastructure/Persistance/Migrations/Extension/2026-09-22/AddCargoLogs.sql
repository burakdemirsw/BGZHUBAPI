-- CargoLogs: kargo oluşturma/iptal denemeleri (DHL, Aras, Yurtiçi, Sürat, Hepsijet).
-- Başarılı ve hatalı her deneme bir satırdır; firma ExtensionDefinitions (Id), işlem türü CargoLogOperations (Code) ile bağlanır.
-- Ham HTTP çağrıları ayrıca ExtensionRequestLogs'a düşer; bu tablo gönderi bazında iş sonucunu tutar.
-- Script tekrar çalıştırılabilir; önceki sürümüyle (OperationCode'suz) kurulmuş tabloyu da günceller.

IF OBJECT_ID(N'dbo.CargoLogOperations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CargoLogOperations
    (
        Code NVARCHAR(20)  NOT NULL,
        Name NVARCHAR(100) NOT NULL,
        CONSTRAINT PK_CargoLogOperations PRIMARY KEY (Code)
    );
END
GO

MERGE dbo.CargoLogOperations AS target
USING (VALUES
    (N'CREATE', N'Kargo Oluşturma'),
    (N'CANCEL', N'Kargo İptal'),
    (N'RETURN_CREATE', N'İade Kargosu Oluşturma')
) AS source (Code, Name)
ON target.Code = source.Code
WHEN MATCHED AND target.Name <> source.Name THEN UPDATE SET Name = source.Name
WHEN NOT MATCHED THEN INSERT (Code, Name) VALUES (source.Code, source.Name);
GO

IF OBJECT_ID(N'dbo.CargoLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CargoLogs
    (
        Id              UNIQUEIDENTIFIER NOT NULL,
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        ExtensionId     UNIQUEIDENTIFIER NOT NULL,
        OperationCode   NVARCHAR(20)     NOT NULL,
        OrderNumber     NVARCHAR(100)    NULL,
        ReferenceId     NVARCHAR(100)    NULL,
        IsSuccess       BIT              NOT NULL,
        TrackingNumber  NVARCHAR(100)    NULL,
        ErrorCode       NVARCHAR(100)    NULL,
        ErrorMessage    NVARCHAR(2000)   NULL,
        RequestJson     NVARCHAR(MAX)    NULL,
        ResponseJson    NVARCHAR(MAX)    NULL,
        DurationMs      BIGINT           NOT NULL,
        CreatedDate     DATETIME2        NOT NULL,
        UpdatedDate     DATETIME2        NOT NULL,

        CONSTRAINT PK_CargoLogs PRIMARY KEY (Id),
        CONSTRAINT FK_CargoLogs_Companies
            FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id),
        CONSTRAINT FK_CargoLogs_ExtensionDefinitions
            FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id),
        CONSTRAINT FK_CargoLogs_CargoLogOperations
            FOREIGN KEY (OperationCode) REFERENCES dbo.CargoLogOperations(Code)
    );
END
GO

-- Önceki sürümle kurulmuş tablo: işlem kolonu yoksa ekle (mevcut satırlar oluşturma kaydıdır).
IF COL_LENGTH(N'dbo.CargoLogs', N'OperationCode') IS NULL
BEGIN
    ALTER TABLE dbo.CargoLogs ADD OperationCode NVARCHAR(20) NOT NULL
        CONSTRAINT DF_CargoLogs_OperationCode DEFAULT (N'CREATE');
    ALTER TABLE dbo.CargoLogs DROP CONSTRAINT DF_CargoLogs_OperationCode;
END
GO

IF OBJECT_ID(N'dbo.FK_CargoLogs_CargoLogOperations', N'F') IS NULL
    ALTER TABLE dbo.CargoLogs ADD CONSTRAINT FK_CargoLogs_CargoLogOperations
        FOREIGN KEY (OperationCode) REFERENCES dbo.CargoLogOperations(Code);
GO

-- İptal isteğinde sipariş numarası zorunlu değildir.
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'dbo.CargoLogs') AND name = N'OrderNumber' AND is_nullable = 0)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CargoLogs') AND name = N'idx_CargoLogs_Company_OrderNumber')
        DROP INDEX idx_CargoLogs_Company_OrderNumber ON dbo.CargoLogs;
    ALTER TABLE dbo.CargoLogs ALTER COLUMN OrderNumber NVARCHAR(100) NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CargoLogs') AND name = N'idx_CargoLogs_Company_OrderNumber')
    CREATE INDEX idx_CargoLogs_Company_OrderNumber ON dbo.CargoLogs(CompanyId, OrderNumber);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CargoLogs') AND name = N'idx_CargoLogs_Company_ReferenceId')
    CREATE INDEX idx_CargoLogs_Company_ReferenceId ON dbo.CargoLogs(CompanyId, ReferenceId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CargoLogs') AND name = N'idx_CargoLogs_Extension_IsSuccess_CreatedDate')
    CREATE INDEX idx_CargoLogs_Extension_IsSuccess_CreatedDate ON dbo.CargoLogs(ExtensionId, IsSuccess, CreatedDate);
GO
