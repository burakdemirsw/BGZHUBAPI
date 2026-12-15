/*
    Kenar menü, "E-Ticaret AI Asistanı": sohbetten doğan listeler tek menüde, "Siparişler" (/storefront/orders).
      - Taslak Siparişler (/storefront/draft-orders) ve Haber Bekleyenler (/storefront/product-alerts) menüleri kapatılır
        (silinmez); ikisi de Siparişler ekranının sekmesidir.

    Client'ın bu ekranı içeren sürümü yayınlandıktan sonra çalıştırılır. Önce çalışırsa eski client'ta bu iki ekran açılamaz;
    geç çalışırsa menüde iki fazla kayıt kalır, tıklanınca Siparişler'in ilgili sekmesi açılır.

    Kapatılan menülerden birini görüp Siparişler'i görmeyen rol sonda listelenir; görmesi gerekiyorsa /admin/role-menus'ten
    eklenir.

    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @description NVARCHAR(200) = N'Sohbetten verilen siparişler, taslaklar, iptaller ve haber bekleyen müşteriler';

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/orders' AND IsBlocked = 0)
    THROW 50001, N'Siparişler menüsü (/storefront/orders) bulunamadı ya da kapalı.', 1;

DECLARE @merged TABLE (Url NVARCHAR(200) PRIMARY KEY);
INSERT INTO @merged VALUES (N'/storefront/draft-orders'), (N'/storefront/product-alerts');

BEGIN TRANSACTION;

UPDATE dbo.Menus
SET Description = @description, UpdatedDate = @now
WHERE Url = N'/storefront/orders' AND ISNULL(Description, N'') <> @description;

UPDATE m
SET IsBlocked = 1, UpdatedDate = @now
FROM dbo.Menus m
JOIN @merged x ON x.Url = m.Url
WHERE m.IsBlocked = 0;

COMMIT TRANSACTION;

-- Sonuç: üç menü ve gören roller
SELECT m.Name, m.Url, m.OrderIndex, m.IsBlocked,
       STUFF((SELECT N', ' + r.RoleDescription
              FROM dbo.RoleMenus rm JOIN dbo.Roles r ON r.Id = rm.RoleId
              WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0
              FOR XML PATH(N''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'') AS Roles
FROM dbo.Menus m
WHERE m.Url = N'/storefront/orders' OR m.Url IN (SELECT Url FROM @merged)
ORDER BY m.OrderIndex;

-- Kapatılan menülerden birini görüp Siparişler'i görmeyen roller
SELECT DISTINCT r.RoleDescription AS SiparisleriGormeyenRol, m.Name AS GorduguEskiMenu
FROM dbo.RoleMenus rm
JOIN dbo.Menus m ON m.Id = rm.MenuId
JOIN @merged x ON x.Url = m.Url
JOIN dbo.Roles r ON r.Id = rm.RoleId
WHERE rm.IsBlocked = 0
  AND NOT EXISTS (SELECT 1
                  FROM dbo.RoleMenus s JOIN dbo.Menus sm ON sm.Id = s.MenuId
                  WHERE s.RoleId = rm.RoleId AND s.IsBlocked = 0 AND sm.Url = N'/storefront/orders');
GO
