/*
    Kenar menü, en üst düzey:
      - Mesaj Merkezi  /inbox  (pazaryeri soruları ve web sitesi sohbetleri tek listede)

    Soruları (/marketplace-questions) ya da Sohbetler'i (/storefront/conversations) gören roller görür. Hangi kanalın
    konuşmalarının görüneceğine API karar verir: kullanıcı yalnız kendi ekranını görebildiği kanalı görür.
    Eski iki menü yerinde kalır.

    CreateInboxTables.sql'den ve API ile client yayınlandıktan SONRA çalıştırılır; eski client'ta bu adres yoktur.
    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/marketplace-questions', N'/storefront/conversations'))
    THROW 50001, N'Sorular (/marketplace-questions) ve Sohbetler (/storefront/conversations) menüleri bulunamadı.', 1;

-- Kaynak menülerin en üst gruplarından hemen önce durur.
DECLARE @orderIndex INT =
    (SELECT MIN(ISNULL(p.OrderIndex, m.OrderIndex))
     FROM dbo.Menus m
     LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
     WHERE m.Url IN (N'/marketplace-questions', N'/storefront/conversations'));

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/inbox')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), NULL, N'Mesaj Merkezi', N'Pazaryeri soruları ve web sitesi sohbetleri tek ekranda: okuma, cevaplama, atama',
            N'/inbox', N'fa-solid fa-inbox', @orderIndex, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, inbox.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus m ON m.Id = rm.MenuId
      WHERE rm.IsBlocked = 0 AND m.Url IN (N'/marketplace-questions', N'/storefront/conversations')) src
CROSS JOIN (SELECT TOP 1 Id FROM dbo.Menus WHERE Url = N'/inbox') inbox
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = inbox.Id);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.Icon, m.OrderIndex, p.Name AS ParentName,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url = N'/inbox';
GO
