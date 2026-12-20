/*
    Kenar menü, RAFTAKİP (WMS) → Ürünler (kullanıcı isteği, 2026-12-21).

    - Ürün tanımları RAFTAKİP Ayarları'nın "Ürün Ayarları" bölümlerine taşındı (/wms/settings?section=...): Ürün Hiyerarşisi
      (/wms/product-hierarchy), Fiyat Tipleri (/wms/price-types), Benzerlik Tipleri (/wms/item-similarity-types), Renkler (/wms/colors),
      Partiler (/wms/batches). Menü kayıtları SİLİNMEZ, gizlenir (IsInvisible = 1): bölümü kimin göreceği ve uçların yetkisi bu
      menülerden gelir (client SettingsSection.menuUrl, API MenuUrls). Rol eşleşmelerine dokunulmaz.
    - Yeni satır: Ürün Aktarımları (/wms/item-transfers), Ürünler grubunda Ürün Listesi'nden sonra. Uçların yetkisi bu menüden gelir
      (API MenuUrls.WmsItemTransfers). Ürün Listesi'ni gören roller (bugün WMS, Şirket Yöneticisi, Sistem Yöneticisi) görür.

    YALNIZ client bu sayfalarla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider, tanım menüleri
    eski sayfalarıyla birlikte gizlenmiş olur.

    Yalnız ana veritabanında (BgzHub) çalışır. İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez; ad, sıra ve
    görünürlük her çalıştırmada aynı değere yazılır).
    Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @itemsId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url IN (N'/wms/items', N'wms/items'));
DECLARE @groupId UNIQUEIDENTIFIER = (SELECT ParentId FROM dbo.Menus WHERE Id = @itemsId);

IF @itemsId IS NULL OR @groupId IS NULL
    THROW 50000, N'Ürün Listesi menüsü (/wms/items) ya da grubu bulunamadı; ürün menüleri değiştirilmedi.', 1;

-- ── Ürün tanımları: Ayarlar'a taşındı, menüde gizli ──
UPDATE dbo.Menus
SET IsInvisible = 1, UpdatedDate = @now
WHERE Url IN (N'/wms/product-hierarchy', N'wms/product-hierarchy',
              N'/wms/price-types', N'wms/price-types',
              N'/wms/item-similarity-types', N'wms/item-similarity-types',
              N'/wms/colors', N'wms/colors',
              N'/wms/batches', N'wms/batches')
  AND IsInvisible = 0;

-- ── Ürün Aktarımları ──
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @groupId, N'Ürün Aktarımları', N'Web sitesinden gelen ürünlerin aktarım sonuçları (aktarılan / aktarılamayan) ve servis çalışmaları',
       N'/wms/item-transfers', N'fa-solid fa-right-left', 2, NULL, 0, 0, @now, @now, 0
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url IN (N'/wms/item-transfers', N'wms/item-transfers'));

UPDATE dbo.Menus
SET ParentId = @groupId, OrderIndex = 2, IsInvisible = 0, UpdatedDate = @now
WHERE Url IN (N'/wms/item-transfers', N'wms/item-transfers')
  AND (ParentId <> @groupId OR OrderIndex <> 2 OR IsInvisible <> 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
CROSS JOIN (SELECT DISTINCT rm.RoleId FROM dbo.RoleMenus rm WHERE rm.MenuId = @itemsId AND rm.IsBlocked = 0) r
WHERE m.Url IN (N'/wms/item-transfers', N'wms/item-transfers')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT g.Name AS GroupName, m.Name, m.Url, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
JOIN dbo.Menus g ON g.Id = m.ParentId
WHERE g.Id = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/wms/items')
ORDER BY m.IsInvisible, m.OrderIndex;
GO
