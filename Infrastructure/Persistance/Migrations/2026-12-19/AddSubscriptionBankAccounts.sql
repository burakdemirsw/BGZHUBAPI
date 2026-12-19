/*
    Lisans ve AI kredisi ödemesinin havaleyle alınması (kullanıcı isteği, 2026-12-19).

    dbo.SubscriptionBankAccounts   Havalenin gönderileceği banka hesapları; panelden yönetilir (Lisanslar > Havale / EFT).
                                   Aktif hesap varsa müşteri sepetini havaleyle öder, ödeme Sistem Yöneticisi onaylayınca
                                   (Abonelik Ödemeleri > Onayla) tanımlanır.

    İlk hesap, tablo boşsa eklenir (kullanıcının verdiği hesap). API'den önce çalıştırılır. İdempotenttir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.SubscriptionBankAccounts', N'U') IS NULL
    CREATE TABLE dbo.SubscriptionBankAccounts
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SubscriptionBankAccounts PRIMARY KEY,
        BankName    NVARCHAR(100)    NOT NULL,
        AccountName NVARCHAR(200)    NOT NULL,
        Iban        NVARCHAR(34)     NOT NULL,
        OrderIndex  INT              NOT NULL CONSTRAINT DF_SubscriptionBankAccounts_OrderIndex DEFAULT 0,
        IsActive    BIT              NOT NULL CONSTRAINT DF_SubscriptionBankAccounts_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionBankAccounts_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionBankAccounts_UpdatedDate DEFAULT SYSDATETIME()
    );
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SubscriptionBankAccounts)
    INSERT INTO dbo.SubscriptionBankAccounts (Id, BankName, AccountName, Iban, OrderIndex, IsActive)
    VALUES (NEWID(), N'En PARA', N'Boğaziçi Soft Grup Yazılım Dan.İl.Ve Sat.Tic.Ltd.Şti.', N'TR970015700000000104571841', 0, 1);
GO

SELECT BankName, AccountName, Iban, IsActive FROM dbo.SubscriptionBankAccounts ORDER BY OrderIndex;
GO
