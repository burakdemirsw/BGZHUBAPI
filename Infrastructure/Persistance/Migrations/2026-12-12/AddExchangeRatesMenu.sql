/*
    Kenar menü, "Kayıtlar" grubunda (AI İstek Logları'nın grubu) yalnız Sistem Yöneticisi'nin gördüğü sayfa:
      - Döviz Kurları  /admin/exchange-rates  (EXCHANGE_RATE_SYNC servisinin TCMB'den çektiği kurlar)
    Yetkiyi API verir (ExchangeRatesController [SystemAdminRequired]); menü yalnız gösterir.

    Grup, /admin/ai-request-logs menüsünün bağlı olduğu kayıttan bulunur; sayfa grubun sonuna eklenir.
    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/admin/ai-request-logs' AND ParentId IS NOT NULL);

IF @parentId IS NULL
    THROW 50001, N'"AI İstek Logları" menüsü (/admin/ai-request-logs) ya da bağlı olduğu grup bulunamadı.', 1;

DECLARE @orderIndex INT = (SELECT ISNULL(MAX(OrderIndex), 0) + 1 FROM dbo.Menus WHERE ParentId = @parentId);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/admin/exchange-rates')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Döviz Kurları', N'TCMB''den çekilen döviz kurları (yalnız Sistem Yöneticisi)',
            N'/admin/exchange-rates', N'fa-solid fa-money-bill-trend-up', @orderIndex, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription = N'Sistem Yöneticisi'
  AND m.Url = N'/admin/exchange-rates'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.Icon, m.OrderIndex, p.Name AS ParentName,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url = N'/admin/exchange-rates';
GO
