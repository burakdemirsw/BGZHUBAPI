/*
    Kenar menü, WMS başlığı altına "Depo İşlemleri" grubu ve üç ekranı (kullanıcı isteği, 2026-12-21):
      - Stok Ekle                /wms/stock-in             depoya giriş fişi (sayım fazlası, stok düzeltme, sair imalat…)
      - Stok Çıkart              /wms/stock-out            depodan çıkış fişi (sayım eksiği, sarf, ıskarta, hurda)
      - Depolar Arası Transfer   /wms/warehouse-transfers  bir depodan ötekine transfer fişi

    Grup Ürünler grubunun (/wms/items'ın üst menüsü) hemen arkasına konur; arkadaki gruplar (Raf Takip, Depo ve Kuruluş,
    WMS Ayarları, Genel Tanımlar) bir sıra kayar. Grup daha önce açılmışsa (adı ekrandan değiştirilmiş olsa da, menülerinden
    biri bulunur) yeniden açılmaz, sıralar kaydırılmaz.
    Roller: Raf İşlemleri menüsünü (/wms/shelf-operations) gören bütün roller (bugün WMS, Şirket Yöneticisi, Sistem Yöneticisi).
    Uçların yetkisi bu menülerden gelir (API MenuUrls.WmsStockIn / WmsStockOut / WmsWarehouseTransfers).

    YALNIZ client bu sayfalarla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider.

    Yalnız ana veritabanında (BgzHub) çalışır; firma veritabanlarına basılmaz (Update-CompanyDatabases.ps1 ile değil).
    Firma veritabanında tablo değişmez: fişler var olan InnerHeaders / InnerLines'a yazılır.
    İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @productsGroupId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url IN (N'/wms/items', N'wms/items'));
DECLARE @titleId UNIQUEIDENTIFIER = (SELECT ParentId FROM dbo.Menus WHERE Id = @productsGroupId);

IF @titleId IS NULL
    THROW 50000, N'WMS menü başlığı bulunamadı (/wms/items menüsünün grubu yok); Depo İşlemleri menüleri eklenmedi.', 1;

DECLARE @menus TABLE (Url NVARCHAR(200), Name NVARCHAR(100), Description NVARCHAR(500), Step INT);
INSERT INTO @menus (Url, Name, Description, Step) VALUES
    (N'/wms/stock-in',            N'Stok Ekle',              N'Depoya giriş fişi: sayım fazlası, stok düzeltme, sair imalat; stoğa hemen eklenir',     1),
    (N'/wms/stock-out',           N'Stok Çıkart',            N'Depodan çıkış fişi: sayım eksiği, sarf, ıskarta, hurda; stoktan hemen düşülür',        2),
    (N'/wms/warehouse-transfers', N'Depolar Arası Transfer', N'Bir depodan ötekine transfer fişi; çıkış deposundan düşülür, giriş deposuna eklenir', 3);

-- Grup: menülerinden biri varsa onun üst menüsü, yoksa başlığın altında aynı adlı grup, o da yoksa yeni grup
DECLARE @groupId UNIQUEIDENTIFIER = (SELECT TOP 1 m.ParentId FROM dbo.Menus m JOIN @menus x ON m.Url IN (x.Url, SUBSTRING(x.Url, 2, 200)));
IF @groupId IS NULL
    SET @groupId = (SELECT TOP 1 Id FROM dbo.Menus WHERE ParentId = @titleId AND Name = N'Depo İşlemleri' AND (Url IS NULL OR Url = N''));

IF @groupId IS NULL
BEGIN
    DECLARE @order INT = (SELECT OrderIndex FROM dbo.Menus WHERE Id = @productsGroupId) + 1;

    UPDATE dbo.Menus
       SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
     WHERE ParentId = @titleId AND OrderIndex >= @order;

    SET @groupId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@groupId, @titleId, N'Depo İşlemleri', N'Stok ekleme, stok çıkarma ve depolar arası transfer fişleri', NULL, N'fa-solid fa-dolly',
            @order, NULL, 0, 0, @now, @now, 0);
END

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @groupId, x.Name, x.Description, x.Url, N'fa-solid fa-circle', x.Step, NULL, 0, 0, @now, @now, 0
FROM @menus x
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url IN (x.Url, SUBSTRING(x.Url, 2, 200)));

-- Grup ve üç menü, Raf İşlemleri'ni gören rollere
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
CROSS JOIN (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus s ON s.Id = rm.MenuId
    WHERE rm.IsBlocked = 0 AND s.Url IN (N'/wms/shelf-operations', N'wms/shelf-operations')
) r
WHERE (m.Id = @groupId OR m.Url IN (SELECT Url FROM @menus))
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = m.Id);

COMMIT TRANSACTION;
GO

-- WMS başlığının grupları (sıra) ve Depo İşlemleri'nin menüleri
DECLARE @title UNIQUEIDENTIFIER = (SELECT p.ParentId FROM dbo.Menus m JOIN dbo.Menus p ON p.Id = m.ParentId WHERE m.Url = N'/wms/items');

SELECT m.Name, m.Url, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
WHERE m.ParentId = @title
ORDER BY m.OrderIndex;

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/wms/stock-in', N'/wms/stock-out', N'/wms/warehouse-transfers')
ORDER BY m.OrderIndex;
GO
