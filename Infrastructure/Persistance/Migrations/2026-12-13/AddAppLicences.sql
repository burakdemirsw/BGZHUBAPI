/*
    Uygulama lisansı satışı: paket yerine uygulamalar ayrı ayrı (ya da hepsi birlikte) aylık / yıllık lisansla satılır. AI
    kullanan uygulamada AI ücreti ayrıca krediden düşer.

    dbo.Plans                     Satılan lisans. IsAiCreditUnlimited: AI kullanımı krediden düşmez. MonthlyAiCreditUsd'de 0 artık
                                  "sınırsız" değil "hediye kredi yok" demektir; kredisi 0 olan eski paketler sınırsız işaretlenir.
    dbo.Subscriptions             Şirketin aynı anda birden çok süren satırı olabilir (her lisans bir satır); tablo değişmez.
    dbo.SubscriptionPaymentItems  Bir ödemeyle alınan lisanslar.

    Yalnız ekleme yapar, API'nin eski sürümü çalışmaya devam eder. API'den önce çalıştırılır; lisans kayıtları ayrıca
    AddAppLicencePlans.sql'dedir (API'den sonra). İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Plans', N'IsAiCreditUnlimited') IS NULL
BEGIN
    ALTER TABLE dbo.Plans ADD IsAiCreditUnlimited BIT NOT NULL CONSTRAINT DF_Plans_IsAiCreditUnlimited DEFAULT 0;
    -- Yalnız kolon eklenirken: sonradan açılan kredisiz lisans sınırsıza dönmesin
    EXEC (N'UPDATE dbo.Plans SET IsAiCreditUnlimited = 1 WHERE MonthlyAiCreditUsd = 0');
END
GO

IF OBJECT_ID(N'dbo.SubscriptionPaymentItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SubscriptionPaymentItems
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SubscriptionPaymentItems PRIMARY KEY DEFAULT NEWID(),
        PaymentId      UNIQUEIDENTIFIER NOT NULL,
        PlanId         UNIQUEIDENTIFIER NOT NULL,
        SubscriptionId UNIQUEIDENTIFIER NULL, -- ödeme onaylanınca başlayan / uzayan abonelik
        ListPrice      DECIMAL(18, 2)   NOT NULL,
        CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionPaymentItems_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_SubscriptionPaymentItems_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT FK_SubscriptionPaymentItems_Payments FOREIGN KEY (PaymentId) REFERENCES dbo.SubscriptionPayments (Id) ON DELETE CASCADE,
        CONSTRAINT FK_SubscriptionPaymentItems_Plans FOREIGN KEY (PlanId) REFERENCES dbo.Plans (Id)
    );
    CREATE INDEX IX_SubscriptionPaymentItems_PaymentId ON dbo.SubscriptionPaymentItems (PaymentId);
END
GO
