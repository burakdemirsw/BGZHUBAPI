/*
    E-Ticaret SMS (OrderSms): Ticimax bildirimi (webhook) ve şirket bazında geriye bakma süresi.

      dbo.OrderSmsSettings        + LookbackHours (1-168, varsayılan 24): son bu kadar saatte durumu değişen siparişlere
                                    SMS gider; tarama penceresi ve bildirim bundan eskiye gitmez.
                                  - WebhookUserName / WebhookPasswordHash (ilk sürümde eklenmişti) kaldırılır: bildirim
                                    kimliği Ticimax bağlantısına taşındı (Extension/2026-12-12/AddExtensionWebhooks.sql).
                                    Kolonlarda değer varsa kaldırılmaz, hata yazılır.
      dbo.OrderSmsWebhookEvents   E-Ticaret SMS'e verilen sipariş bildirimleri. StatusCode: 1 bekliyor, 2 işlendi (SMS kaydı açıldı), 3 atlandı,
                                  4 başarısız (arka plan işi yeniden dener). 30 günden eskileri arka plan işi siler.
      dbo.BackgroundJobSettingDefinitions
                                  ORDER_SMS_DISPATCH işinin MaxWindowHours parametresi kaldırılır (geriye bakma süresi
                                  şirket ayarına taşındı); değer satırları da silinir. Yeni WebhookFallbackScanMinutes
                                  parametresi API açılışında kendiliğinden eklenir.

    Kolon boyları OrderSms.Persistance/Context/Configurations/OrderSmsConfigurations.cs ile aynıdır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.OrderSmsSettings', N'LookbackHours') IS NULL
    ALTER TABLE dbo.OrderSmsSettings
        ADD LookbackHours INT NOT NULL CONSTRAINT DF_OrderSmsSettings_LookbackHours DEFAULT 24;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_OrderSmsSettings_LookbackHours')
    ALTER TABLE dbo.OrderSmsSettings
        ADD CONSTRAINT CK_OrderSmsSettings_LookbackHours CHECK (LookbackHours BETWEEN 1 AND 168);
GO

/* Bildirim kimliği Ticimax bağlantısına taşındı: E-Ticaret SMS'teki ilk sürüm kolonları boşsa kaldırılır. */
IF COL_LENGTH(N'dbo.OrderSmsSettings', N'WebhookUserName') IS NOT NULL
   OR COL_LENGTH(N'dbo.OrderSmsSettings', N'WebhookPasswordHash') IS NOT NULL
BEGIN
    DECLARE @filled INT;
    EXEC sp_executesql
        N'SELECT @n = COUNT(*) FROM dbo.OrderSmsSettings WHERE WebhookUserName IS NOT NULL OR WebhookPasswordHash IS NOT NULL',
        N'@n INT OUTPUT', @n = @filled OUTPUT;
    IF @filled > 0
    BEGIN
        RAISERROR(N'OrderSmsSettings.WebhookUserName / WebhookPasswordHash dolu; kolonlar kaldırılmadı.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'UX_OrderSmsSettings_WebhookUserName' AND object_id = OBJECT_ID(N'dbo.OrderSmsSettings'))
        DROP INDEX UX_OrderSmsSettings_WebhookUserName ON dbo.OrderSmsSettings;
    IF COL_LENGTH(N'dbo.OrderSmsSettings', N'WebhookUserName') IS NOT NULL
        ALTER TABLE dbo.OrderSmsSettings DROP COLUMN WebhookUserName;
    IF COL_LENGTH(N'dbo.OrderSmsSettings', N'WebhookPasswordHash') IS NOT NULL
        ALTER TABLE dbo.OrderSmsSettings DROP COLUMN WebhookPasswordHash;
END
GO

IF OBJECT_ID(N'dbo.OrderSmsWebhookEvents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsWebhookEvents
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsWebhookEvents PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        SourceCompanyExtensionId UNIQUEIDENTIFIER NULL,
        ProviderCode             NVARCHAR(50)     NOT NULL,
        OrderNumber              NVARCHAR(100)    NOT NULL,
        ExternalOrderId          NVARCHAR(50)     NULL,
        ProviderStatusCode       NVARCHAR(50)     NOT NULL,
        Payload                  NVARCHAR(2000)   NULL,
        StatusCode               TINYINT          NOT NULL CONSTRAINT DF_OrderSmsWebhookEvents_StatusCode DEFAULT 1,
        ResultMessage            NVARCHAR(500)    NULL,
        TryCount                 INT              NOT NULL CONSTRAINT DF_OrderSmsWebhookEvents_TryCount DEFAULT 0,
        LastTryDate              DATETIME2        NULL,
        ProcessedDate            DATETIME2        NULL,
        OrderSmsMessageId        UNIQUEIDENTIFIER NULL,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsWebhookEvents_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsWebhookEvents_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_OrderSmsWebhookEvents_Status CHECK (StatusCode IN (1, 2, 3, 4)),
        CONSTRAINT FK_OrderSmsWebhookEvents_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
    CREATE INDEX IX_OrderSmsWebhookEvents_Company_Status ON dbo.OrderSmsWebhookEvents (CompanyId, StatusCode);
    CREATE INDEX IX_OrderSmsWebhookEvents_Source_Created ON dbo.OrderSmsWebhookEvents (SourceCompanyExtensionId, CreatedDate);
    CREATE INDEX IX_OrderSmsWebhookEvents_Created ON dbo.OrderSmsWebhookEvents (CreatedDate);
END
GO

/* Geriye bakma süresi şirket ayarına taşındı: işin eski parametresi ve değeri kaldırılır. */
DECLARE @obsolete TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @obsolete (Id)
SELECT d.Id
FROM dbo.BackgroundJobSettingDefinitions d
JOIN dbo.BackgroundJobs j ON j.Id = d.BackgroundJobId
WHERE j.Code = N'ORDER_SMS_DISPATCH' AND d.[Key] = N'MaxWindowHours';

IF EXISTS (SELECT 1 FROM @obsolete)
BEGIN
    IF OBJECT_ID(N'dbo.BackgroundJobExtensionSettings', N'U') IS NOT NULL
        DELETE FROM dbo.BackgroundJobExtensionSettings WHERE BackgroundJobSettingDefinitionId IN (SELECT Id FROM @obsolete);
    DELETE FROM dbo.BackgroundJobSettings WHERE SettingDefinitionId IN (SELECT Id FROM @obsolete);
    DELETE FROM dbo.BackgroundJobSettingDefinitions WHERE Id IN (SELECT Id FROM @obsolete);
END
GO
