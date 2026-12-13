/*
    Kenar menü: "Nebim", AI Sohbet başlığının içinde açılır bir gruptur; Nebim ekranları onun altında toplanır:
      - Özel Sorgular (/ai-chat/custom-queries), Nebim Sorguları (/admin/nebim-queries), gizli duran Nebim Şema
        (/admin/nebim-schema) ve gruba sonradan eklenenler.
    Grup nerede olursa olsun (kendi başlığı ya da "AI Asistan" altı) AI Sohbet'e alınır. Kendi başlığını kuran eski
    MoveNebimMenusToOwnTitle.sql'in yerine geçer. Adresler ve sayfaların rolleri değişmez; grup, altında görünür menüsü
    olan rollere atanır.

    Nebim grubu /admin/nebim-queries, AI Sohbet başlığı /ai-chat/extensions menüsünün bağlı olduğu kayıttan bulunur.
    Grup, Kurulum Sihirbazı ile Bildirim Ayarları'nın üstüne yazılır; ardından MoveSetupMenusLast.sql çalıştırılır.
    İdempotenttir; grup zaten AI Sohbet'teyse sırası değiştirilmez.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @aiChatId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/ai-chat/extensions' AND ParentId IS NOT NULL);
DECLARE @nebimId UNIQUEIDENTIFIER =
    (SELECT TOP 1 p.Id
     FROM dbo.Menus m
     JOIN dbo.Menus p ON p.Id = m.ParentId
     WHERE m.Url = N'/admin/nebim-queries' AND p.Name = N'Nebim');

IF @aiChatId IS NULL
    THROW 50001, N'"AI Sohbet" başlığı (/ai-chat/extensions menüsünün bağlı olduğu kayıt) bulunamadı.', 1;
IF @nebimId IS NULL
    THROW 50002, N'"Nebim" menü grubu (/admin/nebim-queries menüsünün bağlı olduğu kayıt) bulunamadı.', 1;

DECLARE @orderIndex INT =
    (SELECT ISNULL(MAX(OrderIndex), 0) + 1 FROM dbo.Menus
     WHERE ParentId = @aiChatId AND Id <> @nebimId
       AND ISNULL(Url, N'') NOT LIKE N'%/setup' AND ISNULL(Url, N'') NOT LIKE N'%/notifications'
       AND ISNULL(Url, N'') <> N'/ai-chat/custom-queries');

UPDATE dbo.Menus
SET ParentId = @aiChatId, IsTitle = 0, OrderIndex = @orderIndex, UpdatedDate = @now
WHERE Id = @nebimId AND (ParentId IS NULL OR ParentId <> @aiChatId OR IsTitle = 1);

-- Doğrudan AI Sohbet altında duran Özel Sorgular gruba girer
UPDATE dbo.Menus
SET ParentId = @nebimId, OrderIndex = 0, UpdatedDate = @now
WHERE Url = N'/ai-chat/custom-queries' AND (ParentId IS NULL OR ParentId <> @nebimId);

-- Grup içindeki menüler diğer gruplardaki gibi nokta simgesi alır
UPDATE dbo.Menus
SET Icon = N'fa-solid fa-circle', UpdatedDate = @now
WHERE ParentId = @nebimId AND ISNULL(Icon, N'') <> N'fa-solid fa-circle';

-- Grup, altındaki görünür menülerden birini gören her role
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, @nebimId, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus m ON m.Id = rm.MenuId
      WHERE m.ParentId = @nebimId AND m.IsBlocked = 0 AND m.IsInvisible = 0 AND rm.IsBlocked = 0) src
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = @nebimId);

COMMIT TRANSACTION;
GO
