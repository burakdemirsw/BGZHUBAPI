/*
    AI Ayarları tek sayfada (1/2): bütün AI uygulamalarının ortak sayfası /ai-settings için menü kaydı.
    AI Kullanımı'nın (/ai-usage) hemen altına, GİZLİ (IsInvisible = 1) eklenir: sayfa açılabilir ama yan menüde görünmez.
    Bu yüzden client yayınlanmadan ÖNCE çalıştırılabilir; canlıdaki eski client'ın menüsü değişmez.
    Ortak sayfadan vazgeçildi (AI ayarları her uygulamanın kendi Ayarlar ekranında): bu kaydı SplitAiSettingsMenusByApp.sql
    siler, yeniden çalıştırılmaz.

    Roller: uygulamaların AI Ayarları menülerinden herhangi birini gören her rol (Sohbet, Soru & Cevap, E-Ticaret AI
    Asistanı). Sayfa yalnız kullanıcının açabildiği uygulamaların sekmesini gösterir.

    İdempotenttir: aynı url / aynı rol-menü eşleşmesi tekrar eklenmez, sıra yeniden kaymaz.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER, @orderIndex INT;

SELECT TOP 1 @parentId = ParentId, @orderIndex = OrderIndex + 1
FROM dbo.Menus
WHERE Url = N'/ai-usage' AND ParentId IS NOT NULL;

IF @parentId IS NULL
    THROW 50001, N'"AI Kullanımı" menüsü (/ai-usage) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/ai-settings')
BEGIN
    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @parentId AND OrderIndex >= @orderIndex;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'AI Ayarları', N'Uygulamalarda kullanılan yapay zekâ modeli ve uygulamaların cevap ayarları',
            N'/ai-settings', N'fa-solid fa-gear', @orderIndex, NULL, 0, 1, @now, @now, 0);
END

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus o ON o.Id = rm.MenuId
      WHERE o.Url IN (N'/ai-chat/settings', N'/marketplace-questions/ai-settings', N'/storefront/ai-settings')
        AND o.IsBlocked = 0 AND rm.IsBlocked = 0) src
JOIN dbo.Menus m ON m.Url = N'/ai-settings'
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.ParentId = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/ai-settings')
   OR m.Url IN (N'/ai-chat/settings', N'/marketplace-questions/ai-settings', N'/storefront/ai-settings')
ORDER BY p.Name, m.OrderIndex;
GO
