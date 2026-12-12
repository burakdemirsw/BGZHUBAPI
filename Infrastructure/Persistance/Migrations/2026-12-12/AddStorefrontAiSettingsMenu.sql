/*
    Kenar menü, E-Ticaret AI Asistanı başlığında (Bilgi Bankası'nın grubu) yeni sayfa:
      - AI Ayarları  /storefront/ai-settings  (uygulamanın yapay zekâ modeli; dbo.AiAppModelSettings). AI Sohbet ve
        Soru & Cevap Merkezi'ndeki "AI Ayarları" ile aynı ad ve simge.
    Sayfayı E-Ticaret AI Asistanı Bilgi Bankası'nı (/storefront/knowledge) gören roller görür. Modeli yalnız Sistem
    Yöneticisi değiştirir; yetkiyi API verir, menü yalnız gösterir.

    Grup, /storefront/knowledge menüsünün bağlı olduğu kayıttan bulunur. Menü Bilgi Bankası'nın hemen önüne eklenir
    (Bilgi Bankası ve sonrakiler bir sıra kayar); kurulum sihirbazı varsa yine en sona alınır.
    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez, sıra yeniden kaymaz).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/knowledge' AND ParentId IS NOT NULL);

IF @parentId IS NULL
    THROW 50001, N'"E-Ticaret AI Asistanı Bilgi Bankası" menüsü (/storefront/knowledge) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/ai-settings')
BEGIN
    DECLARE @orderIndex INT =
        (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Url = N'/storefront/knowledge' AND ParentId = @parentId);

    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @parentId AND OrderIndex >= @orderIndex;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'AI Ayarları', N'E-Ticaret AI Asistanı''nda kullanılacak yapay zekâ modeli',
            N'/storefront/ai-settings', N'fa-solid fa-gear', @orderIndex, NULL, 0, 0, @now, @now, 0);
END

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM dbo.RoleMenus src
JOIN dbo.Menus kb ON kb.Id = src.MenuId AND kb.Url = N'/storefront/knowledge'
CROSS JOIN dbo.Menus m
WHERE m.Url = N'/storefront/ai-settings'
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
WHERE m.ParentId = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/ai-settings')
ORDER BY m.OrderIndex;
GO
