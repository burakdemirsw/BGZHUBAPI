/*
    Kenar menü, "E-Ticaret AI Asistanı" başlığı:
      /storefront/orders        Siparişler        : Sohbetler'in altında
      /storefront/draft-orders  Taslak Siparişler : Siparişler'in altında

    Grup ve roller Sohbetler (/storefront/conversations) menüsünden alınır: Sohbetler'i gören roller bunları da görür.
    Araya girildiği için grubun sonraki menüleri birer sıra kayar; Kurulum Sihirbazı / Bildirim Ayarları sonda kalır.

    Önkoşul: AddStorefrontConversationsMenu.sql. İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/conversations' AND ParentId IS NOT NULL);

IF @parentId IS NULL
    THROW 50001, N'Sohbetler menüsü (/storefront/conversations) ya da bağlı olduğu grup bulunamadı.', 1;

DECLARE @items TABLE (
    SortNo INT NOT NULL,
    Url NVARCHAR(200) NOT NULL,
    AfterUrl NVARCHAR(200) NOT NULL,
    Name NVARCHAR(100) NOT NULL,
    Icon NVARCHAR(100) NOT NULL,
    Description NVARCHAR(500) NOT NULL);

INSERT INTO @items (SortNo, Url, AfterUrl, Name, Icon, Description) VALUES
    (1, N'/storefront/orders', N'/storefront/conversations', N'Siparişler', N'fa-solid fa-bag-shopping',
        N'Sohbetten verilen siparişler, siteye iletilip iletilmedikleri ve ayrıntıları'),
    (2, N'/storefront/draft-orders', N'/storefront/orders', N'Taslak Siparişler', N'fa-solid fa-cart-shopping',
        N'Sepetine ürün ekleyip siparişi tamamlamayan ziyaretçiler ve bıraktıkları adım');

DECLARE @sortNo INT = 1;
WHILE @sortNo <= 2
BEGIN
    DECLARE @url NVARCHAR(200), @afterUrl NVARCHAR(200), @orderIndex INT;
    SELECT @url = Url, @afterUrl = AfterUrl FROM @items WHERE SortNo = @sortNo;

    IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
    BEGIN
        -- Önceki menü başka gruba taşındıysa bu grubun sonuna eklenir.
        SET @orderIndex = ISNULL(
            (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Url = @afterUrl AND ParentId = @parentId),
            (SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId = @parentId)) + 1;

        UPDATE dbo.Menus
        SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
        WHERE ParentId = @parentId AND OrderIndex >= @orderIndex;

        INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
        SELECT NEWID(), @parentId, Name, Description, Url, Icon, @orderIndex, NULL, 0, 0, @now, @now, 0
        FROM @items
        WHERE SortNo = @sortNo;
    END;

    SET @sortNo += 1;
END;

-- Sohbetler'i gören roller.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus conversations ON conversations.Id = rm.MenuId AND conversations.Url = N'/storefront/conversations'
      WHERE rm.IsBlocked = 0) src
CROSS JOIN dbo.Menus m
WHERE m.Url IN (SELECT Url FROM @items)
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
