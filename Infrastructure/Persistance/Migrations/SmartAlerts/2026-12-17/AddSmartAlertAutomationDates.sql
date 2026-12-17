/*
    Akıllı Uyarılar: otomasyonun başlangıç ve bitiş tarihi (ikisi de isteğe bağlı).

      dbo.SmartAlertAutomations.StartDate  Otomasyonun çalışmaya başladığı gün (Türkiye günü); boşsa kurulunca başlar.
      dbo.SmartAlertAutomations.EndDate    Çalıştığı son gün (dahil); boşsa kapatılana kadar çalışır.

    Var olan otomasyonlarda ikisi de boş kalır: davranışları değişmez.

    Ön koşul: 2026-12-15/AddSmartAlertAutomations.sql. İdempotenttir. API açılırken çalışır (gömülü:
    SmartAlertAutomationDates.Fields.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak
    okur).
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.SmartAlertAutomations', N'StartDate') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlertAutomations ADD StartDate DATE NULL');

    IF COL_LENGTH(N'dbo.SmartAlertAutomations', N'EndDate') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlertAutomations ADD EndDate DATE NULL');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
