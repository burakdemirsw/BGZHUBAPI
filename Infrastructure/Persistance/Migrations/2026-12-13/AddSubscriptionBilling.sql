/*
    Abonelik ve tahsilat: paketin içindeki uygulamalar, ek AI paketleri, kartla ödeme (PayTR) kaydı.

    dbo.PlanApps              Paketin içindeki uygulamalar (PlanId + AppCode; kod Uygulama Tanımları'ndaki koddur).
    dbo.AiQuotaPacks          Aylık AI cevap hakkı bitince alınan ek paketler.
    dbo.Plans                 IsTrial (deneme paketi; şirket bir kez kullanır), TrialDays (0'dan büyükse yeni açılan
                              şirkete bu kadar gün kendiliğinden başlar), IsCustomPrice (fiyat yerine "Teklif alın").
                              Limitlerde 0 = sınırsız.
    dbo.Subscriptions         BillingPeriod (MONTHLY | YEARLY | TRIAL), ExtraAnswerCount (alınan ek AI cevabı).
    dbo.SubscriptionPayments  Ödeme başlarken (abonelik henüz yokken) de yazılır: SubscriptionId boş olabilir hâle gelir.
                              Status (PENDING | PAID | FAILED), ne için ödendiği ve tutarın nasıl bulunduğu eklenir.

    Yalnız ekleme yapar; var olan paket ve abonelik silinmez, fiyatları değişmez. Yeni kolonlar varsayılan değerli ya da
    boş olabilir: API'nin eski sürümü de çalışmaya devam eder. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Plans', N'IsTrial') IS NULL
    ALTER TABLE dbo.Plans ADD IsTrial BIT NOT NULL CONSTRAINT DF_Plans_IsTrial DEFAULT 0;
IF COL_LENGTH(N'dbo.Plans', N'TrialDays') IS NULL
    ALTER TABLE dbo.Plans ADD TrialDays INT NOT NULL CONSTRAINT DF_Plans_TrialDays DEFAULT 0;
IF COL_LENGTH(N'dbo.Plans', N'IsCustomPrice') IS NULL
    ALTER TABLE dbo.Plans ADD IsCustomPrice BIT NOT NULL CONSTRAINT DF_Plans_IsCustomPrice DEFAULT 0;

IF COL_LENGTH(N'dbo.Subscriptions', N'BillingPeriod') IS NULL
    ALTER TABLE dbo.Subscriptions ADD BillingPeriod NVARCHAR(10) NOT NULL CONSTRAINT DF_Subscriptions_BillingPeriod DEFAULT N'MONTHLY';
IF COL_LENGTH(N'dbo.Subscriptions', N'ExtraAnswerCount') IS NULL
    ALTER TABLE dbo.Subscriptions ADD ExtraAnswerCount INT NOT NULL CONSTRAINT DF_Subscriptions_ExtraAnswerCount DEFAULT 0;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.SubscriptionPayments') AND name = N'SubscriptionId' AND is_nullable = 0)
    ALTER TABLE dbo.SubscriptionPayments ALTER COLUMN SubscriptionId UNIQUEIDENTIFIER NULL;
GO

IF OBJECT_ID(N'dbo.PlanApps', N'U') IS NULL
    CREATE TABLE dbo.PlanApps
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PlanApps PRIMARY KEY DEFAULT NEWID(),
        PlanId      UNIQUEIDENTIFIER NOT NULL,
        AppCode     NVARCHAR(50)     NOT NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_PlanApps_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_PlanApps_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_PlanApps_Plan_App UNIQUE (PlanId, AppCode),
        CONSTRAINT FK_PlanApps_Plans FOREIGN KEY (PlanId) REFERENCES dbo.Plans (Id) ON DELETE CASCADE
    );

IF OBJECT_ID(N'dbo.AiQuotaPacks', N'U') IS NULL
    CREATE TABLE dbo.AiQuotaPacks
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiQuotaPacks PRIMARY KEY DEFAULT NEWID(),
        Name         NVARCHAR(100)    NOT NULL,
        AnswerCount  INT              NOT NULL,
        Price        DECIMAL(18, 2)   NOT NULL,
        CurrencyCode NVARCHAR(10)     NOT NULL CONSTRAINT DF_AiQuotaPacks_CurrencyCode DEFAULT N'USD',
        SortOrder    INT              NOT NULL CONSTRAINT DF_AiQuotaPacks_SortOrder DEFAULT 0,
        IsActive     BIT              NOT NULL CONSTRAINT DF_AiQuotaPacks_IsActive DEFAULT 0,
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_AiQuotaPacks_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_AiQuotaPacks_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT CK_AiQuotaPacks_AnswerCount CHECK (AnswerCount > 0)
    );
GO

IF COL_LENGTH(N'dbo.SubscriptionPayments', N'Status') IS NULL
BEGIN
    ALTER TABLE dbo.SubscriptionPayments ADD
        Status         NVARCHAR(10)     NULL,
        PlanId         UNIQUEIDENTIFIER NULL,
        AiQuotaPackId  UNIQUEIDENTIFIER NULL,
        BillingPeriod  NVARCHAR(10)     NULL,
        Description    NVARCHAR(200)    NULL,
        ExtraAnswerCount INT            NOT NULL CONSTRAINT DF_SubscriptionPayments_ExtraAnswerCount DEFAULT 0,
        ListPrice      DECIMAL(18, 2)   NULL,
        ListCurrency   NVARCHAR(10)     NULL,
        ExchangeRate   DECIMAL(18, 6)   NULL,
        VatRate        DECIMAL(5, 2)    NULL,
        NetAmount      DECIMAL(18, 2)   NULL,
        UserId         UNIQUEIDENTIFIER NULL;
END
GO

-- Eski satırlar (varsa) ve eski API'nin yazacağı satırlar Status'suz kalır; okurken IsSuccess'e bakılır.
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_SubscriptionPayments_Plans')
    ALTER TABLE dbo.SubscriptionPayments ADD CONSTRAINT FK_SubscriptionPayments_Plans FOREIGN KEY (PlanId) REFERENCES dbo.Plans (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_SubscriptionPayments_AiQuotaPacks')
    ALTER TABLE dbo.SubscriptionPayments ADD CONSTRAINT FK_SubscriptionPayments_AiQuotaPacks FOREIGN KEY (AiQuotaPackId) REFERENCES dbo.AiQuotaPacks (Id);
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @unlimitedId UNIQUEIDENTIFIER = '5B0E7C1A-6D3F-4E2B-9A41-7F2C8D10E5A6';

-- Sınırsız paket: bütün limitler 0 (= sınırsız), fiyatı panelden yazılana kadar "Teklif alın"
IF NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Id = @unlimitedId)
    INSERT INTO dbo.Plans (Id, Name, Description, PriceMonthly, PriceYearly, CurrencyCode, MaxMessageCount, MaxConnectedWebsites,
                           MaxUserCount, MaxConnectedSocialMediaAccountCount, SortOrder, IsActive, CreatedDate, UpdatedDate, IsTrial, TrialDays, IsCustomPrice)
    VALUES (@unlimitedId, N'Sınırsız Plan', N'Bütün uygulamalar; AI cevabı, kullanıcı ve site sayısında sınır yok.', 0, 0, N'USD',
            0, 0, 0, 0, 5, 1, @now, @now, 0, 0, 1);

-- Yalnız hiçbir pakete uygulama yazılmamışken (ilk kurulum): panelde yapılan seçim ezilmez
IF NOT EXISTS (SELECT 1 FROM dbo.PlanApps)
BEGIN
    UPDATE dbo.Plans SET IsTrial = 1 WHERE Id = '9C64F00A-B219-40E3-A69E-C79C9E56B863'; -- Giriş Planı: koddaki eski deneme paketi

    DECLARE @map TABLE (PlanId UNIQUEIDENTIFIER, AppCode NVARCHAR(50));
    INSERT INTO @map VALUES
        ('EE1C7727-0AE3-41C8-BBB9-A9C41E228131', N'ORDER_SMS'),
        ('EE1C7727-0AE3-41C8-BBB9-A9C41E228131', N'ORDER_TRACKING'),
        ('41C3156D-5B78-4AF7-8AFF-A0CB436F8910', N'ORDER_SMS'),
        ('41C3156D-5B78-4AF7-8AFF-A0CB436F8910', N'ORDER_TRACKING'),
        ('41C3156D-5B78-4AF7-8AFF-A0CB436F8910', N'MARKETPLACE_QUESTIONS'),
        ('41C3156D-5B78-4AF7-8AFF-A0CB436F8910', N'AI_CHAT');
    -- Giriş (deneme), Kurumsal ve Sınırsız: bütün uygulamalar
    INSERT INTO @map (PlanId, AppCode)
    SELECT p.Id, a.AppCode
    FROM dbo.Plans p
    CROSS JOIN (VALUES (N'AI_CHAT'), (N'MARKETPLACE_QUESTIONS'), (N'ORDER_TRACKING'), (N'ORDER_SMS'), (N'STOREFRONT_ASSISTANT')) a (AppCode)
    WHERE p.Id IN ('9C64F00A-B219-40E3-A69E-C79C9E56B863', '4DF5953D-DEE9-4EE1-8A33-3BFA6ED97DAD', @unlimitedId);

    INSERT INTO dbo.PlanApps (PlanId, AppCode)
    SELECT m.PlanId, m.AppCode FROM @map m WHERE EXISTS (SELECT 1 FROM dbo.Plans p WHERE p.Id = m.PlanId);
END

-- Örnek ek paketler pasif eklenir: fiyatı panelden onaylanıp açılmadan satılmaz
IF NOT EXISTS (SELECT 1 FROM dbo.AiQuotaPacks)
    INSERT INTO dbo.AiQuotaPacks (Name, AnswerCount, Price, CurrencyCode, SortOrder, IsActive) VALUES
        (N'1.000 AI Cevabı', 1000, 15, N'USD', 1, 0),
        (N'5.000 AI Cevabı', 5000, 60, N'USD', 2, 0);

COMMIT TRANSACTION;
GO
