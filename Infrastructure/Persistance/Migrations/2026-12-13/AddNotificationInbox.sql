-- Uygulama içindeki bildirim listesi (zil simgesi). Projeye gömülüdür: API açılırken PushNotificationSchemaInstaller
-- tablo yoksa kurar. Tekrar çalıştırılabilir; elle çalıştırmak da güvenlidir.
--   NotificationInboxItems : kullanıcıya giden bildirimler (alıcı başına satır; 30 günden eskisini API siler)

IF OBJECT_ID(N'dbo.NotificationInboxItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NotificationInboxItems
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_NotificationInboxItems PRIMARY KEY,
        UserId      UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_NotificationInboxItems_Users REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        Title       NVARCHAR(120)    NOT NULL,
        Body        NVARCHAR(200)    NULL,
        Url         NVARCHAR(500)    NOT NULL,
        Tag         NVARCHAR(200)    NULL,
        IsRead      BIT              NOT NULL CONSTRAINT DF_NotificationInboxItems_IsRead DEFAULT (0),
        ReadDate    DATETIME2        NULL,
        CreatedDate DATETIME2        NOT NULL,
        UpdatedDate DATETIME2        NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_NotificationInboxItems_User_Created' AND object_id = OBJECT_ID(N'dbo.NotificationInboxItems'))
    CREATE INDEX IX_NotificationInboxItems_User_Created ON dbo.NotificationInboxItems (UserId, CreatedDate DESC) INCLUDE (IsRead, Tag);
