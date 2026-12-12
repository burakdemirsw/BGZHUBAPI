/*
    /subscription  Aboneliğim : "Genel" başlığında Profil'in altında. Şirket kendi paketini, kullanımını, ödemelerini görür
                                ve paket / ek AI paketi alır.

    Önce yalnız Sistem Yöneticisi'ne atanır: menü veritabanı canlıyla ortaktır, sayfa yayınlanmadan müşteriye görünmesin.
    Uygulama yayınlanınca GrantSubscriptionMenuToCompanyAdmin.sql çalıştırılır.
    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER, @order INT;
SELECT TOP 1 @parentId = ParentId, @order = OrderIndex + 1 FROM dbo.Menus WHERE Url = N'/users/profile' AND ParentId IS NOT NULL;
IF @parentId IS NULL
    THROW 50001, N'Profil menüsü bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/subscription')
BEGIN
    UPDATE dbo.Menus SET OrderIndex = OrderIndex + 1, UpdatedDate = @now WHERE ParentId = @parentId AND OrderIndex >= @order;
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Aboneliğim', N'Paketiniz, AI cevap hakkınız, ödemeleriniz ve paket değiştirme',
            N'/subscription', N'fa-solid fa-credit-card', @order, NULL, 0, 0, @now, @now, 0);
END

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
JOIN dbo.Menus m ON m.Url = N'/subscription'
WHERE r.RoleDescription = N'Sistem Yöneticisi'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
