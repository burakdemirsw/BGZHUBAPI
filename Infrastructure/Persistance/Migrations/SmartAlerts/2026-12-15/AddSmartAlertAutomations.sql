/*
    Akıllı Uyarılar: otomasyonlar. Firma konu (ürün / sipariş / müşteri) → olay (stok azaldı, sipariş iptal edildi …) →
    koşulları seçerek otomasyon kurar; Ticimax'in sipariş ve ürün bildirimi (webhook) gelince koşulu tutan otomasyon uyarı açar.
    Zamanlanmış kontrol (SMART_ALERT_CHECK) kalktı; o işin satırı API yayınlandıktan sonra elle silinir
    (RemoveSmartAlertCheckJob.sql).

      dbo.SmartAlertAutomations                  Otomasyon: ad, olay (TriggerCode = SmartAlertCodes.Triggers), açık / kapalı,
                                                 yalnız seçilen ürünler mi.
      dbo.SmartAlertAutomationValues             Otomasyonun sınırları (stok sınırı, düşüş oranı …); yazılmayan sınır varsayılanıdır.
      dbo.SmartAlertAutomationProducts           Otomasyon için elle seçilen ürün; ürün silinince satır da silinir.
      dbo.SmartAlertBlacklistCustomers.AutomationId
                                                 Müşteri listesi otomasyona bağlıdır; otomasyon silinince listesi de silinir.
      dbo.SmartAlerts.AutomationId               Uyarıyı açan otomasyon; otomasyon silinince boşalır, geçmiş uyarı kalır. Süren uyarı
                                                 otomasyon + konu başına tekildir (UX_SmartAlerts_OpenByAutomation); aynı olayla
                                                 birden çok otomasyon kurulabildiğinden şirket + olay + konu dizini kalkar.

    Eski kural tabloları (SmartAlertRuleSettings, SmartAlertRuleValues, SmartAlertRuleProducts) kaldırılır (kalan veri:
    2026-12-16/RemoveOldSmartAlertRules.sql); sipariş okuma kolonları yerinde durur, kod okumaz. Kurallar otomasyona
    taşınmaz: 2026-12-15'te uygulamayı kullanan tek şirketin kuralları kapalı, kara listesi boştu. Otomasyonu olmayan süren
    uyarılar (kalkan kurallarınki) her çalıştırmada kapanır.

    Ön koşul: 2026-12-14/AddSmartAlerts.sql, 2026-12-15/AddSmartAlertBlacklist.sql. İdempotenttir. API açılırken çalışır
    (gömülü: SmartAlertAutomations.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni
    olarak okur). Kolon boyları Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile
    aynıdır.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.SmartAlertAutomations', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertAutomations
        (
            Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertAutomations PRIMARY KEY DEFAULT NEWID(),
            CompanyId             UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertAutomations_Companies REFERENCES dbo.Companies (Id),
            Name                  NVARCHAR(100)    NOT NULL,
            TriggerCode           NVARCHAR(50)     NOT NULL,
            IsEnabled             BIT              NOT NULL CONSTRAINT DF_SmartAlertAutomations_IsEnabled DEFAULT 1,
            OnlySelectedProducts  BIT              NOT NULL CONSTRAINT DF_SmartAlertAutomations_OnlySelectedProducts DEFAULT 0,
            CreatedDate           DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomations_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate           DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomations_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_SmartAlertAutomations_CompanyId ON dbo.SmartAlertAutomations (CompanyId);
    END

    IF OBJECT_ID(N'dbo.SmartAlertAutomationValues', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertAutomationValues
        (
            Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertAutomationValues PRIMARY KEY DEFAULT NEWID(),
            AutomationId  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertAutomationValues_Automations REFERENCES dbo.SmartAlertAutomations (Id) ON DELETE CASCADE,
            ParameterKey  NVARCHAR(50)     NOT NULL,
            Value         INT              NOT NULL,
            CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomationValues_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomationValues_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertAutomationValues_Automation_Key ON dbo.SmartAlertAutomationValues (AutomationId, ParameterKey);
    END

    IF OBJECT_ID(N'dbo.SmartAlertAutomationProducts', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertAutomationProducts
        (
            Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertAutomationProducts PRIMARY KEY DEFAULT NEWID(),
            AutomationId  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertAutomationProducts_Automations REFERENCES dbo.SmartAlertAutomations (Id) ON DELETE CASCADE,
            ProductId     UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertAutomationProducts_Products REFERENCES dbo.SmartAlertProducts (Id) ON DELETE CASCADE,
            CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomationProducts_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomationProducts_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertAutomationProducts_Automation_Product ON dbo.SmartAlertAutomationProducts (AutomationId, ProductId);
        CREATE INDEX IX_SmartAlertAutomationProducts_ProductId ON dbo.SmartAlertAutomationProducts (ProductId);
    END

    -- Aynı çalıştırmada açılan tablo ve kolon derlemede görünmez; kolon, dizin ve veri işleri ayrı çalıştırılır.
    IF COL_LENGTH(N'dbo.SmartAlertBlacklistCustomers', N'AutomationId') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlertBlacklistCustomers
                ADD AutomationId UNIQUEIDENTIFIER NULL
                    CONSTRAINT FK_SmartAlertBlacklistCustomers_Automations REFERENCES dbo.SmartAlertAutomations (Id) ON DELETE CASCADE');

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SmartAlertBlacklistCustomers_AutomationId'
                   AND object_id = OBJECT_ID(N'dbo.SmartAlertBlacklistCustomers'))
        EXEC (N'CREATE INDEX IX_SmartAlertBlacklistCustomers_AutomationId ON dbo.SmartAlertBlacklistCustomers (AutomationId)');

    IF COL_LENGTH(N'dbo.SmartAlerts', N'AutomationId') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlerts
                ADD AutomationId UNIQUEIDENTIFIER NULL
                    CONSTRAINT FK_SmartAlerts_Automations REFERENCES dbo.SmartAlertAutomations (Id) ON DELETE SET NULL');

    -- Kalkan kuralların süren uyarıları kapanır; otomasyonun açtığı uyarı her zaman otomasyonunu taşır.
    EXEC (N'UPDATE dbo.SmartAlerts
            SET ResolvedDate = SYSUTCDATETIME(), UpdatedDate = SYSUTCDATETIME()
            WHERE ResolvedDate IS NULL AND AutomationId IS NULL');

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SmartAlerts_Open' AND object_id = OBJECT_ID(N'dbo.SmartAlerts'))
        DROP INDEX UX_SmartAlerts_Open ON dbo.SmartAlerts;

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SmartAlerts_Company_Rule_NotifiedDate' AND object_id = OBJECT_ID(N'dbo.SmartAlerts'))
        DROP INDEX IX_SmartAlerts_Company_Rule_NotifiedDate ON dbo.SmartAlerts;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SmartAlerts_OpenByAutomation' AND object_id = OBJECT_ID(N'dbo.SmartAlerts'))
        EXEC (N'CREATE UNIQUE INDEX UX_SmartAlerts_OpenByAutomation ON dbo.SmartAlerts (AutomationId, SubjectKey)
                WHERE ResolvedDate IS NULL AND AutomationId IS NOT NULL');

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SmartAlerts_Automation_NotifiedDate' AND object_id = OBJECT_ID(N'dbo.SmartAlerts'))
        EXEC (N'CREATE INDEX IX_SmartAlerts_Automation_NotifiedDate ON dbo.SmartAlerts (AutomationId, NotifiedDate) INCLUDE (SubjectKey)');

    -- Eski kural tabloları: kod okumaz, eski bir API açılışta boş kurmuş olabilir.
    IF OBJECT_ID(N'dbo.SmartAlertRuleProducts', N'U') IS NOT NULL
        DROP TABLE dbo.SmartAlertRuleProducts;

    IF OBJECT_ID(N'dbo.SmartAlertRuleValues', N'U') IS NOT NULL
        DROP TABLE dbo.SmartAlertRuleValues;

    IF OBJECT_ID(N'dbo.SmartAlertRuleSettings', N'U') IS NOT NULL
        DROP TABLE dbo.SmartAlertRuleSettings;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
