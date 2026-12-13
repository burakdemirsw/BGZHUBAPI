/*
    E-Ticaret AI Asistanı — sohbette kartla ödeme (mağazanın kendi PayTR hesabı).

      dbo.StorefrontPaymentAccounts   şirketin PayTR mağaza bilgileri (şirket + sağlayıcı tekil)
      dbo.StorefrontPayments          siparişin kartla ödeme denemeleri; Id PayTR'deki merchant_oid'dir. Kart bilgisi tutulmaz.
      dbo.StorefrontOrders            CK_StorefrontOrders_Status: 4 (ödeme bekleniyor) eklenir

    "Kredi / Banka Kartı" yöntemi burada eklenmez: EnableStorefrontCardPayment.sql, API yayınlandıktan sonra çalıştırılır.

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır; eski API'yi etkilemez.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.StorefrontPaymentAccounts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontPaymentAccounts
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontPaymentAccounts PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        ProviderCode      NVARCHAR(20)     NOT NULL,
        MerchantId        NVARCHAR(50)     NOT NULL,
        MerchantKey       NVARCHAR(100)    NOT NULL,
        MerchantSalt      NVARCHAR(100)    NOT NULL,
        IsTestMode        BIT              NOT NULL CONSTRAINT DF_StorefrontPaymentAccounts_IsTestMode DEFAULT 1,
        MaxInstallment    INT              NOT NULL CONSTRAINT DF_StorefrontPaymentAccounts_MaxInstallment DEFAULT 1,
        CreatedUserId     UNIQUEIDENTIFIER NULL,
        LastUpdatedUserId UNIQUEIDENTIFIER NULL,
        CreatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPaymentAccounts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPaymentAccounts_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontPaymentAccounts_Company UNIQUE (CompanyId, ProviderCode),
        CONSTRAINT CK_StorefrontPaymentAccounts_MaxInstallment CHECK (MaxInstallment BETWEEN 0 AND 12),
        CONSTRAINT FK_StorefrontPaymentAccounts_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.StorefrontPayments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontPayments
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontPayments PRIMARY KEY DEFAULT NEWID(),
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        SessionId       UNIQUEIDENTIFIER NOT NULL,
        OrderId         UNIQUEIDENTIFIER NOT NULL,
        ProviderCode    NVARCHAR(20)     NOT NULL,
        Amount          DECIMAL(18, 2)   NOT NULL,
        CurrencyCode    NVARCHAR(3)      NOT NULL CONSTRAINT DF_StorefrontPayments_CurrencyCode DEFAULT N'TRY',
        StatusCode      TINYINT          NOT NULL CONSTRAINT DF_StorefrontPayments_StatusCode DEFAULT 1,
        ConfirmationKey NVARCHAR(64)     NOT NULL,
        IsTest          BIT              NOT NULL CONSTRAINT DF_StorefrontPayments_IsTest DEFAULT 0,
        FormUrl         NVARCHAR(500)    NULL,
        ExpireDate      DATETIME2        NOT NULL,
        PaidAmount      DECIMAL(18, 2)   NULL,
        PaidDate        DATETIME2        NULL,
        ErrorMessage    NVARCHAR(500)    NULL,
        CreatedDate     DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPayments_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate     DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPayments_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontPayments_Status CHECK (StatusCode IN (1, 2, 3)),
        CONSTRAINT FK_StorefrontPayments_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id),
        CONSTRAINT FK_StorefrontPayments_Orders FOREIGN KEY (OrderId) REFERENCES dbo.StorefrontOrders (Id)
    );
    CREATE INDEX IX_StorefrontPayments_Order ON dbo.StorefrontPayments (OrderId, CreatedDate DESC);
    -- Sonucu gelmeyen ödemeleri arayan zamanlanmış iş
    CREATE INDEX IX_StorefrontPayments_Pending ON dbo.StorefrontPayments (CreatedDate) WHERE StatusCode = 1;
END
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_StorefrontOrders_Status' AND parent_object_id = OBJECT_ID(N'dbo.StorefrontOrders') AND definition NOT LIKE N'%4%')
    ALTER TABLE dbo.StorefrontOrders DROP CONSTRAINT CK_StorefrontOrders_Status;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE name = N'CK_StorefrontOrders_Status' AND parent_object_id = OBJECT_ID(N'dbo.StorefrontOrders'))
    ALTER TABLE dbo.StorefrontOrders WITH CHECK ADD CONSTRAINT CK_StorefrontOrders_Status CHECK (StatusCode IN (1, 2, 3, 4));
GO
