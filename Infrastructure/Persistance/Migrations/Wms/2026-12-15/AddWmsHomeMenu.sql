/*
    Kenar menü, "WMS" başlığı: en üste "Ana Sayfa" (/wms) eklenir. Yan menünün üstündeki seçiciden WMS seçilince bu sayfa
    açılır ve menüde yalnız WMS sayfaları kalır (client: constants/menu-workspaces.ts).

    Başlık, Siparişler menüsünün (/wms/orders) en üst atasıdır; adı ekrandan değiştirilmiş olsa da bulunur.
    Roller: WMS sayfalarından en az birini görebilen bütün roller.

    YALNIZ client /wms sayfasıyla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider.
    Çalıştırılmadan da seçici çalışır: Siparişler'i görebilen rol ana sayfayı açar, yalnız menüde Ana Sayfa görünmez.

    İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @titleId UNIQUEIDENTIFIER;

WITH Ancestors AS (
    SELECT m.Id, m.ParentId
    FROM dbo.Menus m
    WHERE m.Url IN (N'/wms/orders', N'wms/orders')
    UNION ALL
    SELECT p.Id, p.ParentId
    FROM dbo.Menus p
    JOIN Ancestors a ON a.ParentId = p.Id
)
SELECT TOP 1 @titleId = Id FROM Ancestors WHERE ParentId IS NULL;

IF @titleId IS NULL
    THROW 50000, N'WMS menü grubu bulunamadı (/wms/orders menüsü yok); Ana Sayfa eklenmedi.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/wms', N'wms'))
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    SELECT NEWID(), @titleId, N'Ana Sayfa', N'WMS ana sayfası: sipariş, ürün, depo ve raf özeti', N'/wms', N'fa-solid fa-house',
           ISNULL((SELECT MIN(OrderIndex) FROM dbo.Menus WHERE ParentId = @titleId), 1) - 1, NULL, 0, 0, @now, @now, 0;

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, home.Id, 0, @now, @now
FROM dbo.Menus home
CROSS JOIN (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus m ON m.Id = rm.MenuId
    WHERE rm.IsBlocked = 0 AND (m.Url LIKE N'/wms/%' OR m.Url LIKE N'wms/%')
) r
WHERE home.Url IN (N'/wms', N'wms')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.RoleId AND x.MenuId = home.Id);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/wms', N'wms');
GO
