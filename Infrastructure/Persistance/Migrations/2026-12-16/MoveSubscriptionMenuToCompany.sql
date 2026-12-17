/*
    /subscription  Abonelik ve Kredi: "Genel" başlığından "Yönetim → Şirket" grubuna, Ödemelerim'in hemen üstüne taşınır.
                   "Genel" başlığı yan menüde gizli olduğundan altındaki sayfa menüde görünmüyordu.
    Önkoşul: ArrangeSubscriptionMenus.sql (Ödemelerim'i aynı gruba taşır). İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @groupId UNIQUEIDENTIFIER, @order INT;
SELECT TOP 1 @groupId = m.ParentId, @order = m.OrderIndex
FROM dbo.Menus m
JOIN dbo.Menus g ON g.Id = m.ParentId AND g.Name = N'Şirket'
JOIN dbo.Menus t ON t.Id = g.ParentId AND t.Name = N'Yönetim'
WHERE m.Url = N'/subscription/payments';
IF @groupId IS NULL
    THROW 50001, N'Ödemelerim menüsü Yönetim → Şirket altında bulunamadı; önce ArrangeSubscriptionMenus.sql çalıştırılmalı.', 1;

IF EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/subscription' AND (ParentId IS NULL OR ParentId <> @groupId))
BEGIN
    UPDATE dbo.Menus SET OrderIndex = OrderIndex + 1, UpdatedDate = @now WHERE ParentId = @groupId AND OrderIndex >= @order;
    UPDATE dbo.Menus SET ParentId = @groupId, OrderIndex = @order, IsInvisible = 0, UpdatedDate = @now WHERE Url = N'/subscription';
END

-- Üst menüsü atanmamış role menü görünmez: sayfayı gören roller grubu ve başlığını da görür
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, parents.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId FROM dbo.RoleMenus rm JOIN dbo.Menus m ON m.Id = rm.MenuId
      WHERE m.Url = N'/subscription' AND rm.IsBlocked = 0) src
CROSS JOIN (SELECT Id FROM dbo.Menus WHERE Id = @groupId
            UNION SELECT ParentId FROM dbo.Menus WHERE Id = @groupId) parents
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = parents.Id);

COMMIT TRANSACTION;
GO
