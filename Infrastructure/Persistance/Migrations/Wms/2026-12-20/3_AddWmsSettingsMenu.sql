/*
    Kenar menü, RAFTAKİP (WMS) → "WMS Ayarları" grubu: Ayarlar (/wms/settings). Şirket ürün ve sipariş aktarımını mağaza bazında buradan
    açar / kapatır. Uçların yetkisi de bu menüden gelir (API MenuUrls.WmsSettings).

    Grup, Kod Sekansları menüsünün (/wms/code-sequences) üst menüsüdür; adı ekrandan değiştirilmiş olsa da bulunur. Ayarlar grubun ilk
    satırı olur. Roller: Kod Sekansları'nı gören roller (bugün Şirket Yöneticisi ve Sistem Yöneticisi); depo çalışanı (WMS rolü) görmez.

    YALNIZ client bu sayfayla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider.

    Yalnız ana veritabanında (BgzHub) çalışır. İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @groupId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url IN (N'/wms/code-sequences', N'wms/code-sequences'));

IF @groupId IS NULL
    THROW 50000, N'WMS Ayarları menü grubu bulunamadı (/wms/code-sequences menüsü yok); Ayarlar menüsü eklenmedi.', 1;

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @groupId, N'Ayarlar', N'Ürün ve sipariş aktarımı: hangi mağazalardan geleceği, açma / kapatma', N'/wms/settings', N'fa-solid fa-circle', 0, NULL, 0, 0, @now, @now, 0
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url IN (N'/wms/settings', N'wms/settings'));

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
CROSS JOIN (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus s ON s.Id = rm.MenuId
    WHERE rm.IsBlocked = 0 AND s.Url IN (N'/wms/code-sequences', N'wms/code-sequences')
) r
WHERE m.Url = N'/wms/settings'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/wms/settings', N'/wms/code-sequences')
ORDER BY m.OrderIndex;
GO
