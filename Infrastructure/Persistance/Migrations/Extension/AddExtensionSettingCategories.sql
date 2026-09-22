/*
    Extension ayar alanı kategorileri + arka plan işlerinin şirket bazında açılıp kapanması.

    dbo.ExtensionSettingCategories         ayar alanı grupları (connection: Bağlantı Bilgileri, automation: Otomasyon ...);
                                           tüm extension'lar için ortak kod tablosu
    dbo.ExtensionSettingDefinitions        + CategoryCode → ExtensionSettingCategories (Code) FK; mevcut alanlar
                                           (api_key, seller_id ...) "connection" kategorisine alınır
    dbo.BackgroundJobExtensionSettings     iş parametresi ↔ extension ayar tanımı çapraz tablosu (iki taraf Id ile bağlı).
                                           Bağlı parametrenin değeri şirket bazında, o extension ayarının şirket değeriyle ezilir.

    Soru senkronu için: Trendyol ve Hepsiburada'ya "Otomasyon" kategorisinde question_sync_enabled (varsayılan false)
    alanı açılır ve MARKETPLACE_QUESTION_SYNC.IsCompanySyncEnabled parametresine bağlanır. Arka plan işi yalnızca
    bu alanı açık olan şirketlerin sorularını çeker; şirket değeri dbo.CompanyExtensionSettings'e yazılır.

    Önkoşul: Migrations/AddBackgroundJobs.sql (dbo.BackgroundJobSettingDefinitions) çalıştırılmış olmalı.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.BackgroundJobSettingDefinitions', N'U') IS NULL
BEGIN
    RAISERROR(N'Önce Migrations/AddBackgroundJobs.sql çalıştırılmalı (dbo.BackgroundJobSettingDefinitions yok).', 16, 1);
    SET NOEXEC ON;
END
GO

-- 1) Ayar kategorileri
IF OBJECT_ID(N'dbo.ExtensionSettingCategories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExtensionSettingCategories
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExtensionSettingCategories PRIMARY KEY DEFAULT NEWID(),
        Code        NVARCHAR(50)     NOT NULL,
        Name        NVARCHAR(150)    NOT NULL,
        Description NVARCHAR(500)    NULL,
        SortOrder   INT              NOT NULL CONSTRAINT DF_ExtensionSettingCategories_SortOrder DEFAULT 0,
        IsActive    BIT              NOT NULL CONSTRAINT DF_ExtensionSettingCategories_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionSettingCategories_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionSettingCategories_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_ExtensionSettingCategories_Code UNIQUE (Code)
    );
END
GO

MERGE dbo.ExtensionSettingCategories AS target
USING (VALUES
    (N'connection', N'Bağlantı Bilgileri', N'Sağlayıcıya bağlanmak için gereken bilgiler (API anahtarı, satıcı no ...).', 10),
    (N'automation', N'Otomasyon',          N'Şirket bazında açılıp kapanan otomatik işlemler (soru senkronu ...).',       20)
) AS source (Code, Name, Description, SortOrder)
ON target.Code = source.Code
WHEN NOT MATCHED THEN
    INSERT (Id, Code, Name, Description, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.Code, source.Name, source.Description, source.SortOrder, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- 2) Ayar alanlarına kategori; mevcut alanlar bağlantı bilgisidir
IF COL_LENGTH(N'dbo.ExtensionSettingDefinitions', N'CategoryCode') IS NULL
BEGIN
    ALTER TABLE dbo.ExtensionSettingDefinitions
        ADD CategoryCode NVARCHAR(50) NOT NULL CONSTRAINT DF_ExtensionSettingDefinitions_CategoryCode DEFAULT N'connection';
END
GO

IF OBJECT_ID(N'dbo.FK_ExtensionSettingDefinitions_ExtensionSettingCategories', N'F') IS NULL
BEGIN
    ALTER TABLE dbo.ExtensionSettingDefinitions
        ADD CONSTRAINT FK_ExtensionSettingDefinitions_ExtensionSettingCategories
        FOREIGN KEY (CategoryCode) REFERENCES dbo.ExtensionSettingCategories (Code);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ExtensionSettingDefinitions_CategoryCode' AND object_id = OBJECT_ID(N'dbo.ExtensionSettingDefinitions'))
    CREATE INDEX IX_ExtensionSettingDefinitions_CategoryCode ON dbo.ExtensionSettingDefinitions (CategoryCode);
GO

-- 3) Otomasyon alanı: müşteri soruları otomatik çekilsin (şirket bazında; varsayılan kapalı)
MERGE dbo.ExtensionSettingDefinitions AS target
USING (
    SELECT d.Id AS ExtensionId, v.[Key], v.DisplayName, v.Placeholder
    FROM (VALUES
        (N'trendyol',    N'question_sync_enabled', N'Müşteri soruları otomatik çekilsin', N'Açıksa arka plan işi Trendyol sorularını düzenli çeker.'),
        (N'hepsiburada', N'question_sync_enabled', N'Müşteri soruları otomatik çekilsin', N'Açıksa arka plan işi Hepsiburada Satıcıya Sor sorularını düzenli çeker.')
    ) AS v (ExtensionCode, [Key], DisplayName, Placeholder)
    INNER JOIN dbo.ExtensionDefinitions d ON d.Code = v.ExtensionCode
) AS source
ON target.ExtensionId = source.ExtensionId AND target.[Key] = source.[Key]
WHEN NOT MATCHED THEN
    INSERT (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.ExtensionId, source.[Key], N'automation', source.DisplayName, N'switch', 0, source.Placeholder, N'false', 100, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- 4) İş parametresi ↔ extension ayar tanımı çapraz tablosu
IF OBJECT_ID(N'dbo.BackgroundJobExtensionSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BackgroundJobExtensionSettings
    (
        Id                               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_BackgroundJobExtensionSettings PRIMARY KEY DEFAULT NEWID(),
        BackgroundJobSettingDefinitionId UNIQUEIDENTIFIER NOT NULL,
        ExtensionSettingDefinitionId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                      DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobExtensionSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate                      DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobExtensionSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_BackgroundJobExtensionSettings_JobSetting_ExtensionSetting UNIQUE (BackgroundJobSettingDefinitionId, ExtensionSettingDefinitionId),
        CONSTRAINT FK_BackgroundJobExtensionSettings_BackgroundJobSettingDefinitions FOREIGN KEY (BackgroundJobSettingDefinitionId)
            REFERENCES dbo.BackgroundJobSettingDefinitions (Id) ON DELETE CASCADE,
        CONSTRAINT FK_BackgroundJobExtensionSettings_ExtensionSettingDefinitions FOREIGN KEY (ExtensionSettingDefinitionId)
            REFERENCES dbo.ExtensionSettingDefinitions (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_BackgroundJobExtensionSettings_ExtensionSettingDefinitionId ON dbo.BackgroundJobExtensionSettings (ExtensionSettingDefinitionId);
END
GO

-- 5) Soru senkronu: IsCompanySyncEnabled ↔ trendyol/hepsiburada question_sync_enabled
MERGE dbo.BackgroundJobExtensionSettings AS target
USING (
    SELECT jd.Id AS BackgroundJobSettingDefinitionId, ed.Id AS ExtensionSettingDefinitionId
    FROM dbo.BackgroundJobSettingDefinitions jd
    INNER JOIN dbo.BackgroundJobs j ON j.Id = jd.BackgroundJobId
    INNER JOIN dbo.ExtensionSettingDefinitions ed ON ed.[Key] = N'question_sync_enabled'
    INNER JOIN dbo.ExtensionDefinitions e ON e.Id = ed.ExtensionId AND e.Code IN (N'trendyol', N'hepsiburada')
    WHERE j.Code = N'MARKETPLACE_QUESTION_SYNC' AND jd.[Key] = N'IsCompanySyncEnabled'
) AS source
ON target.BackgroundJobSettingDefinitionId = source.BackgroundJobSettingDefinitionId
   AND target.ExtensionSettingDefinitionId = source.ExtensionSettingDefinitionId
WHEN NOT MATCHED THEN
    INSERT (Id, BackgroundJobSettingDefinitionId, ExtensionSettingDefinitionId, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.BackgroundJobSettingDefinitionId, source.ExtensionSettingDefinitionId, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

SET NOEXEC OFF;
GO

/*
    Şirket için soruları otomatik çekmeyi aç (CompanyExtensionSettings: şirket + extension + alan):

    DECLARE @CompanyId UNIQUEIDENTIFIER = '...';
    MERGE dbo.CompanyExtensionSettings AS t
    USING (SELECT @CompanyId AS CompanyId, d.Id AS ExtensionId FROM dbo.ExtensionDefinitions d WHERE d.Code = N'trendyol') AS s
    ON t.CompanyId = s.CompanyId AND t.ExtensionId = s.ExtensionId AND t.[Key] = N'question_sync_enabled'
    WHEN MATCHED THEN UPDATE SET [Value] = N'true', UpdatedDate = SYSUTCDATETIME()
    WHEN NOT MATCHED THEN INSERT (Id, CompanyId, ExtensionId, [Key], [Value], CreatedDate, UpdatedDate)
        VALUES (NEWID(), s.CompanyId, s.ExtensionId, N'question_sync_enabled', N'true', SYSUTCDATETIME(), SYSUTCDATETIME());

    Bağlar:
    SELECT j.Code, jd.[Key] AS JobSetting, e.Code AS Extension, ed.[Key] AS ExtensionSetting, ed.CategoryCode, ed.DefaultValue
    FROM dbo.BackgroundJobExtensionSettings l
    JOIN dbo.BackgroundJobSettingDefinitions jd ON jd.Id = l.BackgroundJobSettingDefinitionId
    JOIN dbo.BackgroundJobs j ON j.Id = jd.BackgroundJobId
    JOIN dbo.ExtensionSettingDefinitions ed ON ed.Id = l.ExtensionSettingDefinitionId
    JOIN dbo.ExtensionDefinitions e ON e.Id = ed.ExtensionId;
*/
