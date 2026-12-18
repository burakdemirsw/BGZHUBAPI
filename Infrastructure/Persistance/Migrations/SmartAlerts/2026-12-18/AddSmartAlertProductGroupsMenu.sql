/*
    Akıllı Uyarılar → Ürün Grupları ayrı sayfa oldu (kullanıcı isteği, 2026-12-18): eskiden Otomasyonlar sayfasının
    (/smart-alerts?tab=groups) sekmesiydi.

      - Menü: "Ürün Grupları"  /smart-alerts/product-groups  (Akıllı Uyarılar başlığında, Otomasyonlar'ın hemen altı)
      - Roller: Otomasyonlar menüsü (/smart-alerts) hangi rollere atanmışsa onlar (Sistem Yöneticisi, Şirket Yöneticisi,
        Akıllı Uyarılar). Ürün grubu kaydetme / silme uçları (API MenuUrls.SmartAlertProductGroups) bu menüyü ister.

    YALNIZ client ve API bu değişiklikle canlıya yayınlandıktan SONRA çalıştırılır: önce çalışırsa menü açılmayan sayfaya gider.
    Bu script çalışmadan yeni API'de kimse ürün grubu kaydedemez; yayından hemen sonra çalıştırılır.

    İdempotenttir (aynı url, aynı rol-menü eşleşmesi tekrar eklenmez; sıra bir kez kayar). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/smart-alerts/product-groups';

DECLARE @automationsId UNIQUEIDENTIFIER, @parentId UNIQUEIDENTIFIER, @automationsOrder INT;
SELECT TOP 1 @automationsId = Id, @parentId = ParentId, @automationsOrder = OrderIndex
FROM dbo.Menus
WHERE Url IN (N'/smart-alerts', N'smart-alerts');

IF @automationsId IS NULL
    THROW 50001, N'Otomasyonlar menüsü (/smart-alerts) bulunamadı; önce AddSmartAlertsMenus.sql çalıştırılmalı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
BEGIN
    -- Otomasyonlar'ın altındakiler (Ayarlar, Kurulum Sihirbazı) bir sıra aşağı kayar
    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @parentId AND OrderIndex > @automationsOrder;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Ürün Grupları',
            N'Otomasyonlarda seçtiğiniz, adlandırdığınız ürün grupları (örn. Çok Satanlar)',
            @url, N'fa-solid fa-layer-group', @automationsOrder + 1, NULL, 0, 0, @now, @now, 0);
END;

DECLARE @menuId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url = @url);

-- Otomasyonlar'ı gören roller Ürün Grupları'nı da görür
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), rm.RoleId, @menuId, 0, @now, @now
FROM dbo.RoleMenus rm
WHERE rm.MenuId = @automationsId
  AND rm.IsBlocked = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = rm.RoleId AND x.MenuId = @menuId);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.Icon, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url LIKE N'/smart-alerts%'
ORDER BY m.OrderIndex;
GO
