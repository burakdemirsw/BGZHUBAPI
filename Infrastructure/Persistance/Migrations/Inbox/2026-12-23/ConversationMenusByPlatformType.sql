/*
    Uygulama gruplarındaki Sohbetler satırları Sohbetler'i o uygulamanın platform tipiyle açar (kullanıcı isteği, 2026-12-23):
      - Web Sitesi AI Asistanı         → /conversations?type=website       (yalnız web sitesi sohbetleri)
      - Pazaryeri Soru & Cevap Merkezi → /conversations?type=marketplace   (yalnız pazaryeri soruları)
      - Sosyal Medya AI Asistanı       → /conversations?type=social-media  (yalnız sosyal medya mesajları)
    Grup, içindeki gizli kanal menüsünden bulunur (/storefront/conversations, /marketplace-questions,
    /social-assistant/conversations).

    Sayfanın ve AI Sohbet'teki "conversations.*" işlerinin yetkisi (/conversations) artık yalnız üst düzeydeki gizli
    Sohbetler satırından okunur: satırı değişen gruplardaki roller ona da atanır (Sosyal Medya AI Asistanı rolü yalnız grup
    satırındaydı). Kanal yetkisi değişmez, gizli kanal menülerinden okunur.

    ⚠️ Yan menüsü parametreli adresi açan client yayınlanmadan ÇALIŞTIRILMAZ: eski client "?type=…"yi yolun parçası sayar,
    menüdeki Sohbetler bağlantıları bozulur.

    İdempotenttir; tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

DECLARE @top UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url = N'/conversations' AND ParentId IS NULL);
IF @top IS NULL
    THROW 50001, N'Üst düzeydeki gizli Sohbetler (/conversations) menüsü bulunamadı.', 1;

DECLARE @types TABLE (ChannelUrl NVARCHAR(200) NOT NULL, NewUrl NVARCHAR(200) NOT NULL);
INSERT INTO @types (ChannelUrl, NewUrl) VALUES
    (N'/storefront/conversations', N'/conversations?type=website'),
    (N'/marketplace-questions', N'/conversations?type=marketplace'),
    (N'/social-assistant/conversations', N'/conversations?type=social-media');

-- Grupların Sohbetler satırları (daha önce değiştirilmiş olanlar da: rol ataması yine denetlenir)
DECLARE @rows TABLE (MenuId UNIQUEIDENTIFIER NOT NULL, NewUrl NVARCHAR(200) NOT NULL);
INSERT INTO @rows (MenuId, NewUrl)
SELECT DISTINCT m.Id, t.NewUrl
FROM @types t
JOIN dbo.Menus channel ON channel.Url = t.ChannelUrl AND channel.ParentId IS NOT NULL
JOIN dbo.Menus m ON m.ParentId = channel.ParentId AND m.Url IN (N'/conversations', t.NewUrl);

-- Yetki: satırı gören roller üst düzeydeki gizli satıra da atanır
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, @top, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId FROM dbo.RoleMenus rm JOIN @rows r ON r.MenuId = rm.MenuId WHERE rm.IsBlocked = 0) src
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = @top);

UPDATE m
SET Url = r.NewUrl, UpdatedDate = @now
FROM dbo.Menus m
JOIN @rows r ON r.MenuId = m.Id
WHERE m.Url <> r.NewUrl;

COMMIT TRANSACTION;
GO

SELECT p.Name AS GroupName, m.Name, m.Url, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url = N'/conversations' OR m.Url LIKE N'/conversations?%'
ORDER BY p.OrderIndex, m.OrderIndex;
GO
