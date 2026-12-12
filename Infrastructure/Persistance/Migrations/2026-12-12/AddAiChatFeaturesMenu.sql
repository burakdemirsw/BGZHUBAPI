/*
    Kenar menü, AI Sohbet başlığında (Eklentiler'in grubu) yalnız Sistem Yöneticisi'nin gördüğü sayfa:
      - Eklenti Özellikleri  /ai-chat/features  (sohbet ekranındaki "Neler yapabilirim?" listesi;
        dbo.ExtensionChatFeatures + ExtensionDefinitions.ChatSummary / ChatNote).
    Yetkiyi API verir: liste herkese açık (sohbet okur), ekleme / değiştirme / silme yalnız Sistem Yöneticisi.

    Grup, /ai-chat/extensions menüsünün bağlı olduğu kayıttan bulunur. Sayfa kurulumdan (/ai-chat/setup) önceye eklenir,
    kurulum yine en sona alınır.
    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/ai-chat/extensions' AND ParentId IS NOT NULL);

IF @parentId IS NULL
    THROW 50001, N'"AI Sohbet Eklentileri" menüsü (/ai-chat/extensions) ya da bağlı olduğu grup bulunamadı.', 1;

DECLARE @orderIndex INT =
    (SELECT ISNULL(MAX(OrderIndex), 0) + 1 FROM dbo.Menus WHERE ParentId = @parentId AND Url NOT LIKE N'%/setup');

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/ai-chat/features')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Eklenti Özellikleri', N'AI Sohbet''te eklentiyle neler yapılabildiği (yalnız Sistem Yöneticisi)',
            N'/ai-chat/features', N'fa-solid fa-list-check', @orderIndex, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription = N'Sistem Yöneticisi'
  AND m.Url = N'/ai-chat/features'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

-- Kurulum sihirbazı uygulamanın menüsünde en sonda kalır (MoveSetupMenusLast.sql ile aynı kural).
UPDATE s
SET OrderIndex = x.MaxOrderIndex + 1,
    UpdatedDate = @now
FROM dbo.Menus s
CROSS APPLY (
    SELECT MAX(o.OrderIndex) AS MaxOrderIndex
    FROM dbo.Menus o
    WHERE o.ParentId = s.ParentId AND o.Id <> s.Id
) x
WHERE s.ParentId = @parentId
  AND s.Url LIKE N'%/setup'
  AND x.MaxOrderIndex IS NOT NULL
  AND s.OrderIndex <= x.MaxOrderIndex;

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.Icon, m.OrderIndex, p.Name AS ParentName,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.ParentId = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/ai-chat/features')
ORDER BY m.OrderIndex;
GO
