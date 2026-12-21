/*
    Abonelik ve Kredi sepetinde hediye çeki (kullanıcı isteği, 2026-12-21).

    dbo.SubscriptionVouchers       Sistem Yöneticisi'nin açtığı çekler (Lisanslar > Hediye Çekleri). Müşteri kodu Sepetim'e yazar;
                                   indirim (oran ya da tutar) KDV'den önce sepetten düşer. CompanyId boşsa herkese açık kampanya
                                   kodu, doluysa yalnız o şirketin. Bir şirket aynı çeki bir kez kullanır.
    dbo.SubscriptionPayments       VoucherId, VoucherCode, DiscountAmount: ödemede kullanılan çek ve düşülen indirim (KDV hariç TL).
                                   Çek silinince bağ kopar (ON DELETE SET NULL), kod ödemede kalır.

    API'den önce çalıştırılır (eski API yeni kolonları okumaz, zararsızdır). İdempotenttir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.SubscriptionVouchers', N'U') IS NULL
    CREATE TABLE dbo.SubscriptionVouchers
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SubscriptionVouchers PRIMARY KEY,
        Code            NVARCHAR(30)     NOT NULL,
        Name            NVARCHAR(200)    NULL,
        DiscountType    NVARCHAR(10)     NOT NULL,
        DiscountValue   DECIMAL(18, 2)   NOT NULL,
        CurrencyCode    NVARCHAR(10)     NOT NULL CONSTRAINT DF_SubscriptionVouchers_CurrencyCode DEFAULT N'USD',
        MinAmount       DECIMAL(18, 2)   NOT NULL CONSTRAINT DF_SubscriptionVouchers_MinAmount DEFAULT 0,
        AppliesToCredit BIT              NOT NULL CONSTRAINT DF_SubscriptionVouchers_AppliesToCredit DEFAULT 0,
        CompanyId       UNIQUEIDENTIFIER NULL,
        StartDate       DATE             NULL,
        EndDate         DATE             NULL,
        MaxUses         INT              NOT NULL CONSTRAINT DF_SubscriptionVouchers_MaxUses DEFAULT 0,
        IsActive        BIT              NOT NULL CONSTRAINT DF_SubscriptionVouchers_IsActive DEFAULT 1,
        CreatedDate     DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionVouchers_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate     DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionVouchers_UpdatedDate DEFAULT SYSDATETIME()
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SubscriptionVouchers_Code' AND object_id = OBJECT_ID(N'dbo.SubscriptionVouchers'))
    CREATE UNIQUE INDEX UX_SubscriptionVouchers_Code ON dbo.SubscriptionVouchers (Code);
GO

IF COL_LENGTH(N'dbo.SubscriptionPayments', N'VoucherId') IS NULL
    ALTER TABLE dbo.SubscriptionPayments ADD VoucherId UNIQUEIDENTIFIER NULL;
GO
IF COL_LENGTH(N'dbo.SubscriptionPayments', N'VoucherCode') IS NULL
    ALTER TABLE dbo.SubscriptionPayments ADD VoucherCode NVARCHAR(30) NULL;
GO
IF COL_LENGTH(N'dbo.SubscriptionPayments', N'DiscountAmount') IS NULL
    ALTER TABLE dbo.SubscriptionPayments ADD DiscountAmount DECIMAL(18, 2) NULL;
GO

IF OBJECT_ID(N'dbo.FK_SubscriptionPayments_SubscriptionVouchers', N'F') IS NULL
    ALTER TABLE dbo.SubscriptionPayments ADD CONSTRAINT FK_SubscriptionPayments_SubscriptionVouchers
        FOREIGN KEY (VoucherId) REFERENCES dbo.SubscriptionVouchers (Id) ON DELETE SET NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_SubscriptionPayments_VoucherId' AND object_id = OBJECT_ID(N'dbo.SubscriptionPayments'))
    CREATE INDEX idx_SubscriptionPayments_VoucherId ON dbo.SubscriptionPayments (VoucherId);
GO

SELECT
    (SELECT COUNT(*) FROM dbo.SubscriptionVouchers) AS VoucherCount,
    COL_LENGTH(N'dbo.SubscriptionPayments', N'VoucherId') AS VoucherIdColumn,
    COL_LENGTH(N'dbo.SubscriptionPayments', N'DiscountAmount') AS DiscountAmountColumn;
GO
