/*
    Lisansların kayıtlı karttan otomatik yenilenmesi (kullanıcı isteği, 2026-12-21).

    dbo.SubscriptionCards          Şirketin kayıtlı kartı (şirkette en çok bir aktif kart). Kart PayTR'de saklanır; burada yalnız
                                   PayTR'nin anahtarları (utoken, ctoken; şifreli) ve ekranda gösterilecek bilgiler durur.
    dbo.Subscriptions.IsAutoRenew  Lisans bitişinden önce kayıtlı karttan yenilensin mi (SUBSCRIPTION_AUTO_RENEW işi).
    dbo.SubscriptionPayments       StoreCard: müşteri kartının kaydedilmesini istedi (PayTR Direkt API). UserIp: ödeyenin IP'si.
    dbo.PayTrSettings              IsAutoRenewEnabled: kart saklama ve otomatik yenileme açık mı (PayTR yetkisinden sonra açılır).

    API'den önce çalıştırılır (eski API yeni kolonları okumaz, zararsızdır). İdempotenttir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.SubscriptionCards', N'U') IS NULL
    CREATE TABLE dbo.SubscriptionCards
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SubscriptionCards PRIMARY KEY,
        CompanyId   UNIQUEIDENTIFIER NOT NULL,
        UserId      UNIQUEIDENTIFIER NULL,
        UToken      NVARCHAR(500)    NOT NULL,
        CToken      NVARCHAR(500)    NOT NULL,
        Last4       NVARCHAR(4)      NOT NULL,
        CardSchema  NVARCHAR(30)     NULL,
        BankName    NVARCHAR(100)    NULL,
        ExpiryMonth INT              NOT NULL CONSTRAINT DF_SubscriptionCards_ExpiryMonth DEFAULT 0,
        ExpiryYear  INT              NOT NULL CONSTRAINT DF_SubscriptionCards_ExpiryYear DEFAULT 0,
        UserIp      NVARCHAR(45)     NULL,
        IsActive    BIT              NOT NULL CONSTRAINT DF_SubscriptionCards_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionCards_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionCards_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT FK_SubscriptionCards_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_SubscriptionCards_CompanyId' AND object_id = OBJECT_ID(N'dbo.SubscriptionCards'))
    CREATE INDEX idx_SubscriptionCards_CompanyId ON dbo.SubscriptionCards (CompanyId);
GO

IF COL_LENGTH(N'dbo.Subscriptions', N'IsAutoRenew') IS NULL
    ALTER TABLE dbo.Subscriptions ADD IsAutoRenew BIT NOT NULL CONSTRAINT DF_Subscriptions_IsAutoRenew DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.SubscriptionPayments', N'StoreCard') IS NULL
    ALTER TABLE dbo.SubscriptionPayments ADD StoreCard BIT NOT NULL CONSTRAINT DF_SubscriptionPayments_StoreCard DEFAULT 0;
GO
IF COL_LENGTH(N'dbo.SubscriptionPayments', N'UserIp') IS NULL
    ALTER TABLE dbo.SubscriptionPayments ADD UserIp NVARCHAR(45) NULL;
GO

IF COL_LENGTH(N'dbo.PayTrSettings', N'IsAutoRenewEnabled') IS NULL
    ALTER TABLE dbo.PayTrSettings ADD IsAutoRenewEnabled BIT NOT NULL CONSTRAINT DF_PayTrSettings_IsAutoRenewEnabled DEFAULT 0;
GO
