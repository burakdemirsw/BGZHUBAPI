/*
    Sosyal Medya AI Asistanı: Instagram (ileride WhatsApp) mesajlarına AI cevabı. Ürün araçları Web Sitesi AI Asistanı ile ortaktır.

      dbo.SocialAssistantSettings       Şirketin ayarı (ürün sitesi, çalışma şekli, mesaj, araçlar, yönlendirmeler, mesai); şirket başına tek satır.
      dbo.SocialAssistantChannels       Bağlı hesapta (Instagram bağlantısı) AI açık mı ve ne zaman açıldı; hesap başına tek satır.
      dbo.SocialAssistantConversations  Asistanın yazışmadaki durumu; Id kaynak yazışmanın kimliğidir (dbo.InstagramConversations.Id).
                                        Asistanın öğrendikleri (ad, telefon, izinler, puan) ve telefon doğrulaması da buradadır.
      dbo.SocialAssistantBlockedAccounts Asistanın cevap yazmadığı hesaplar (kanaldaki kullanıcı adıyla).

    2026-12-18: özellikler (Ne Zaman Gelir?, birlikte alınanlar, talep, kupon, haber verme, satış takibi, puan),
    sipariş işlemleri (iade / değişim, iptal) ve müşteri bilgileri ayarları; engelli hesaplar; tahmini görsel (kayıtları
    Web Sitesi AI Asistanı'nınkilerle aynı tablodadır: StorefrontTryOnImages, SessionId yazışmanın kimliği). Haber verme kayıtlarının
    (StorefrontStockAlerts, StorefrontPriceAlerts) sohbet oturumu yabancı anahtarı kaldırılır: sosyal medyada SessionId yazışmanın kimliğidir.

    Kolon boyları Infrastructure/Storefront.Persistance/Context/Configurations/SocialAssistantConfigurations.cs ile aynıdır.

    İdempotenttir. API açılırken çalışır (gömülü: SocialAssistant.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur). Menü, uygulama kaydı ve lisans ayrı script'tedir: AddSocialAssistantMenus.sql.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.SocialAssistantSettings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SocialAssistantSettings
        (
            Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SocialAssistantSettings PRIMARY KEY DEFAULT NEWID(),
            CompanyId                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SocialAssistantSettings_Companies REFERENCES dbo.Companies (Id),
            -- Ürünlerin okunduğu site (dbo.CompanyExtensions); boşsa asistan ürün göstermez.
            CompanyExtensionId          UNIQUEIDENTIFIER NULL,
            SiteDomain                  NVARCHAR(200)    NULL,
            AssistantMode               NVARCHAR(20)     NOT NULL CONSTRAINT DF_SocialAssistantSettings_AssistantMode DEFAULT N'sales',
            IsStorefrontKnowledgeShared BIT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsStorefrontKnowledgeShared DEFAULT 1,
            CriticalStock               INT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_CriticalStock DEFAULT 0,
            MessageFooter               NVARCHAR(100)    NULL,
            MaxAiCostPerChat            DECIMAL(12, 2)   NULL,
            IsPhotoEnabled              BIT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsPhotoEnabled DEFAULT 1,
            IsVoiceEnabled              BIT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsVoiceEnabled DEFAULT 1,
            IsCombinationEnabled        BIT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsCombinationEnabled DEFAULT 0,
            IsOperatorRequestEnabled    BIT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsOperatorRequestEnabled DEFAULT 1,
            ReplyDelaySeconds           INT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_ReplyDelaySeconds DEFAULT 5,
            IsWorkingHoursEnabled       BIT              NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsWorkingHoursEnabled DEFAULT 0,
            WorkingHoursJson            NVARCHAR(MAX)    NULL,
            OutOfHoursMessage           NVARCHAR(300)    NULL,
            ShortcutsJson               NVARCHAR(MAX)    NULL,
            LastUpdatedUserId           UNIQUEIDENTIFIER NULL,
            CreatedDate                 DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate                 DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantSettings_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SocialAssistantSettings_Company ON dbo.SocialAssistantSettings (CompanyId);
    END;

    IF OBJECT_ID(N'dbo.SocialAssistantChannels', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SocialAssistantChannels
        (
            Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SocialAssistantChannels PRIMARY KEY DEFAULT NEWID(),
            CompanyId          UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SocialAssistantChannels_Companies REFERENCES dbo.Companies (Id),
            CompanyExtensionId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SocialAssistantChannels_CompanyExtensions REFERENCES dbo.CompanyExtensions (Id),
            ChannelCode        NVARCHAR(30)     NOT NULL,
            IsAiEnabled        BIT              NOT NULL CONSTRAINT DF_SocialAssistantChannels_IsAiEnabled DEFAULT 0,
            AiEnabledDate      DATETIME2        NULL,
            LastUpdatedUserId  UNIQUEIDENTIFIER NULL,
            CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantChannels_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantChannels_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SocialAssistantChannels_CompanyExtension ON dbo.SocialAssistantChannels (CompanyExtensionId);
        CREATE INDEX IX_SocialAssistantChannels_Company ON dbo.SocialAssistantChannels (CompanyId);
    END;

    IF OBJECT_ID(N'dbo.SocialAssistantConversations', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SocialAssistantConversations
        (
            -- Kaynak yazışmanın kimliği (dbo.InstagramConversations.Id); kaynak silinirse durum kaydı kendiliğinden anlamsızlaşır.
            Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SocialAssistantConversations PRIMARY KEY,
            CompanyId      UNIQUEIDENTIFIER NOT NULL,
            ChannelCode    NVARCHAR(30)     NOT NULL,
            HandledUntil   DATETIME2        NULL,
            CheckedUntil   DATETIME2        NULL,
            FailedAttempts INT              NOT NULL CONSTRAINT DF_SocialAssistantConversations_FailedAttempts DEFAULT 0,
            LastError      NVARCHAR(500)    NULL,
            LastReplyDate  DATETIME2        NULL,
            -- Mesai dışı mesajının son gönderildiği an; bir kapalı sürede bir kez gider.
            OutOfHoursNoticeDate DATETIME2  NULL,
            CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantConversations_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantConversations_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_SocialAssistantConversations_Company ON dbo.SocialAssistantConversations (CompanyId);
    END;

    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'OutOfHoursNoticeDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD OutOfHoursNoticeDate DATETIME2 NULL;

    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsDeliveryEstimateEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsDeliveryEstimateEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsDeliveryEstimateEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsProductPairingEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsProductPairingEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsProductPairingEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsLeadEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsLeadEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsLeadEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsCouponEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsCouponEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsCouponEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsStockAlertEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsStockAlertEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsStockAlertEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsPriceAlertEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsPriceAlertEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsPriceAlertEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsSalesTrackingEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsSalesTrackingEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsSalesTrackingEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsRatingEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsRatingEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsRatingEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsOrderReturnEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsOrderReturnEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsOrderReturnEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsOrderCancelEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsOrderCancelEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsOrderCancelEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsPhoneAsked') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsPhoneAsked BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsPhoneAsked DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsPrivacyConsentRequired') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsPrivacyConsentRequired BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsPrivacyConsentRequired DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsAdvertSmsConsentAsked') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsAdvertSmsConsentAsked BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsAdvertSmsConsentAsked DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsTryOnEnabled') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD IsTryOnEnabled BIT NOT NULL CONSTRAINT DF_SocialAssistantSettings_IsTryOnEnabled DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'RatingStyle') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD RatingStyle NVARCHAR(20) NOT NULL CONSTRAINT DF_SocialAssistantSettings_RatingStyle DEFAULT N'stars';
    IF COL_LENGTH(N'dbo.SocialAssistantSettings', N'PrivacyNoticeUrl') IS NULL
        ALTER TABLE dbo.SocialAssistantSettings ADD PrivacyNoticeUrl NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'CustomerName') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD CustomerName NVARCHAR(100) NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'CustomerPhone') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD CustomerPhone NVARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'PrivacyConsentDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD PrivacyConsentDate DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'AdvertSmsConsentDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD AdvertSmsConsentDate DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'RatingAskedDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD RatingAskedDate DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'RatingScore') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD RatingScore TINYINT NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'RatedDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD RatedDate DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'VerifiedPhone') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD VerifiedPhone NVARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'PhoneVerifiedDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD PhoneVerifiedDate DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'PhoneCodeHash') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD PhoneCodeHash CHAR(64) NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'PhoneCodePhone') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD PhoneCodePhone NVARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'PhoneCodeExpireDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD PhoneCodeExpireDate DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'PhoneCodeAttemptCount') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD PhoneCodeAttemptCount INT NOT NULL CONSTRAINT DF_SocialAssistantConversations_PhoneCodeAttemptCount DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'PhoneCodeSentCount') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD PhoneCodeSentCount INT NOT NULL CONSTRAINT DF_SocialAssistantConversations_PhoneCodeSentCount DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'OrderLookupFailCount') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD OrderLookupFailCount INT NOT NULL CONSTRAINT DF_SocialAssistantConversations_OrderLookupFailCount DEFAULT 0;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'CouponCode') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD CouponCode NVARCHAR(50) NULL;
    IF COL_LENGTH(N'dbo.SocialAssistantConversations', N'CouponOfferedDate') IS NULL
        ALTER TABLE dbo.SocialAssistantConversations ADD CouponOfferedDate DATETIME2 NULL;

    -- Haber verme kayıtlarının sohbeti sosyal medyada Instagram yazışmasıdır (SessionId = yazışmanın kimliği, sohbet oturumu yoktur):
    -- kayıtlar Web Sitesi AI Asistanı'nın sohbet oturumuna bağlı olmak zorunda değildir.
    IF OBJECT_ID(N'dbo.FK_StorefrontStockAlerts_Sessions', N'F') IS NOT NULL
        ALTER TABLE dbo.StorefrontStockAlerts DROP CONSTRAINT FK_StorefrontStockAlerts_Sessions;
    IF OBJECT_ID(N'dbo.FK_StorefrontPriceAlerts_Sessions', N'F') IS NOT NULL
        ALTER TABLE dbo.StorefrontPriceAlerts DROP CONSTRAINT FK_StorefrontPriceAlerts_Sessions;

    IF OBJECT_ID(N'dbo.SocialAssistantBlockedAccounts', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SocialAssistantBlockedAccounts
        (
            Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SocialAssistantBlockedAccounts PRIMARY KEY DEFAULT NEWID(),
            CompanyId     UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SocialAssistantBlockedAccounts_Companies REFERENCES dbo.Companies (Id),
            ChannelCode   NVARCHAR(30)     NOT NULL,
            -- Kanaldaki kullanıcı adı ("@" olmadan, küçük harf).
            Username      NVARCHAR(100)    NOT NULL,
            Note          NVARCHAR(200)    NULL,
            CreatedUserId UNIQUEIDENTIFIER NULL,
            CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantBlockedAccounts_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SocialAssistantBlockedAccounts_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SocialAssistantBlockedAccounts_Account ON dbo.SocialAssistantBlockedAccounts (CompanyId, ChannelCode, Username);
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
