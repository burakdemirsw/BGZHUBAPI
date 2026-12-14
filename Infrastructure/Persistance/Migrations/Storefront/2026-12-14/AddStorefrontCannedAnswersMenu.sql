/*
    Kenar menü, "E-Ticaret AI Asistanı" başlığı:
      /storefront/canned-answers  Hazır Cevaplar : Sohbetler'in altında (Soru & Cevap Merkezi'ndeki düzenle aynı)

    Grup ve roller Sohbetler (/storefront/conversations) menüsünden alınır: Sohbetler'i gören roller bunu da görür
    (cevap alanındaki "Hazır cevapları yönet" bağlantısı bu sayfayı açar).
    Araya girildiği için grubun sonraki menüleri birer sıra kayar.

    İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez).
    Client yayınlanmadan çalıştırılmaz: menü görünür ama sayfa açılmaz. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/storefront/canned-answers';
DECLARE @parentId UNIQUEIDENTIFIER, @orderIndex INT;

SELECT TOP 1 @parentId = ParentId, @orderIndex = OrderIndex + 1
FROM dbo.Menus
WHERE Url = N'/storefront/conversations' AND ParentId IS NOT NULL;

IF @parentId IS NULL
    THROW 50001, N'Sohbetler menüsü (/storefront/conversations) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
BEGIN
    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @parentId AND OrderIndex >= @orderIndex;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Hazır Cevaplar',
        N'Sohbetlerde "/" ile eklenen hazır metinler: kargo süresi, iade koşulları, ödeme bilgisi gibi sık yazılan cevaplar',
        @url, N'fa-solid fa-bolt', @orderIndex, NULL, 0, 0, @now, @now, 0);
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
