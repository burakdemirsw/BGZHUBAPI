/*
    Kenar menü, "E-Ticaret SMS": firmanın ayarları tek ekranda, Ayarlar'da (/order-sms/settings). Aşağıdaki iki ekran Ayarlar'ın
    bölümüdür, menüleri kapatılır (silinmez):
      - SMS Metinleri   /order-sms/templates       → /order-sms/settings?section=templates
      - Kargo Eşleme    /order-sms/cargo-mappings  → /order-sms/settings?section=cargo

    Client'ın bu bölümleri içeren sürümü yayınlandıktan sonra çalıştırılır. Önce çalışırsa eski client'ta bu iki ekran
    açılamaz; geç çalışırsa menüde iki fazla kayıt kalır, tıklanınca Ayarlar'ın ilgili bölümü açılır.

    Kapatılan menülerden birini görüp Ayarlar'ı görmeyen rol sonda listelenir; görmesi gerekiyorsa /admin/role-menus'ten
    eklenir.

    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/settings' AND IsBlocked = 0)
    THROW 50001, N'Ayarlar menüsü (/order-sms/settings) bulunamadı ya da kapalı.', 1;

DECLARE @merged TABLE (Url NVARCHAR(200) PRIMARY KEY);
INSERT INTO @merged VALUES (N'/order-sms/templates'), (N'/order-sms/cargo-mappings');

UPDATE m
SET IsBlocked = 1, UpdatedDate = @now
FROM dbo.Menus m
JOIN @merged x ON x.Url = m.Url
WHERE m.IsBlocked = 0;

-- Sonuç: üç menü ve gören roller
SELECT m.Name, m.Url, m.OrderIndex, m.IsBlocked,
       STUFF((SELECT N', ' + r.RoleDescription
              FROM dbo.RoleMenus rm JOIN dbo.Roles r ON r.Id = rm.RoleId
              WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0
              FOR XML PATH(N''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'') AS Roles
FROM dbo.Menus m
WHERE m.Url = N'/order-sms/settings' OR m.Url IN (SELECT Url FROM @merged)
ORDER BY m.OrderIndex;

-- Kapatılan menülerden birini görüp Ayarlar'ı görmeyen roller
SELECT DISTINCT r.RoleDescription AS AyarlariGormeyenRol, m.Name AS GorduguEskiMenu
FROM dbo.RoleMenus rm
JOIN dbo.Menus m ON m.Id = rm.MenuId
JOIN @merged x ON x.Url = m.Url
JOIN dbo.Roles r ON r.Id = rm.RoleId
WHERE rm.IsBlocked = 0
  AND NOT EXISTS (SELECT 1
                  FROM dbo.RoleMenus s JOIN dbo.Menus sm ON sm.Id = s.MenuId
                  WHERE s.RoleId = rm.RoleId AND s.IsBlocked = 0 AND sm.Url = N'/order-sms/settings');
GO
