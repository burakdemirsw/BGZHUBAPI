/*
    Kenar menü, AI Sohbet başlığında (Eklentiler'in grubu) yeni sayfa:
      - Bilgi Bankası  /ai-chat/knowledge  (AI Sohbet'in talimatları ve firma bilgileri; ortak bilgi bankası
        dbo.KnowledgeBaseEntries, uygulama AI_CHAT).
    Sayfayı AI Sohbet Eklentileri'ni (/ai-chat/extensions) gören roller görür. Yetkiyi API verir: genel kayıtları ve
    talimatları yalnız Sistem Yöneticisi değiştirir; menü yalnız gösterir.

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

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/ai-chat/knowledge')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Bilgi Bankası', N'AI Sohbet''in uyduğu talimatlar ve firmanın bilgileri',
            N'/ai-chat/knowledge', N'fa-solid fa-book-open', @orderIndex, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM dbo.RoleMenus src
JOIN dbo.Menus ext ON ext.Id = src.MenuId AND ext.Url = N'/ai-chat/extensions'
CROSS JOIN dbo.Menus m
WHERE m.Url = N'/ai-chat/knowledge'
  AND src.IsBlocked = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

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
WHERE m.ParentId = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/ai-chat/knowledge')
ORDER BY m.OrderIndex;
GO
