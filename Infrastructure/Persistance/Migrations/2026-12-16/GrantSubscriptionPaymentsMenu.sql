/*
    Ödemelerim (/subscription/payments) menüsünü Aboneliğim'i (/subscription) gören bütün rollere açar (Şirket Yöneticisi dahil).
    Client yayınlandıktan SONRA, hemen çalıştırılır; önce çalıştırılırsa müşteri menüde açılmayan bir sayfa görür.
    Önkoşul: AddSubscriptionPaymentsMenu.sql. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus subscription ON subscription.Id = rm.MenuId AND subscription.Url = N'/subscription'
      WHERE rm.IsBlocked = 0) src
CROSS JOIN dbo.Menus m
WHERE m.Url = N'/subscription/payments'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);
GO
