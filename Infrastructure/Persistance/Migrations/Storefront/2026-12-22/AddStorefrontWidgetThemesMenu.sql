/*
    Web Sitesi AI Asistanı → Tasarım Ayarları (/storefront/widget-themes): sohbet penceresinin temaları; bütün şirketlerde
    ortaktır, yalnız Sistem Yöneticisi görür (API'de de [SystemAdminRequired]).

      - Menü Ayarlar'ın (/storefront/settings) grubuna, ondan sonraya eklenir; varsa yeniden eklenmez.
      - Rol eşleşmesi: yalnız Sistem Yöneticisi.

    Çalıştırma: client yayınlandıktan sonra (menü yeni sayfayı açar). İdempotenttir. sqlcmd -f 65001
*/

SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/storefront/widget-themes';
DECLARE @parentId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/settings' AND ParentId IS NOT NULL);
DECLARE @order INT = (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Url = N'/storefront/settings' AND ParentId IS NOT NULL) + 1;
DECLARE @roleId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Roles WHERE RoleDescription = N'Sistem Yöneticisi');

IF @parentId IS NULL
    THROW 50001, N'Web Sitesi AI Asistanı menü grubu (/storefront/settings menüsünün üstü) bulunamadı.', 1;
IF @roleId IS NULL
    THROW 50002, N'Sistem Yöneticisi rolü bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Tasarım Ayarları', N'Sitedeki sohbet penceresinin temaları ve CSS''leri (bütün şirketler için ortak)',
            @url, N'fa-solid fa-palette', @order, NULL, 0, 0, @now, @now, 0);

DECLARE @menuId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url = @url);

IF NOT EXISTS (SELECT 1 FROM dbo.RoleMenus WHERE RoleId = @roleId AND MenuId = @menuId)
    INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @roleId, @menuId, 0, @now, @now);

COMMIT TRANSACTION;
