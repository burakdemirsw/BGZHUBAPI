/*
    Kenar menü: Eklenti Kategorileri'nin (/admin/extension-categories) grubunda, hemen altında, yalnız Sistem
    Yöneticisi'nin gördüğü sayfa:
      - Eklenti Tipleri  /admin/extension-types  (bağlantı tipleri: API, Webhook, MCP ...)
    Yetkiyi API verir (CompanyExtensionsController types* yazma uçları [SystemAdminRequired]); menü yalnız gösterir.

    Grup ve sıra Eklenti Kategorileri menüsünden bulunur; aynı gruptaki sonraki menüler bir sıra aşağı kayar
    (yalnız menü ilk eklendiğinde). İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi
    tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER;
DECLARE @categoriesOrder INT;

SELECT TOP 1 @parentId = ParentId, @categoriesOrder = OrderIndex
FROM dbo.Menus
WHERE Url = N'/admin/extension-categories' AND ParentId IS NOT NULL;

IF @parentId IS NULL
    THROW 50001, N'"Eklenti Kategorileri" menüsü (/admin/extension-categories) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/admin/extension-types')
BEGIN
    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @parentId AND OrderIndex > @categoriesOrder;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Eklenti Tipleri', N'Eklentilerin bağlantı tipleri: API, Webhook, MCP (yalnız Sistem Yöneticisi)',
            N'/admin/extension-types', N'fa-solid fa-plug', @categoriesOrder + 1, NULL, 0, 0, @now, @now, 0);
END

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription = N'Sistem Yöneticisi'
  AND m.Url = N'/admin/extension-types'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.Icon, m.OrderIndex, p.Name AS ParentName,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/admin/extension-categories', N'/admin/extension-types')
ORDER BY m.OrderIndex;
GO
