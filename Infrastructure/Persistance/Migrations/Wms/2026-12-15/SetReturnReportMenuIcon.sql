/*
    Kenar menü, "İade İşlemleri" grubu: Raporlar (/otp/reports) gruptaki diğer menüler gibi nokta simgesi alır.

    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

UPDATE dbo.Menus
SET Icon = N'fa-solid fa-circle', UpdatedDate = GETDATE()
WHERE Url = N'/otp/reports' AND ISNULL(Icon, N'') <> N'fa-solid fa-circle';
GO
