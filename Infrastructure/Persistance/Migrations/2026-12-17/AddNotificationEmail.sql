-- Bildirimin mail olarak da gitmesi. Projeye gömülüdür: API açılırken PushNotificationSchemaInstaller ekler.
-- Yalnız kolon ekler, tekrar çalıştırılabilir; eski API sürümü bu kolonlarla da çalışır (varsayılan 0).
--   PushNotificationTypes.SupportsEmail            : bildirim mail olarak da alınabilir (kodda tanımlıdır)
--   CompanyPushNotificationSettings.IsEmailEnabled : şirket bu bildirimi mail olarak da alıyor

IF COL_LENGTH(N'dbo.PushNotificationTypes', N'SupportsEmail') IS NULL
    ALTER TABLE dbo.PushNotificationTypes
        ADD SupportsEmail BIT NOT NULL CONSTRAINT DF_PushNotificationTypes_SupportsEmail DEFAULT (0);

IF COL_LENGTH(N'dbo.CompanyPushNotificationSettings', N'IsEmailEnabled') IS NULL
    ALTER TABLE dbo.CompanyPushNotificationSettings
        ADD IsEmailEnabled BIT NOT NULL CONSTRAINT DF_CompanyPushNotificationSettings_IsEmailEnabled DEFAULT (0);
