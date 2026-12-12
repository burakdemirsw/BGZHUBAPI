-- Telefon / tarayıcı bildirimleri (Web Push). Projeye gömülüdür: API açılırken PushNotificationSchemaInstaller
-- tablolar yoksa kurar. Tekrar çalıştırılabilir; elle çalıştırmak da güvenlidir.
--   PushServerKeys                  : sunucunun tek bildirim anahtarı (VAPID); ilk kullanımda API oluşturur
--   PushSubscriptions               : bildirimi açılmış cihazlar (kullanıcıya bağlı)
--   PushNotificationTypes           : bildirim tipleri (uygulama bazında; kodda tanımlıdır, API açılırken yazılır)
--   CompanyPushNotificationSettings : şirketin tip bazında açık / kapalı seçimi ve ayar değeri (yoksa tipin varsayılanı)
--   PushNotificationLogs            : yayınlanan bildirimler (aynı kayda ikinci kez gönderilmesin; geçmiş)

IF OBJECT_ID(N'dbo.PushServerKeys', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PushServerKeys
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PushServerKeys PRIMARY KEY,
        PublicKey   NVARCHAR(200)    NOT NULL,
        PrivateKey  NVARCHAR(200)    NOT NULL,
        CreatedDate DATETIME2        NOT NULL,
        UpdatedDate DATETIME2        NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.PushSubscriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PushSubscriptions
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PushSubscriptions PRIMARY KEY,
        UserId       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_PushSubscriptions_Users REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        Endpoint     NVARCHAR(1000)   NOT NULL,
        EndpointHash CHAR(64)         NOT NULL,
        P256dh       NVARCHAR(200)    NOT NULL,
        Auth         NVARCHAR(100)    NOT NULL,
        CreatedDate  DATETIME2        NOT NULL,
        UpdatedDate  DATETIME2        NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_PushSubscriptions_EndpointHash' AND object_id = OBJECT_ID(N'dbo.PushSubscriptions'))
    CREATE UNIQUE INDEX UX_PushSubscriptions_EndpointHash ON dbo.PushSubscriptions (EndpointHash);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PushSubscriptions_UserId' AND object_id = OBJECT_ID(N'dbo.PushSubscriptions'))
    CREATE INDEX IX_PushSubscriptions_UserId ON dbo.PushSubscriptions (UserId);

IF OBJECT_ID(N'dbo.PushNotificationTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PushNotificationTypes
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PushNotificationTypes PRIMARY KEY,
        Code                  NVARCHAR(100)    NOT NULL,
        AppCode            NVARCHAR(50)     NOT NULL,
        Name                  NVARCHAR(150)    NOT NULL,
        Description           NVARCHAR(500)    NULL,
        MenuUrl               NVARCHAR(200)    NOT NULL,
        IsDefaultEnabled      BIT              NOT NULL,
        IsActive              BIT              NOT NULL CONSTRAINT DF_PushNotificationTypes_IsActive DEFAULT (1),
        SortOrder             INT              NOT NULL,
        ParameterLabel        NVARCHAR(150)    NULL,
        ParameterDescription  NVARCHAR(500)    NULL,
        ParameterDataType     NVARCHAR(10)     NULL,
        ParameterDefaultValue INT              NULL,
        ParameterMinValue     INT              NULL,
        ParameterMaxValue     INT              NULL,
        CreatedDate           DATETIME2        NOT NULL,
        UpdatedDate           DATETIME2        NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_PushNotificationTypes_Code' AND object_id = OBJECT_ID(N'dbo.PushNotificationTypes'))
    CREATE UNIQUE INDEX UX_PushNotificationTypes_Code ON dbo.PushNotificationTypes (Code);

IF OBJECT_ID(N'dbo.CompanyPushNotificationSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanyPushNotificationSettings
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanyPushNotificationSettings PRIMARY KEY,
        CompanyId       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_CompanyPushNotificationSettings_Companies REFERENCES dbo.Companies (Id) ON DELETE CASCADE,
        TypeId          UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_CompanyPushNotificationSettings_Types REFERENCES dbo.PushNotificationTypes (Id) ON DELETE CASCADE,
        IsEnabled       BIT              NOT NULL,
        ParameterValue  INT              NULL,
        UpdatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedDate     DATETIME2        NOT NULL,
        UpdatedDate     DATETIME2        NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_CompanyPushNotificationSettings_Company_Type' AND object_id = OBJECT_ID(N'dbo.CompanyPushNotificationSettings'))
    CREATE UNIQUE INDEX UX_CompanyPushNotificationSettings_Company_Type ON dbo.CompanyPushNotificationSettings (CompanyId, TypeId);

IF OBJECT_ID(N'dbo.PushNotificationLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PushNotificationLogs
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PushNotificationLogs PRIMARY KEY,
        CompanyId      UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_PushNotificationLogs_Companies REFERENCES dbo.Companies (Id) ON DELETE CASCADE,
        TypeCode       NVARCHAR(100)    NOT NULL,
        ReferenceKey   NVARCHAR(200)    NULL,
        Title          NVARCHAR(120)    NOT NULL,
        RecipientCount INT              NOT NULL,
        CreatedDate    DATETIME2        NOT NULL,
        UpdatedDate    DATETIME2        NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PushNotificationLogs_Company_Type_Reference' AND object_id = OBJECT_ID(N'dbo.PushNotificationLogs'))
    CREATE INDEX IX_PushNotificationLogs_Company_Type_Reference ON dbo.PushNotificationLogs (CompanyId, TypeCode, ReferenceKey);
