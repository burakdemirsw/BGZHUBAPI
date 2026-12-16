/*
    Müşteri Şikâyetleri (/conversations/complaints) menüsü: Sohbetler'in (/conversations) durduğu her uygulama grubunda
    (E-Ticaret AI Asistanı, Soru & Cevap Merkezi) Sohbetler'in hemen altına eklenir. Satırı, o gruptaki Sohbetler satırını
    gören roller görür. Yer açmak için gruptaki sonraki menülerin sırası bir kaydırılır.

    Client yayınlandıktan SONRA çalıştırılır (önce çalışırsa menü açılmayan sayfayı gösterir).
    İdempotenttir; tekrar çalıştırılabilir (satırı olan grup atlanır). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/conversations/complaints';
DECLARE @name NVARCHAR(100) = N'Müşteri Şikâyetleri';
DECLARE @description NVARCHAR(250) = N'Sohbetlerde kaydedilen müşteri şikâyetleri: tipe göre liste, AI asistanın kaydettikleri dahil';
DECLARE @icon NVARCHAR(100) = N'fa-regular fa-flag';

DECLARE @groups TABLE (GroupId UNIQUEIDENTIFIER NOT NULL, ConversationsMenuId UNIQUEIDENTIFIER NOT NULL, OrderIndex INT NOT NULL);
INSERT INTO @groups (GroupId, ConversationsMenuId, OrderIndex)
SELECT m.ParentId, m.Id, ISNULL(m.OrderIndex, 0)
FROM dbo.Menus m
WHERE m.Url = N'/conversations' AND m.ParentId IS NOT NULL AND m.IsInvisible = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.Menus x WHERE x.Url = @url AND x.ParentId = m.ParentId);

-- Sohbetler'in altına yer aç
UPDATE m
SET OrderIndex = m.OrderIndex + 1, UpdatedDate = @now
FROM dbo.Menus m
JOIN @groups g ON g.GroupId = m.ParentId
WHERE m.OrderIndex > g.OrderIndex;

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), g.GroupId, @name, @description, @url, @icon, g.OrderIndex + 1, NULL, 0, 0, @now, @now, 0
FROM @groups g;

-- Satırı, gruptaki Sohbetler'i gören roller görür
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, target.Id, 0, @now, @now
FROM @groups g
JOIN dbo.Menus target ON target.Url = @url AND target.ParentId = g.GroupId
JOIN (SELECT DISTINCT RoleId, MenuId FROM dbo.RoleMenus WHERE IsBlocked = 0) src ON src.MenuId = g.ConversationsMenuId
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = target.Id);

COMMIT TRANSACTION;
GO

SELECT p.Name AS GroupName, m.Name, m.Url, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/conversations', N'/conversations/complaints') AND m.ParentId IS NOT NULL
ORDER BY p.Name, m.OrderIndex;
GO
