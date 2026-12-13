/*
    AI kredisi: cevap sayısı yerine harcanan tutar üzerinden AI kullanımı.

    Yüklenen TL'den (KDV hariç) kâr payı ayrılır, kalanı o günkü dolar kuruna bölünür; çıkan dolar şirketin kredisidir. Her AI
    isteğinin maliyeti (AiRequestLogs.CostUsd) krediden düşer. Bakiyeler USD tutulur, ekranda CreditsPerUsd ile krediye çevrilir.

    dbo.Plans                  MonthlyAiCreditUsd: paketin her ay verdiği kredi (USD maliyet). 0 = sınırsız. MaxMessageCount artık
                               kullanılmaz; ilk değerler ondan hesaplanır (cevap başına 0,0025 USD).
    dbo.AiCreditSettings       Kâr payı, kredi oranı, yükleme sınırları (tek satır; Paketler > Kredi Ayarları).
    dbo.AiCreditWallets        Şirketin kredisi: yüklenen + dönemin paket kredisi.
    dbo.AiCreditTransactions   Kredi yükleme / ekleme hareketleri.
    dbo.SubscriptionPayments   AiCreditUsd, AiCreditMarginPercent, AiCreditUsdRate: ödemenin karşılığındaki kredi ve hesabı.

    Yalnız ekleme yapar; AiQuotaPacks ve ExtraAnswerCount kolonları kullanılmaz ama silinmez (API'nin eski sürümü çalışmaya
    devam eder). API'den önce çalıştırılır. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Plans', N'MonthlyAiCreditUsd') IS NULL
BEGIN
    ALTER TABLE dbo.Plans ADD MonthlyAiCreditUsd DECIMAL(18, 8) NOT NULL CONSTRAINT DF_Plans_MonthlyAiCreditUsd DEFAULT 0;
    -- Yalnız kolon eklenirken: panelde sonradan yazılan kredi ezilmez
    EXEC (N'UPDATE dbo.Plans SET MonthlyAiCreditUsd = MaxMessageCount * 0.0025 WHERE MaxMessageCount > 0');
END
GO

IF COL_LENGTH(N'dbo.SubscriptionPayments', N'AiCreditUsd') IS NULL
    ALTER TABLE dbo.SubscriptionPayments ADD
        AiCreditUsd           DECIMAL(18, 8) NULL,
        AiCreditMarginPercent DECIMAL(5, 2)  NULL,
        AiCreditUsdRate       DECIMAL(18, 6) NULL;
GO

IF OBJECT_ID(N'dbo.AiCreditSettings', N'U') IS NULL
    CREATE TABLE dbo.AiCreditSettings
    (
        Id               INT              NOT NULL CONSTRAINT PK_AiCreditSettings PRIMARY KEY,
        MarginPercent    DECIMAL(5, 2)    NOT NULL,
        CreditsPerUsd    DECIMAL(18, 4)   NOT NULL,
        MinLoadAmount    DECIMAL(18, 2)   NOT NULL,
        MaxLoadAmount    DECIMAL(18, 2)   NOT NULL,
        PresetAmounts    NVARCHAR(200)    NOT NULL,
        LowCreditPercent INT              NOT NULL,
        AnswerCostUsd    DECIMAL(18, 8)   NOT NULL,
        AllowWithoutPlan BIT              NOT NULL,
        UpdatedUserId    UNIQUEIDENTIFIER NULL,
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_AiCreditSettings_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT CK_AiCreditSettings_Single CHECK (Id = 1),
        CONSTRAINT CK_AiCreditSettings_Values CHECK (MarginPercent >= 0 AND MarginPercent < 100 AND CreditsPerUsd > 0 AND AnswerCostUsd > 0)
    );

IF NOT EXISTS (SELECT 1 FROM dbo.AiCreditSettings)
    INSERT INTO dbo.AiCreditSettings (Id, MarginPercent, CreditsPerUsd, MinLoadAmount, MaxLoadAmount, PresetAmounts, LowCreditPercent, AnswerCostUsd, AllowWithoutPlan)
    VALUES (1, 50, 10, 250, 50000, N'500,1000,2500,5000', 20, 0.0025, 1);
GO

IF OBJECT_ID(N'dbo.AiCreditWallets', N'U') IS NULL
    CREATE TABLE dbo.AiCreditWallets
    (
        CompanyId            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiCreditWallets PRIMARY KEY,
        LoadedUsd            DECIMAL(18, 8)   NOT NULL CONSTRAINT DF_AiCreditWallets_LoadedUsd DEFAULT 0,
        LastLoadUsd          DECIMAL(18, 8)   NOT NULL CONSTRAINT DF_AiCreditWallets_LastLoadUsd DEFAULT 0,
        PeriodSubscriptionId UNIQUEIDENTIFIER NULL,
        PeriodStart          DATETIME2        NULL,
        PeriodEnd            DATETIME2        NULL,
        PeriodAllowanceUsd   DECIMAL(18, 8)   NULL, -- NULL = sınırsız
        PeriodUsedUsd        DECIMAL(18, 8)   NOT NULL CONSTRAINT DF_AiCreditWallets_PeriodUsedUsd DEFAULT 0,
        AlertLevel           TINYINT          NOT NULL CONSTRAINT DF_AiCreditWallets_AlertLevel DEFAULT 0,
        UpdatedDate          DATETIME2        NOT NULL CONSTRAINT DF_AiCreditWallets_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT FK_AiCreditWallets_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id) ON DELETE CASCADE
    );

IF OBJECT_ID(N'dbo.AiCreditTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AiCreditTransactions
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiCreditTransactions PRIMARY KEY,
        CompanyId   UNIQUEIDENTIFIER NOT NULL,
        TypeCode    NVARCHAR(10)     NOT NULL,
        CreditUsd   DECIMAL(18, 8)   NOT NULL,
        PaymentId   UNIQUEIDENTIFIER NULL,
        Note        NVARCHAR(300)    NULL,
        UserId      UNIQUEIDENTIFIER NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_AiCreditTransactions_CreatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT CK_AiCreditTransactions_TypeCode CHECK (TypeCode IN (N'LOAD', N'MANUAL')),
        CONSTRAINT FK_AiCreditTransactions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_AiCreditTransactions_Company ON dbo.AiCreditTransactions (CompanyId, CreatedDate DESC);
    -- Aynı ödeme iki kez kredi yazamaz
    CREATE UNIQUE INDEX UX_AiCreditTransactions_Payment ON dbo.AiCreditTransactions (PaymentId) WHERE PaymentId IS NOT NULL;
END
GO
