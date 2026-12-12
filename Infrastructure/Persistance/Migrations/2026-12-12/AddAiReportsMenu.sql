/*
    Kenar menü, Nebim başlığında yeni sayfa:
      - Özel Raporlar  /ai-chat/saved-reports  (sohbetten kaydedilen raporlar; açma, Excel, mail, zamanlama;
        dbo.AiReports). Raporun kendi sayfası /ai-chat/saved-reports/:id aynı menüyle açılır.
    Sayfayı AI Sohbet Eklentileri'ni (/ai-chat/extensions) gören roller görür. Yetkiyi API verir (kullanıcı kendi
    raporlarını ve şirketinde paylaşılanları görür); menü yalnız gösterir.

    Önkoşul: MoveNebimMenusToOwnTitle.sql ("Nebim" başlığını kurar). API ve client yayınlandıktan SONRA çalıştırılır;
    eski client'ta bu adres yoktur. Başlığın ilk sırasına yazılır.
    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = N'Nebim' AND IsTitle = 1 AND ParentId IS NULL);

IF @parentId IS NULL
    THROW 50001, N'"Nebim" başlığı bulunamadı; önce MoveNebimMenusToOwnTitle.sql çalıştırılmalı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/ai-chat/saved-reports')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Özel Raporlar', N'Sohbetten kaydedilen raporlar: açma, Excel, mail ile gönderme ve zamanlama',
            N'/ai-chat/saved-reports', N'fa-solid fa-table-list', 1, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM dbo.RoleMenus src
JOIN dbo.Menus ext ON ext.Id = src.MenuId AND ext.Url = N'/ai-chat/extensions'
CROSS JOIN dbo.Menus m
WHERE m.Url = N'/ai-chat/saved-reports'
  AND src.IsBlocked = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.Icon, m.OrderIndex, p.Name AS ParentName,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.ParentId = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/ai-chat/saved-reports')
ORDER BY m.OrderIndex;
GO
