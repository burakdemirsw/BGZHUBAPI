/*
    Kenar menü, "Web Sitesi AI Asistanı" başlığı:
      /storefront/leads  Talepler : Siparişler'in üstünde

    Grup ve roller Ayarlar (/storefront/settings) menüsünden alınır: Ayarlar'ı gören roller Talepler'i de görür. Yeni talebin
    telefon bildirimi de bu menüyü görenlere gider. Araya girildiği için grubun sonraki menüleri birer sıra kayar.

    İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez).
    Client yayınlanmadan çalıştırılmaz: menü görünür ama sayfa açılmaz. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/storefront/leads';
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/settings' AND ParentId IS NOT NULL);

IF @parentId IS NULL
    THROW 50001, N'Ayarlar menüsü (/storefront/settings) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
BEGIN
    -- Siparişler bu grupta yoksa grubun sonuna eklenir.
    DECLARE @orderIndex INT = ISNULL(
        (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Url = N'/storefront/orders' AND ParentId = @parentId),
        (SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId = @parentId) + 1);

    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @parentId AND OrderIndex >= @orderIndex;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Talepler',
        N'Ziyaretçilerin sohbetten bıraktığı teklif, demo ve görüşme talepleri',
        @url, N'fa-solid fa-clipboard-list', @orderIndex, NULL, 0, 0, @now, @now, 0);
END;

-- Ayarlar'ı gören roller.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus settings ON settings.Id = rm.MenuId AND settings.Url = N'/storefront/settings'
      WHERE rm.IsBlocked = 0) src
CROSS JOIN dbo.Menus m
WHERE m.Url = @url
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
