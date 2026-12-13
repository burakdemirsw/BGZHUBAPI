/*
    E-Ticaret AI Asistanı — "fiyatı düşünce haber ver" (ürünün fiyatı düşünce ziyaretçiye SMS).

      dbo.StorefrontPriceAlerts   ziyaretçinin fiyatını beklediği ürünler
                                  StatusCode: 1 bekliyor, 2 gönderiliyor, 3 gönderildi, 4 gönderilemedi, 5 süresi doldu
                                  BasePrice: istek kaydedilirken geçerli fiyat (KDV dahil); bunun altına inince haber verilir
      dbo.StorefrontWidgets       IsPriceAlertEnabled (varsayılan kapalı). SMS terminali "gelince haber ver" ile ortaktır
                                  (StockAlertSmsCompanyExtensionId)

    Önkoşul: CreateStorefrontTables.sql, AddStorefrontStockAlerts.sql. API'den önce çalıştırılır; eski API'yi etkilemez.
    Var olan kayıtlar değişmez. İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsPriceAlertEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsPriceAlertEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsPriceAlertEnabled DEFAULT 0;
GO

IF OBJECT_ID(N'dbo.StorefrontPriceAlerts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontPriceAlerts
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontPriceAlerts PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        SessionId          UNIQUEIDENTIFIER NOT NULL,
        Phone              NVARCHAR(10)     NOT NULL,
        ExternalProductId  NVARCHAR(50)     NOT NULL,
        ProductName        NVARCHAR(300)    NOT NULL,
        BasePrice          DECIMAL(18, 2)   NOT NULL,
        CurrencyCode       NVARCHAR(10)     NOT NULL,
        SentPrice          DECIMAL(18, 2)   NULL,
        StatusCode         TINYINT          NOT NULL CONSTRAINT DF_StorefrontPriceAlerts_StatusCode DEFAULT 1,
        CheckedDate        DATETIME2        NULL,
        NextTryDate        DATETIME2        NULL,
        TryCount           INT              NOT NULL CONSTRAINT DF_StorefrontPriceAlerts_TryCount DEFAULT 0,
        SentDate           DATETIME2        NULL,
        ErrorMessage       NVARCHAR(500)    NULL,
        ExpireDate         DATETIME2        NOT NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPriceAlerts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPriceAlerts_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontPriceAlerts_Status CHECK (StatusCode BETWEEN 1 AND 5),
        CONSTRAINT FK_StorefrontPriceAlerts_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id)
    );
    -- Aynı numara aynı ürünün fiyatını bir kez bekler
    CREATE UNIQUE INDEX UX_StorefrontPriceAlerts_Waiting
        ON dbo.StorefrontPriceAlerts (CompanyExtensionId, ExternalProductId, Phone) WHERE StatusCode = 1;
    CREATE INDEX IX_StorefrontPriceAlerts_Session ON dbo.StorefrontPriceAlerts (SessionId);
END
GO
