/*
    E-Ticaret AI Asistanı — "gelince haber ver" (ürün yeniden stoka girince ziyaretçiye SMS).

      dbo.StorefrontStockAlerts   ziyaretçinin haber beklediği ürün varyantları
                                  StatusCode: 1 bekliyor, 2 gönderiliyor, 3 gönderildi, 4 gönderilemedi, 5 süresi doldu
      dbo.StorefrontWidgets       IsStockAlertEnabled (varsayılan kapalı), StockAlertSmsCompanyExtensionId (SMS terminali)

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır; eski API'yi etkilemez. Var olan kayıtlar değişmez.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsStockAlertEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsStockAlertEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsStockAlertEnabled DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'StockAlertSmsCompanyExtensionId') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD StockAlertSmsCompanyExtensionId UNIQUEIDENTIFIER NULL;
GO

IF OBJECT_ID(N'dbo.StorefrontStockAlerts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontStockAlerts
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontStockAlerts PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        SessionId          UNIQUEIDENTIFIER NOT NULL,
        Phone              NVARCHAR(10)     NOT NULL,
        ExternalProductId  NVARCHAR(50)     NOT NULL,
        ExternalVariantId  NVARCHAR(50)     NOT NULL,
        ProductName        NVARCHAR(300)    NOT NULL,
        VariantLabel       NVARCHAR(200)    NULL,
        StatusCode         TINYINT          NOT NULL CONSTRAINT DF_StorefrontStockAlerts_StatusCode DEFAULT 1,
        CheckedDate        DATETIME2        NULL,
        NextTryDate        DATETIME2        NULL,
        TryCount           INT              NOT NULL CONSTRAINT DF_StorefrontStockAlerts_TryCount DEFAULT 0,
        SentDate           DATETIME2        NULL,
        ErrorMessage       NVARCHAR(500)    NULL,
        ExpireDate         DATETIME2        NOT NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontStockAlerts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontStockAlerts_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontStockAlerts_Status CHECK (StatusCode BETWEEN 1 AND 5),
        CONSTRAINT FK_StorefrontStockAlerts_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id)
    );
    -- Aynı numara aynı varyant için bir kez bekler
    CREATE UNIQUE INDEX UX_StorefrontStockAlerts_Waiting
        ON dbo.StorefrontStockAlerts (CompanyExtensionId, ExternalProductId, ExternalVariantId, Phone) WHERE StatusCode = 1;
    CREATE INDEX IX_StorefrontStockAlerts_Session ON dbo.StorefrontStockAlerts (SessionId);
END
GO
