/*
    Akıllı Uyarılar: ürün grupları. Firma ürünlerini adlandırdığı gruplarda toplar (ör. "Çok Satanlar") ve otomasyonda tek
    tek ürün yerine grubu seçer; gruba ürün eklenince ya da çıkarılınca onu kullanan otomasyonlar hemen değişikliği görür.

      dbo.SmartAlertProductGroups               Grup: şirket + ad (şirkette tekil).
      dbo.SmartAlertProductGroupItems           Gruptaki ürün; grup ya da ürün silinince satır da silinir.
      dbo.SmartAlertAutomationProductGroups     Otomasyonun izlediği grup; otomasyon silinince satır silinir. Otomasyonda
                                                kullanılan grup silinmez (FK ON DELETE NO ACTION; servis de engeller).

    Ön koşul: 2026-12-14/AddSmartAlerts.sql, 2026-12-15/AddSmartAlertAutomations.sql. İdempotenttir. API açılırken çalışır
    (gömülü: SmartAlertProductGroups.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni
    olarak okur). Kolon boyları Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile
    aynıdır.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.SmartAlertProductGroups', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertProductGroups
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertProductGroups PRIMARY KEY DEFAULT NEWID(),
            CompanyId    UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertProductGroups_Companies REFERENCES dbo.Companies (Id),
            Name         NVARCHAR(100)    NOT NULL,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProductGroups_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProductGroups_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertProductGroups_Company_Name ON dbo.SmartAlertProductGroups (CompanyId, Name);
    END

    IF OBJECT_ID(N'dbo.SmartAlertProductGroupItems', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertProductGroupItems
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertProductGroupItems PRIMARY KEY DEFAULT NEWID(),
            GroupId      UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertProductGroupItems_Groups REFERENCES dbo.SmartAlertProductGroups (Id) ON DELETE CASCADE,
            ProductId    UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertProductGroupItems_Products REFERENCES dbo.SmartAlertProducts (Id) ON DELETE CASCADE,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProductGroupItems_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProductGroupItems_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertProductGroupItems_Group_Product ON dbo.SmartAlertProductGroupItems (GroupId, ProductId);
        CREATE INDEX IX_SmartAlertProductGroupItems_ProductId ON dbo.SmartAlertProductGroupItems (ProductId);
    END

    IF OBJECT_ID(N'dbo.SmartAlertAutomationProductGroups', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertAutomationProductGroups
        (
            Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertAutomationProductGroups PRIMARY KEY DEFAULT NEWID(),
            AutomationId  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertAutomationProductGroups_Automations REFERENCES dbo.SmartAlertAutomations (Id) ON DELETE CASCADE,
            GroupId       UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertAutomationProductGroups_Groups REFERENCES dbo.SmartAlertProductGroups (Id),
            CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomationProductGroups_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertAutomationProductGroups_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertAutomationProductGroups_Automation_Group ON dbo.SmartAlertAutomationProductGroups (AutomationId, GroupId);
        CREATE INDEX IX_SmartAlertAutomationProductGroups_GroupId ON dbo.SmartAlertAutomationProductGroups (GroupId);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
