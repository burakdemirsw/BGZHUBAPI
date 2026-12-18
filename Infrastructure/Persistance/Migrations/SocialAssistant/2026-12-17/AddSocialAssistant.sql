/*
    Sosyal Medya AI Asistanı: Instagram (ileride WhatsApp) mesajlarına AI cevabı. Ürün araçları Web Sitesi AI Asistanı ile ortaktır.

      dbo.SocialAssistantSettings       Şirketin ayarı (ürün sitesi, çalışma şekli, mesaj, araçlar, yönlendirmeler, mesai); şirket başına tek satır.
      dbo.SocialAssistantChannels       Bağlı hesapta (Instagram bağlantısı) AI açık mı ve ne zaman açıldı; hesap başına tek satır.
      dbo.SocialAssistantConversations  Asistanın yazışmadaki durumu; Id kaynak yazışmanın kimliğidir (dbo.InstagramConversations.Id).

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

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
