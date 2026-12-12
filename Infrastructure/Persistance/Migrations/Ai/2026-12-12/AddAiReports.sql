/*
    AI Sohbet'in özel raporları.

    dbo.AiReports            kaydedilen rapor. Sonuç değil tarif saklanır (DefinitionJson); rapor her açıldığında kaynak
                             listeler yeniden okunur. Yalnız yazan görür, IsShared ise şirketi de görür.
    dbo.AiReportSchedules    raporun zamanlanmış mailleri; bir raporun birden çok zamanlaması olabilir, rapor silinince
                             silinir. NextRunDate UTC'dir, SendMinute ve RunDate (tek seferlik gönderimin günü) Türkiye
                             saatidir. Tek seferlik zamanlama gönderilince silinir.
    dbo.AiReportDeliveries   gönderim kaydı (alıcılar, sonuç). Rapora FK yoktur: rapor silinse de kalır, şirketin günlük
                             mail sınırı buradan sayılır.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiReports.Tables.sql, AiCostSchemaInstaller). Elle
    çalıştırmak da güvenlidir: tekrar çalıştırılabilir ve tek transaction içinde çalışır. Önkoşul: dbo.Companies,
    dbo.Users. Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.AiReports', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiReports
        (
            Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiReports PRIMARY KEY DEFAULT NEWID(),
            CompanyId      UNIQUEIDENTIFIER NOT NULL,
            CreatedUserId  UNIQUEIDENTIFIER NOT NULL,
            Name           NVARCHAR(150)    NOT NULL,
            Description    NVARCHAR(500)    NULL,
            IsShared       BIT              NOT NULL CONSTRAINT DF_AiReports_IsShared DEFAULT 0,
            DefinitionJson NVARCHAR(MAX)    NOT NULL,
            SupportsPeriod BIT              NOT NULL CONSTRAINT DF_AiReports_SupportsPeriod DEFAULT 0,
            FixedRange     NVARCHAR(50)     NULL,
            ConversationId UNIQUEIDENTIFIER NULL,
            LastRunDate    DATETIME2        NULL,
            LastRowCount   INT              NULL,
            CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiReports_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiReports_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT FK_AiReports_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
            CONSTRAINT FK_AiReports_Users FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id)
        );
        CREATE INDEX IX_AiReports_Company_User ON dbo.AiReports (CompanyId, CreatedUserId);
    END;

    IF OBJECT_ID(N'dbo.AiReportSchedules', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiReportSchedules
        (
            Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiReportSchedules PRIMARY KEY DEFAULT NEWID(),
            ReportId       UNIQUEIDENTIFIER NOT NULL,
            Frequency      NVARCHAR(20)     NOT NULL,
            RunDate        DATE             NULL,
            DayOfWeek      INT              NULL,
            DayOfMonth     INT              NULL,
            SendMinute     INT              NOT NULL,
            Recipients     NVARCHAR(3000)   NOT NULL,
            Note           NVARCHAR(500)    NULL,
            SkipIfEmpty    BIT              NOT NULL CONSTRAINT DF_AiReportSchedules_SkipIfEmpty DEFAULT 0,
            IsActive       BIT              NOT NULL CONSTRAINT DF_AiReportSchedules_IsActive DEFAULT 1,
            NextRunDate    DATETIME2        NOT NULL,
            FailedAttempts INT              NOT NULL CONSTRAINT DF_AiReportSchedules_FailedAttempts DEFAULT 0,
            CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiReportSchedules_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiReportSchedules_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT FK_AiReportSchedules_AiReports FOREIGN KEY (ReportId) REFERENCES dbo.AiReports (Id) ON DELETE CASCADE
        );
        CREATE INDEX IX_AiReportSchedules_Due ON dbo.AiReportSchedules (IsActive, NextRunDate);
    END;

    -- Tablonun ilk hâli rapor başına tek zamanlama tutuyordu, tek seferlik gönderim yoktu.
    IF COL_LENGTH(N'dbo.AiReportSchedules', N'RunDate') IS NULL
        ALTER TABLE dbo.AiReportSchedules ADD RunDate DATE NULL;

    IF OBJECT_ID(N'dbo.UQ_AiReportSchedules_Report', N'UQ') IS NOT NULL
        ALTER TABLE dbo.AiReportSchedules DROP CONSTRAINT UQ_AiReportSchedules_Report;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AiReportSchedules') AND name = N'IX_AiReportSchedules_Report')
        CREATE INDEX IX_AiReportSchedules_Report ON dbo.AiReportSchedules (ReportId);

    IF OBJECT_ID(N'dbo.AiReportDeliveries', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiReportDeliveries
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiReportDeliveries PRIMARY KEY DEFAULT NEWID(),
            ReportId     UNIQUEIDENTIFIER NOT NULL,
            CompanyId    UNIQUEIDENTIFIER NOT NULL,
            UserId       UNIQUEIDENTIFIER NOT NULL,
            IsScheduled  BIT              NOT NULL CONSTRAINT DF_AiReportDeliveries_IsScheduled DEFAULT 0,
            Status       NVARCHAR(20)     NOT NULL,
            Recipients   NVARCHAR(3000)   NOT NULL,
            SentCount    INT              NOT NULL CONSTRAINT DF_AiReportDeliveries_SentCount DEFAULT 0,
            [RowCount]   INT              NULL,
            ErrorMessage NVARCHAR(500)    NULL,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_AiReportDeliveries_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_AiReportDeliveries_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_AiReportDeliveries_Report ON dbo.AiReportDeliveries (ReportId, CreatedDate);
        CREATE INDEX IX_AiReportDeliveries_Company ON dbo.AiReportDeliveries (CompanyId, CreatedDate) INCLUDE (SentCount);
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
