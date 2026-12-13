/*
    Kenar menü, "E-Ticaret AI Asistanı" başlığı:
      /storefront/product-alerts  Haber Bekleyenler : Taslak Siparişler'in altında

    Grup ve roller Sohbetler (/storefront/conversations) menüsünden alınır: Sohbetler'i gören roller bunu da görür.
    Araya girildiği için grubun sonraki menüleri birer sıra kayar; Kurulum Sihirbazı / Bildirim Ayarları sonda kalır.

    Önkoşul: 2026-12-13/AddStorefrontOrderMenus.sql. İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/storefront/product-alerts';
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/conversations' AND ParentId IS NOT NULL);

IF @parentId IS NULL
    THROW 50001, N'Sohbetler menüsü (/storefront/conversations) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
BEGIN
    -- Taslak Siparişler başka gruba taşındıysa bu grubun sonuna eklenir.
    DECLARE @orderIndex INT = ISNULL(
        (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Url = N'/storefront/draft-orders' AND ParentId = @parentId),
        (SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId = @parentId)) + 1;

    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @parentId AND OrderIndex >= @orderIndex;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Haber Bekleyenler',
        N'Ürün gelince ya da fiyatı düşünce haber isteyen müşteriler ve en çok beklenen ürünler',
        @url, N'fa-solid fa-hourglass-half', @orderIndex, NULL, 0, 0, @now, @now, 0);
END;

-- Sohbetler'i gören roller.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus conversations ON conversations.Id = rm.MenuId AND conversations.Url = N'/storefront/conversations'
      WHERE rm.IsBlocked = 0) src
CROSS JOIN dbo.Menus m
WHERE m.Url = @url
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
