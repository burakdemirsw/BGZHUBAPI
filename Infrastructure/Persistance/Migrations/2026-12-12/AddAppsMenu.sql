/*
    Uygulamalar ekranının adresi /modules -> /apps oldu (client: login sonrası /apps açılır, /modules oraya yönlenir).
    Yetki kontrolü (RoleMenuService.IsUserAuthorizedMenuAsync) adresi menü kaydının Url'iyle birebir karşılaştırdığından
    /apps için menü kaydı yoksa girişten sonra /error/403 açılır.

    Canlıdaki API de aynı veritabanını kullanır ve canlıdaki client yayınlanana kadar /modules'u açar. Bu yüzden geçiş
    iki adımdır:
      1. (bu script) /modules'u gören rollere yan menüde görünmeyen (IsInvisible = 1) bir /apps kaydı eklenir.
         Eski client etkilenmez, yeni client /apps'i açabilir.
      2. Client /apps ile yayınlandıktan sonra SwitchModulesMenuToApps.sql çalıştırılır: /modules kaydı /apps olur,
         bu gizli kayıt silinir.

    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @modulesId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Url IN (N'/modules', N'modules') ORDER BY CreatedDate);

-- Kayıt zaten /apps'e çevrildiyse (2. adım çalıştıysa) eklenecek bir şey yoktur
IF @modulesId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/apps', N'apps'))
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    SELECT NEWID(), m.ParentId, N'Uygulamalar', N'Uygulamalar ekranı; /modules kaydı /apps''e çevrilene kadar gizli geçiş kaydı',
           N'/apps', m.Icon, m.OrderIndex, m.ColorCode, 0, 1, @now, @now, 0
    FROM dbo.Menus m
    WHERE m.Id = @modulesId;

-- /modules'u gören her rol /apps'i de görür
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, a.Id, 0, @now, @now
FROM dbo.RoleMenus src
CROSS JOIN dbo.Menus a
WHERE src.MenuId = @modulesId
  AND src.IsBlocked = 0
  AND a.Url = N'/apps'
  AND a.IsInvisible = 1
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = a.Id);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.IsBlocked, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
WHERE m.Url IN (N'/modules', N'modules', N'/apps', N'apps')
ORDER BY m.Url;
GO
