-- Bildirimin SMS olarak da gitmesi. Projeye gömülüdür: API açılırken PushNotificationSchemaInstaller ekler.
-- Tekrar çalıştırılabilir; eski API sürümü bu kolon ve tablolarla da çalışır (varsayılan 0).
--   PushNotificationTypes.SupportsSms            : bildirim SMS olarak da alınabilir (kodda tanımlıdır)
--   CompanyPushNotificationSettings.IsSmsEnabled : şirket bu bildirimi SMS olarak da alıyor
--   NotificationSmsSettings                      : şirketin uygulama başına bildirim SMS'lerini gönderen SMS terminali
--   NotificationSmsDeliveries                    : gönderilen / gönderilemeyen bildirim SMS'leri (günlük sınır buradan sayılır)

IF COL_LENGTH(N'dbo.PushNotificationTypes', N'SupportsSms') IS NULL
    ALTER TABLE dbo.PushNotificationTypes
        ADD SupportsSms BIT NOT NULL CONSTRAINT DF_PushNotificationTypes_SupportsSms DEFAULT (0);

IF COL_LENGTH(N'dbo.CompanyPushNotificationSettings', N'IsSmsEnabled') IS NULL
    ALTER TABLE dbo.CompanyPushNotificationSettings
        ADD IsSmsEnabled BIT NOT NULL CONSTRAINT DF_CompanyPushNotificationSettings_IsSmsEnabled DEFAULT (0);

IF OBJECT_ID(N'dbo.NotificationSmsSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotificationSmsSettings
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_NotificationSmsSettings PRIMARY KEY,
        CompanyId          UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_NotificationSmsSettings_Companies REFERENCES dbo.Companies (Id) ON DELETE CASCADE,
        AppCode            NVARCHAR(50)     NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NULL,
        UpdatedByUserId    UNIQUEIDENTIFIER NULL,
        CreatedDate        DATETIME2        NOT NULL,
        UpdatedDate        DATETIME2        NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_NotificationSmsSettings_Company_App' AND object_id = OBJECT_ID(N'dbo.NotificationSmsSettings'))
    CREATE UNIQUE INDEX UX_NotificationSmsSettings_Company_App ON dbo.NotificationSmsSettings (CompanyId, AppCode);

IF OBJECT_ID(N'dbo.NotificationSmsDeliveries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotificationSmsDeliveries
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_NotificationSmsDeliveries PRIMARY KEY,
        CompanyId    UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_NotificationSmsDeliveries_Companies REFERENCES dbo.Companies (Id) ON DELETE CASCADE,
        AppCode      NVARCHAR(50)     NOT NULL,
        TypeCode     NVARCHAR(100)    NOT NULL,
        UserId       UNIQUEIDENTIFIER NOT NULL,
        ProviderCode NVARCHAR(50)     NULL,
        IsSent       BIT              NOT NULL,
        ErrorMessage NVARCHAR(300)    NULL,
        CreatedDate  DATETIME2        NOT NULL,
        UpdatedDate  DATETIME2        NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_NotificationSmsDeliveries_Company_Created' AND object_id = OBJECT_ID(N'dbo.NotificationSmsDeliveries'))
    CREATE INDEX IX_NotificationSmsDeliveries_Company_Created ON dbo.NotificationSmsDeliveries (CompanyId, CreatedDate) INCLUDE (IsSent);
