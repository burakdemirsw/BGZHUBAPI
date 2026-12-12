/*
    Kenar menü, AI Sohbet başlığında (Eklentiler'in grubu):
      - Özel Sorgular  /ai-chat/custom-queries  (hazır aracı olmayan Nebim sorularında AI'ın yazdığı sorgular;
        dbo.NebimCustomQueries).
    Eklentiler (/ai-chat/extensions) menüsünü gören rollere atanır (Sistem Yöneticisi, Şirket Yöneticisi).
    Yetkiyi API verir: kullanıcı yalnız kendi şirketinin sorgularını görür, açar / kapatır.

    Client yayınlandıktan SONRA çalıştırılır; eski client'ta bu adres yoktur. Ardından MoveSetupMenusLast.sql yeniden
    çalıştırılır (Kurulum Sihirbazı ve Bildirim Ayarları en sonda kalsın).
    İdempotenttir; aynı url / aynı rol-menü eşleşmesi tekrar eklenmez.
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
    (SELECT ISNULL(MAX(OrderIndex), 0) + 1 FROM dbo.Menus
     WHERE ParentId = @parentId AND ISNULL(Url, N'') NOT LIKE N'%/setup' AND ISNULL(Url, N'') NOT LIKE N'%/notifications');

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/ai-chat/custom-queries')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Özel Sorgular', N'Yapay zekânın Nebim soruları için yazdığı sorgular',
            N'/ai-chat/custom-queries', N'fa-solid fa-database', @orderIndex, NULL, 0, 0, @now, @now, 0);

-- Eklentiler menüsünü gören roller
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM dbo.RoleMenus src
JOIN dbo.Menus srcMenu ON srcMenu.Id = src.MenuId AND srcMenu.Url = N'/ai-chat/extensions'
CROSS JOIN dbo.Menus m
WHERE m.Url = N'/ai-chat/custom-queries'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
