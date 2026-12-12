/*
    Aboneliğim (/subscription) menüsünü Şirket Yöneticisi'ne açar. Uygulama ve API yayınlandıktan SONRA çalıştırılır;
    önce çalıştırılırsa müşteri menüde açılmayan bir sayfa görür.
    Önkoşul: AddSubscriptionMenu.sql. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
JOIN dbo.Menus m ON m.Url = N'/subscription'
WHERE r.RoleDescription = N'Şirket Yöneticisi'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);
GO
