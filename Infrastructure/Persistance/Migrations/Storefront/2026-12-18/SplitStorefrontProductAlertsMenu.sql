/*
    Web Sitesi AI Asistanı: Haber Bekleyenler yeniden ayrı ekran (kullanıcı isteği, 2026-12-18). 2026-12-15'te Siparişler'in sekmesi
    olmuştu (2026-12-15/MergeStorefrontOrderMenus.sql menüyü kapatmıştı); artık kendi sayfası /storefront/product-alerts'tir ve
    içinde raporu vardır.

      - /storefront/product-alerts menüsü yeniden açılır (IsBlocked = 0), açıklaması güncellenir. Sırası değişmez: kapalı Taslak
        Siparişler'den sonra, yani Siparişler'in hemen altında durur.
      - Siparişler'i (/storefront/orders) gören her role menü atanır (eşleşmesi yoksa eklenir, kapalıysa açılır).

    Çalıştırma: client ve API yayınlandıktan hemen sonra (eski client menüdeki adresi Siparişler'e yönlendirir, yeni API listenin
    AI işlerini bu menüye bağlar). İdempotenttir. sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/storefront/product-alerts';
DECLARE @menuId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url = @url);

IF @menuId IS NULL
    THROW 50001, N'Haber Bekleyenler menüsü (/storefront/product-alerts) bulunamadı; önce 2026-12-14/AddStorefrontProductAlertsMenu.sql.', 1;

UPDATE dbo.Menus
SET IsBlocked = 0,
    Description = N'Ürün gelince ya da fiyatı düşünce haber isteyen müşteriler, en çok beklenen ürünler ve haber raporu',
    UpdatedDate = @now
WHERE Id = @menuId
  AND (IsBlocked = 1 OR Description IS NULL
       OR Description <> N'Ürün gelince ya da fiyatı düşünce haber isteyen müşteriler, en çok beklenen ürünler ve haber raporu');

-- Siparişler'i gören roller
UPDATE x
SET IsBlocked = 0, UpdatedDate = @now
FROM dbo.RoleMenus x
WHERE x.MenuId = @menuId
  AND x.IsBlocked = 1
  AND EXISTS (SELECT 1 FROM dbo.RoleMenus rm JOIN dbo.Menus orders ON orders.Id = rm.MenuId AND orders.Url = N'/storefront/orders'
              WHERE rm.RoleId = x.RoleId AND rm.IsBlocked = 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, @menuId, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus orders ON orders.Id = rm.MenuId AND orders.Url = N'/storefront/orders'
      WHERE rm.IsBlocked = 0) src
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = @menuId);

COMMIT TRANSACTION;
GO
