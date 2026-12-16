/*
    /subscription           Aboneliğim -> "Abonelik ve Kredi": sayfa bölümlere ayrıldı (Lisanslarım, Lisans Al, AI Kredisi, Ödemelerim).
    /subscription/payments  Ödemelerim: "Genel" başlığından "Yönetim → Şirket" grubuna taşınır. "Genel" başlığı yan menüde gizli
                            olduğundan altındaki sayfa menüde görünmüyordu. Adres, sayfanın Ödemelerim bölümünü açar.

    Ödemelerim'in menü kaydı ve rol eşleşmeleri SİLİNMEZ: bölümü hangi rollerin göreceği de bu kayıttan okunur.
    Client yayınlandıktan SONRA çalıştırılır. Önkoşul: AddSubscriptionPaymentsMenu.sql, GrantSubscriptionPaymentsMenu.sql.
    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @groupId UNIQUEIDENTIFIER;
SELECT TOP 1 @groupId = g.Id
FROM dbo.Menus g
JOIN dbo.Menus t ON t.Id = g.ParentId AND t.Name = N'Yönetim' AND t.ParentId IS NULL
WHERE g.Name = N'Şirket' AND g.Url IS NULL;
IF @groupId IS NULL
    THROW 50001, N'Yönetim → Şirket menü grubu bulunamadı.', 1;

UPDATE dbo.Menus
SET Name = N'Abonelik ve Kredi', Description = N'Uygulama lisanslarınız, AI krediniz ve ödemeleriniz', UpdatedDate = @now
WHERE Url = N'/subscription' AND Name = N'Aboneliğim';

-- Grubun sonuna eklenir; öteki menülerin sırası değişmez
UPDATE m
SET ParentId = @groupId, IsInvisible = 0, UpdatedDate = @now,
    OrderIndex = (SELECT ISNULL(MAX(s.OrderIndex), 0) + 1 FROM dbo.Menus s WHERE s.ParentId = @groupId)
FROM dbo.Menus m
WHERE m.Url = N'/subscription/payments' AND (m.ParentId IS NULL OR m.ParentId <> @groupId);

-- Üst menüsü atanmamış role menü görünmez: Ödemelerim'i gören roller grubu ve başlığını da görür
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, parents.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId FROM dbo.RoleMenus rm JOIN dbo.Menus m ON m.Id = rm.MenuId
      WHERE m.Url = N'/subscription/payments' AND rm.IsBlocked = 0) src
CROSS JOIN (SELECT Id FROM dbo.Menus WHERE Id = @groupId
            UNION SELECT ParentId FROM dbo.Menus WHERE Id = @groupId) parents
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = parents.Id);

COMMIT TRANSACTION;
GO
