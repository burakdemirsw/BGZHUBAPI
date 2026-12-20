/*
    RAFTAKİP → Raf Takip menüsü, Raf Takip panelindeki "Depo (Raf Takip)" menüsü gibi raf fişlerine bölünür (kullanıcı isteği,
    2026-12-21). Her menü fiş listesi + fiş ekranı açar (client views/wms/shelf-processes, API api/wms/shelf-processes):
       1 Rafa Ürün Ekle                           /wms/shelf-processes/add-to-shelf
       2 Raftan Ürün Çıkar                        /wms/shelf-processes/remove-from-shelf
       3 Raf Sayımı (Komple)                      /wms/shelf-processes/shelf-count
       4 Raf Sıfırla                              /wms/shelf-processes/shelf-reset
       5 Raflar Arası Transfer                    /wms/shelf-processes/shelf-transfer
       6 Raf Sayımı (Ürün Bazında)                /wms/shelf-processes/item-count
       7 İptal/İade/Değişim Sipariş Yerleştirme   /wms/shelf-processes/return-put-away
       8 Mağaza Depoları Arası Transfer           /wms/shelf-processes/store-transfer
       9 Merkeze İade                             /wms/shelf-processes/return-to-center
      10 Mağaza Transfer İrsaliyesi               /wms/shelf-processes/store-dispatch
    Roller: Raf İşlemleri menüsünü (/wms/shelf-operations) gören roller (bugün WMS, Şirket Yöneticisi, Sistem Yöneticisi).
    Uçların yetkisi bu menülerden gelir (API MenuUrls.WmsShelf…; liste ve fiş uçları fişin işleminin menüsünü ister).

    Raf Takip grubunda kalmayanlar taşınır:
      - Toplama Emirleri, Toplama, Paketleme → yeni "Toplama ve Paketleme" grubu (Raf Takip'in hemen arkası; arkadaki gruplar bir
        sıra kayar). Grup, bu üç menüden birini gören rollere atanır.
      - Raflar → Depo ve Kuruluş;  Raf Sayım Tipleri → Genel Tanımlar (grup, taşınan menüyü gören role yoksa atanır).
      - Raf İşlemleri (/wms/shelf-operations) rol eşleşmeleriyle silinir (rolleri önce yeni menülere verilir); eski adres client'ta
        Rafa Ürün Ekle'ye yönlenir. 4_AddWmsStockDocumentMenus.sql rollerini bu menüden okur; o script BgzHub'da 2026-12-21'de çalıştı.

    YALNIZ client bu sayfalarla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider.
    Firma veritabanlarındaki tablolar (ShelfProcesses / ShelfProcessLines) 5_AddShelfProcesses.sql ile kurulur (Update-CompanyDatabases.ps1).

    Yalnız ana veritabanında (BgzHub) çalışır. Sıralar veritabanındaki o anki duruma göre hesaplanır (4_ script önce ya da sonra
    çalışmış olabilir). İdempotenttir: aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez, grup ikinci kez açılmaz, taşınmış
    menü yeniden taşınmaz. Çalıştırma: sqlcmd -f 65001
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
    THROW 50000, N'WMS menü başlığı bulunamadı (/wms/items menüsünün grubu yok); Raf Takip menüleri eklenmedi.', 1;

DECLARE @menus TABLE (Url NVARCHAR(200), Name NVARCHAR(100), Description NVARCHAR(500), Step INT);
INSERT INTO @menus (Url, Name, Description, Step) VALUES
    (N'/wms/shelf-processes/add-to-shelf',      N'Rafa Ürün Ekle',                         N'Raf ve barkod okutarak ürünü rafa ekleme fişi; istenirse depo stoğuna da işlenir',          1),
    (N'/wms/shelf-processes/remove-from-shelf', N'Raftan Ürün Çıkar',                      N'Raf ve barkod okutarak ürünü raftan çıkarma fişi; istenirse depo stoğundan da düşülür',     2),
    (N'/wms/shelf-processes/shelf-count',       N'Raf Sayımı (Komple)',                    N'Rafın bütün ürünlerini sayma; tamamlanınca okutulan raflar sayıma eşitlenir',               3),
    (N'/wms/shelf-processes/shelf-reset',       N'Raf Sıfırla',                            N'Rafı okutup üzerindeki bütün ürünleri raftan çıkarma',                                      4),
    (N'/wms/shelf-processes/shelf-transfer',    N'Raflar Arası Transfer',                  N'Ürünü ya da rafın tamamını başka bir rafa taşıma',                                          5),
    (N'/wms/shelf-processes/item-count',        N'Raf Sayımı (Ürün Bazında)',              N'Yalnız okutulan ürünleri sayma; rafın öteki ürünlerine dokunulmaz',                         6),
    (N'/wms/shelf-processes/return-put-away',   N'İptal/İade/Değişim Sipariş Yerleştirme', N'İptal, iade ve değişimden dönen ürünleri rafa yerleştirme',                                 7),
    (N'/wms/shelf-processes/store-transfer',    N'Mağaza Depoları Arası Transfer',         N'Mağaza depoları arasında raftan okutarak transfer',                                         8),
    (N'/wms/shelf-processes/return-to-center',  N'Merkeze İade',                           N'Mağaza deposundan merkez depoya raftan okutarak iade',                                      9),
    (N'/wms/shelf-processes/store-dispatch',    N'Mağaza Transfer İrsaliyesi',             N'Merkez depodan mağaza deposuna raftan okutarak sevk',                                      10);

-- ── Raf Takip grubu: yeni menülerden birinin, yoksa Raf İşlemleri'nin üst menüsü, o da yoksa başlığın altındaki "Raf Takip" ──
DECLARE @rafGroupId UNIQUEIDENTIFIER = (SELECT TOP 1 m.ParentId FROM dbo.Menus m JOIN @menus x ON m.Url IN (x.Url, SUBSTRING(x.Url, 2, 200)));
IF @rafGroupId IS NULL
    SET @rafGroupId = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url IN (N'/wms/shelf-operations', N'wms/shelf-operations'));
IF @rafGroupId IS NULL
    SET @rafGroupId = (SELECT TOP 1 Id FROM dbo.Menus WHERE ParentId = @titleId AND Name = N'Raf Takip' AND (Url IS NULL OR Url = N''));
IF @rafGroupId IS NULL
    THROW 50000, N'Raf Takip grubu bulunamadı; menüler eklenmedi.', 1;

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @rafGroupId, x.Name, x.Description, x.Url, N'fa-solid fa-circle', x.Step, NULL, 0, 0, @now, @now, 0
FROM @menus x
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url IN (x.Url, SUBSTRING(x.Url, 2, 200)));

-- Rol kaynağı: Raf İşlemleri'ni ya da (ikinci çalıştırmada) yeni menülerden birini gören roller
DECLARE @shelfRoles TABLE (RoleId UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @shelfRoles (RoleId)
SELECT DISTINCT rm.RoleId
FROM dbo.RoleMenus rm
JOIN dbo.Menus s ON s.Id = rm.MenuId
WHERE rm.IsBlocked = 0
  AND (s.Url IN (N'/wms/shelf-operations', N'wms/shelf-operations') OR s.Url IN (SELECT Url FROM @menus));

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
CROSS JOIN @shelfRoles r
WHERE (m.Id = @rafGroupId OR m.Url IN (SELECT Url FROM @menus))
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = m.Id);

-- Raf İşlemleri kalkar (rolleri yukarıda yeni menülere verildi)
DELETE rm
  FROM dbo.RoleMenus rm
  JOIN dbo.Menus m ON m.Id = rm.MenuId
 WHERE m.Url IN (N'/wms/shelf-operations', N'wms/shelf-operations');

DELETE FROM dbo.Menus
 WHERE Url IN (N'/wms/shelf-operations', N'wms/shelf-operations')
   AND NOT EXISTS (SELECT 1 FROM dbo.Menus c WHERE c.ParentId = dbo.Menus.Id);

-- ── Toplama ve Paketleme grubu (Raf Takip'in hemen arkası) ──
DECLARE @picking TABLE (Url NVARCHAR(200), Step INT);
INSERT INTO @picking (Url, Step) VALUES (N'/wms/pickings', 1), (N'/wms/picking', 2), (N'/wms/packing', 3);

DECLARE @pickGroupId UNIQUEIDENTIFIER = (
    SELECT TOP 1 m.ParentId FROM dbo.Menus m JOIN @picking p ON m.Url IN (p.Url, SUBSTRING(p.Url, 2, 200))
    WHERE m.ParentId <> @rafGroupId);
IF @pickGroupId IS NULL
    SET @pickGroupId = (SELECT TOP 1 Id FROM dbo.Menus WHERE ParentId = @titleId AND Name = N'Toplama ve Paketleme' AND (Url IS NULL OR Url = N''));

IF @pickGroupId IS NULL AND EXISTS (SELECT 1 FROM dbo.Menus m JOIN @picking p ON m.Url IN (p.Url, SUBSTRING(p.Url, 2, 200)))
BEGIN
    DECLARE @pickOrder INT = (SELECT OrderIndex FROM dbo.Menus WHERE Id = @rafGroupId) + 1;

    UPDATE dbo.Menus
       SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
     WHERE ParentId = @titleId AND OrderIndex >= @pickOrder;

    SET @pickGroupId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@pickGroupId, @titleId, N'Toplama ve Paketleme', N'Toplama emirleri, toplama ve paketleme ekranları', NULL,
            N'fa-solid fa-boxes-packing', @pickOrder, NULL, 0, 0, @now, @now, 0);
END

IF @pickGroupId IS NOT NULL
BEGIN
    UPDATE m
       SET ParentId = @pickGroupId, OrderIndex = p.Step, UpdatedDate = @now
      FROM dbo.Menus m
      JOIN @picking p ON m.Url IN (p.Url, SUBSTRING(p.Url, 2, 200))
     WHERE m.ParentId = @rafGroupId;

    INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
    SELECT NEWID(), r.RoleId, @pickGroupId, 0, @now, @now
    FROM (
        SELECT DISTINCT rm.RoleId
        FROM dbo.RoleMenus rm
        JOIN dbo.Menus m ON m.Id = rm.MenuId
        WHERE rm.IsBlocked = 0 AND m.ParentId = @pickGroupId
    ) r
    WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = @pickGroupId);
END

-- ── Raflar → Depo ve Kuruluş, Raf Sayım Tipleri → Genel Tanımlar (gruplar Depolar ve Ürün Tipleri'nin üst menüsüdür) ──
DECLARE @moves TABLE (Url NVARCHAR(200), TargetUrl NVARCHAR(200));
INSERT INTO @moves (Url, TargetUrl) VALUES
    (N'/wms/shelves', N'/wms/warehouses'),
    (N'/wms/shelf-count-types', N'/wms/item-types');

DECLARE @moveUrl NVARCHAR(200), @targetUrl NVARCHAR(200), @targetGroupId UNIQUEIDENTIFIER, @menuId UNIQUEIDENTIFIER;
DECLARE move_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT Url, TargetUrl FROM @moves;
OPEN move_cursor;
FETCH NEXT FROM move_cursor INTO @moveUrl, @targetUrl;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @targetGroupId = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url IN (@targetUrl, SUBSTRING(@targetUrl, 2, 200)));
    SET @menuId = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url IN (@moveUrl, SUBSTRING(@moveUrl, 2, 200)) AND ParentId = @rafGroupId);

    IF @targetGroupId IS NOT NULL AND @menuId IS NOT NULL
    BEGIN
        UPDATE dbo.Menus
           SET ParentId = @targetGroupId,
               OrderIndex = ISNULL((SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId = @targetGroupId), 0) + 1,
               UpdatedDate = @now
         WHERE Id = @menuId;

        -- Menüyü görüp grubu görmeyen rol (örn. WMS rolü Depo ve Kuruluş'u görmüyor) grubu alır
        INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
        SELECT NEWID(), r.RoleId, @targetGroupId, 0, @now, @now
        FROM (SELECT DISTINCT RoleId FROM dbo.RoleMenus WHERE MenuId = @menuId AND IsBlocked = 0) r
        WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus y WHERE y.RoleId = r.RoleId AND y.MenuId = @targetGroupId);
    END

    FETCH NEXT FROM move_cursor INTO @moveUrl, @targetUrl;
END
CLOSE move_cursor;
DEALLOCATE move_cursor;

COMMIT TRANSACTION;
GO

-- WMS başlığının grupları (sıra) ve grupların menüleri
DECLARE @title UNIQUEIDENTIFIER = (SELECT p.ParentId FROM dbo.Menus m JOIN dbo.Menus p ON p.Id = m.ParentId WHERE m.Url = N'/wms/items');

SELECT g.OrderIndex AS GroupOrder, g.Name AS GroupName, m.OrderIndex, m.Name, m.Url, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus g
LEFT JOIN dbo.Menus m ON m.ParentId = g.Id
WHERE g.ParentId = @title
ORDER BY g.OrderIndex, m.OrderIndex;
GO
