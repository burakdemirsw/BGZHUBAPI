/*
    AI Sohbet kısayolları: kayıtlı rapor "/ad" yazılınca AI çalışmadan çalışır.

    dbo.AiReports.Command    kısayolun adı, başında "/" olmadan (ör. trendyolticimaxkontrol); yoksa NULL. Kullanıcının kendi
                             kısayolları arasında tekildir (kod denetler); şirketin paylaşılan raporları da kısayolla açılır.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiReports.Command.sql, AiCostSchemaInstaller). Elle
    çalıştırmak da güvenlidir: tekrar çalıştırılabilir. Önkoşul: dbo.AiReports (AddAiReports.sql). Çalıştırma: sqlcmd -f 65001.
    GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.AiReports', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.AiReports', N'Command') IS NULL
    EXEC(N'ALTER TABLE dbo.AiReports ADD Command NVARCHAR(50) NULL;');

IF OBJECT_ID(N'dbo.AiReports', N'U') IS NOT NULL
    AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AiReports_Company_Command' AND object_id = OBJECT_ID(N'dbo.AiReports'))
    EXEC(N'CREATE INDEX IX_AiReports_Company_Command ON dbo.AiReports (CompanyId, Command);');
