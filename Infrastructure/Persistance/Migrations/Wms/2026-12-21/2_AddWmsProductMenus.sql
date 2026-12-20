/*
    Kenar menü, RAFTAKİP (WMS): ürünlerin kendi grubu olur (kullanıcı isteği, 2026-12-20).

    - "Ürün Tanımları" grubu (Renkler / Partiler'in üst menüsü; adı ekrandan değiştirilmiş olsa da /wms/colors'tan bulunur) "Ürünler"
      olur ve Satış'tan hemen sonra (2.) gelir; Raf Takip ve Depo ve Kuruluş birer sıra aşağı iner.
    - Ürünler (/wms/items) Satış'tan çıkıp bu grubun ilk satırı olur: "Ürün Listesi". Ürün Listesi'ni gören roller (bugün WMS, Şirket
      Yöneticisi, Sistem Yöneticisi) grubu da görür.
    - Yeni satırlar: Ürün Hiyerarşisi (/wms/product-hierarchy), Fiyat Tipleri (/wms/price-types), Benzerlik Tipleri
      (/wms/item-similarity-types). Uçların yetkisi bu menülerden gelir (API MenuUrls.WmsProductHierarchy / WmsPriceTypes /
      WmsItemSimilarityTypes). Roller: Renkler'i gören roller (bugün Şirket Yöneticisi ve Sistem Yöneticisi).
    - Renkler ve Partiler grupta kalır, yeni satırlardan sonra gelir.

    YALNIZ client bu sayfalarla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider.

    Yalnız ana veritabanında (BgzHub) çalışır. İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez; ad, sıra ve üst
    menü her çalıştırmada aynı değere yazılır).
    Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @groupId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url IN (N'/wms/colors', N'wms/colors'));
DECLARE @wmsId UNIQUEIDENTIFIER = (SELECT ParentId FROM dbo.Menus WHERE Id = @groupId);
DECLARE @itemsId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url IN (N'/wms/items', N'wms/items'));

IF @groupId IS NULL OR @wmsId IS NULL
    THROW 50000, N'Ürün Tanımları menü grubu bulunamadı (/wms/colors menüsü yok); ürün menüleri değiştirilmedi.', 1;
IF @itemsId IS NULL
    THROW 50001, N'Ürünler menüsü (/wms/items) bulunamadı; ürün menüleri değiştirilmedi.', 1;

-- ── Grup: ad, simge, sıra ──
UPDATE dbo.Menus
SET Name = N'Ürünler', Icon = N'fa-solid fa-box-open', OrderIndex = 2, UpdatedDate = @now
WHERE Id = @groupId
  AND (Name <> N'Ürünler' OR OrderIndex <> 2 OR ISNULL(Icon, N'') <> N'fa-solid fa-box-open');

-- Raf Takip ve Depo ve Kuruluş birer sıra aşağı (gruplar url'siz olduğundan alt menülerinden bulunur).
UPDATE g
SET OrderIndex = x.NewOrder, UpdatedDate = @now
FROM dbo.Menus g
JOIN (
    SELECT DISTINCT m.ParentId AS GroupId, 3 AS NewOrder FROM dbo.Menus m WHERE m.Url IN (N'/wms/shelves', N'wms/shelves')
    UNION
    SELECT DISTINCT m.ParentId, 4 FROM dbo.Menus m WHERE m.Url IN (N'/wms/warehouses', N'wms/warehouses')
) x ON x.GroupId = g.Id
WHERE g.ParentId = @wmsId AND g.Id <> @groupId AND g.OrderIndex <> x.NewOrder;

-- ── Ürün Listesi: Satış'tan bu gruba ──
UPDATE dbo.Menus
SET ParentId = @groupId, Name = N'Ürün Listesi', OrderIndex = 1, UpdatedDate = @now
WHERE Id = @itemsId
  AND (ParentId <> @groupId OR Name <> N'Ürün Listesi' OR OrderIndex <> 1);

-- Ürün Listesi'ni gören roller grubu da görür (WMS rolü grupta yoktu).
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, @groupId, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId FROM dbo.RoleMenus rm WHERE rm.MenuId = @itemsId AND rm.IsBlocked = 0) r
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = @groupId);

-- ── Yeni satırlar ──
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @groupId, s.Name, s.Description, s.Url, N'fa-solid fa-circle', s.OrderIndex, NULL, 0, 0, @now, @now, 0
FROM (VALUES
        (N'Ürün Hiyerarşisi', N'Ürünlerin sınıflandırıldığı seviyeler (Ana Grup, Alt Grup ...) ve değerleri', N'/wms/product-hierarchy', 2),
        (N'Fiyat Tipleri', N'Satış fiyatı, liste fiyatı gibi fiyat tipleri; para birimi ve KDV', N'/wms/price-types', 3),
        (N'Benzerlik Tipleri', N'Benzer ürün bağlarının tipleri (Benzer Ürün, Alternatif, Kombin ...)', N'/wms/item-similarity-types', 4)
     ) s (Name, Description, Url, OrderIndex)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url IN (s.Url, SUBSTRING(s.Url, 2, 200)));

-- Renkler ve Partiler yeni satırlardan sonra.
UPDATE dbo.Menus SET OrderIndex = 5, UpdatedDate = @now WHERE ParentId = @groupId AND Url IN (N'/wms/colors', N'wms/colors') AND OrderIndex <> 5;
UPDATE dbo.Menus SET OrderIndex = 6, UpdatedDate = @now WHERE ParentId = @groupId AND Url IN (N'/wms/batches', N'wms/batches') AND OrderIndex <> 6;

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
CROSS JOIN (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus s ON s.Id = rm.MenuId
    WHERE rm.IsBlocked = 0 AND s.Url IN (N'/wms/colors', N'wms/colors')
) r
WHERE m.Url IN (N'/wms/product-hierarchy', N'/wms/price-types', N'/wms/item-similarity-types')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT g.Name AS GroupName, g.OrderIndex AS GroupOrder, m.Name, m.Url, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
JOIN dbo.Menus g ON g.Id = m.ParentId
WHERE g.ParentId = (SELECT ParentId FROM dbo.Menus WHERE Id = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/wms/colors'))
ORDER BY g.OrderIndex, m.OrderIndex;
GO
