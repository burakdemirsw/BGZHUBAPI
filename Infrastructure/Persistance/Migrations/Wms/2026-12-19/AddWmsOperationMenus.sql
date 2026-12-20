/*
    Kenar menü, WMS → "Raf Takip" grubu: depo işlemlerinin dört ekranı eklenir.
      - Raf İşlemleri     /wms/shelf-operations  rafa yerleştirme, rafa ekleme, raftan çıkarma, raftan rafa; raf / ürün sorgusu
      - Toplama Emirleri  /wms/pickings          toplanacak siparişler, emir açma, atama, iptal
      - Toplama           /wms/picking           toplayıcının okutma ekranı
      - Paketleme         /wms/packing           paketleme masası

    Grup, Raflar menüsünün (/wms/shelves) üst menüsüdür; adı ekrandan değiştirilmiş olsa da bulunur.
    Roller: Raflar menüsünü gören bütün roller (bugün WMS, Şirket Yöneticisi, Sistem Yöneticisi). Uçların yetkisi bu menülerden
    gelir (API MenuUrls.WmsShelfOperations / WmsPickings / WmsPicking / WmsPacking).

    YALNIZ client bu sayfalarla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider.

    Yalnız ana veritabanında (BgzHub) çalışır; firma veritabanlarına basılmaz (Update-CompanyDatabases.ps1 ile değil).
    İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @groupId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url IN (N'/wms/shelves', N'wms/shelves'));

IF @groupId IS NULL
    THROW 50000, N'Raf Takip menü grubu bulunamadı (/wms/shelves menüsü yok); depo işlemleri menüleri eklenmedi.', 1;

DECLARE @base INT = ISNULL((SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId = @groupId), 0);

DECLARE @menus TABLE (Url NVARCHAR(200), Name NVARCHAR(100), Description NVARCHAR(500), Icon NVARCHAR(100), Step INT);
INSERT INTO @menus (Url, Name, Description, Icon, Step) VALUES
    (N'/wms/shelf-operations', N'Raf İşlemleri',    N'Rafa yerleştirme, rafa ekleme, raftan çıkarma, raftan rafa; raf ve ürün sorgusu', N'fa-solid fa-circle', 1),
    (N'/wms/pickings',         N'Toplama Emirleri', N'Toplanacak siparişlerden emir açma, toplayıcıya atama',                         N'fa-solid fa-circle', 2),
    (N'/wms/picking',          N'Toplama',          N'Toplayıcının okutma ekranı: raf ve ürün okutarak sepete toplama',               N'fa-solid fa-circle', 3),
    (N'/wms/packing',          N'Paketleme',        N'Paketleme masası: ürünü okutup siparişini paketleme',                            N'fa-solid fa-circle', 4);

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @groupId, x.Name, x.Description, x.Url, x.Icon, @base + x.Step, NULL, 0, 0, @now, @now, 0
FROM @menus x
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url IN (x.Url, SUBSTRING(x.Url, 2, 200)));

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
JOIN @menus x ON x.Url = m.Url
CROSS JOIN (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus s ON s.Id = rm.MenuId
    WHERE rm.IsBlocked = 0 AND s.Url IN (N'/wms/shelves', N'wms/shelves')
) r
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/wms/shelf-operations', N'/wms/pickings', N'/wms/picking', N'/wms/packing')
ORDER BY m.OrderIndex;
GO
