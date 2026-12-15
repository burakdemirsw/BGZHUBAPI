/*
    Sohbetler (/conversations) yan menüde uygulamaların kendi grubunda durur (MergeConversationMenus.sql'den sonra):
      - E-Ticaret AI Asistanı altında eski Sohbetler'in (/storefront/conversations) yerinde,
      - Soru & Cevap Merkezi altında Sorular'ın (/marketplace-questions) yerinde.
    İkisi aynı ekranı açar. Her satırı, o gruptaki eski menüyü gören roller görür; böylece yalnız pazaryeri sorularını gören
    rol E-Ticaret AI Asistanı başlığını görmez.
    Üst düzeydeki Sohbetler satırı SİLİNMEZ, gizlenir (rolleri kalır). Eski iki menü gizli kalır: kanal yetkisi onlardan okunur.

    İdempotenttir; tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @name NVARCHAR(100) = N'Sohbetler';
DECLARE @description NVARCHAR(250) = N'Web sitesi sohbetleri ve pazaryeri soruları tek ekranda: okuma, cevaplama, atama';
DECLARE @icon NVARCHAR(100) = N'fa-solid fa-comments';

DECLARE @groups TABLE (OldUrl NVARCHAR(200) NOT NULL, GroupId UNIQUEIDENTIFIER NULL, OrderIndex INT NULL);
INSERT INTO @groups (OldUrl, GroupId, OrderIndex)
SELECT m.Url, m.ParentId, m.OrderIndex
FROM dbo.Menus m
WHERE m.Url IN (N'/storefront/conversations', N'/marketplace-questions');

IF (SELECT COUNT(*) FROM @groups WHERE GroupId IS NOT NULL) <> 2
    THROW 50001, N'Eski Sohbetler (/storefront/conversations) ya da Sorular (/marketplace-questions) menüsü bir grubun altında bulunamadı.', 1;

-- Her gruba bir Sohbetler satırı
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), g.GroupId, @name, @description, N'/conversations', @icon, g.OrderIndex, NULL, 0, 0, @now, @now, 0
FROM @groups g
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus x WHERE x.Url = N'/conversations' AND x.ParentId = g.GroupId);

-- Satırı, o gruptaki eski menüyü gören roller görür
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, target.Id, 0, @now, @now
FROM @groups g
JOIN dbo.Menus old ON old.Url = g.OldUrl
JOIN dbo.Menus target ON target.Url = N'/conversations' AND target.ParentId = g.GroupId
JOIN (SELECT DISTINCT RoleId, MenuId FROM dbo.RoleMenus WHERE IsBlocked = 0) src ON src.MenuId = old.Id
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = target.Id);

-- Üst düzeydeki satır gizlenir; rolleri yetki için kalır
UPDATE dbo.Menus
SET IsInvisible = 1, UpdatedDate = @now
WHERE Url = N'/conversations' AND ParentId IS NULL AND IsInvisible = 0;

COMMIT TRANSACTION;
GO

SELECT p.Name AS GroupName, m.Name, m.Url, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/conversations', N'/marketplace-questions', N'/storefront/conversations')
ORDER BY p.OrderIndex, m.OrderIndex;
GO
