/*
    Kenar menü, "E-Ticaret AI Asistanı": Ödeme Yöntemleri (/storefront/payment-methods) ayrı ekran değil, Ayarlar'ın
    (/storefront/settings) bölümüdür. Menüsü kapatılır (silinmez).

    Client'ın bu bölümü içeren sürümü yayınlandıktan sonra çalıştırılır. Önce çalışırsa eski client'ta Ödeme Yöntemleri
    açılamaz; geç çalışırsa menüde bir fazla kayıt kalır, tıklanınca Ayarlar'ın Ödeme Yöntemleri bölümü açılır.

    Ödeme Yöntemleri'ni görüp Ayarlar'ı görmeyen rol sonda listelenir; görmesi gerekiyorsa /admin/role-menus'ten eklenir.

    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/settings' AND IsBlocked = 0)
    THROW 50001, N'Ayarlar menüsü (/storefront/settings) bulunamadı ya da kapalı.', 1;

UPDATE dbo.Menus
SET IsBlocked = 1, UpdatedDate = @now
WHERE Url = N'/storefront/payment-methods' AND IsBlocked = 0;

-- Sonuç: iki menü ve gören roller
SELECT m.Name, m.Url, m.OrderIndex, m.IsBlocked,
       STUFF((SELECT N', ' + r.RoleDescription
              FROM dbo.RoleMenus rm JOIN dbo.Roles r ON r.Id = rm.RoleId
              WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0
              FOR XML PATH(N''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'') AS Roles
FROM dbo.Menus m
WHERE m.Url IN (N'/storefront/settings', N'/storefront/payment-methods')
ORDER BY m.OrderIndex;

-- Ödeme Yöntemleri'ni görüp Ayarlar'ı görmeyen roller
SELECT DISTINCT r.RoleDescription AS AyarlariGormeyenRol
FROM dbo.RoleMenus rm
JOIN dbo.Menus m ON m.Id = rm.MenuId AND m.Url = N'/storefront/payment-methods'
JOIN dbo.Roles r ON r.Id = rm.RoleId
WHERE rm.IsBlocked = 0
  AND NOT EXISTS (SELECT 1
                  FROM dbo.RoleMenus s JOIN dbo.Menus sm ON sm.Id = s.MenuId
                  WHERE s.RoleId = rm.RoleId AND s.IsBlocked = 0 AND sm.Url = N'/storefront/settings');
GO
