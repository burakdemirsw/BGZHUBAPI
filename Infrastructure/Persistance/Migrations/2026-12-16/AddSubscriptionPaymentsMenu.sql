/*
    /subscription/payments  Ödemelerim : "Genel" başlığında Aboneliğim'in altında. Aboneliğim sayfasındaki ödeme listesi ayrı
                                         sayfaya taşındı.

    Önce yalnız Sistem Yöneticisi'ne atanır: menü veritabanı canlıyla ortaktır, sayfa yayınlanmadan müşteriye görünmesin.
    Client yayınlanınca GrantSubscriptionPaymentsMenu.sql HEMEN çalıştırılır (yayından sonra Aboneliğim'de ödeme listesi
    yoktur; script çalışmazsa müşteri ödemelerini göremez).
    Aboneliğim'in açıklamasından "ödemeleriniz" de çıkarılır.
    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/subscription/payments';
DECLARE @parentId UNIQUEIDENTIFIER, @order INT;
SELECT TOP 1 @parentId = ParentId, @order = OrderIndex + 1 FROM dbo.Menus WHERE Url = N'/subscription' AND ParentId IS NOT NULL;
IF @parentId IS NULL
    THROW 50001, N'Aboneliğim menüsü (/subscription) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
BEGIN
    UPDATE dbo.Menus SET OrderIndex = OrderIndex + 1, UpdatedDate = @now WHERE ParentId = @parentId AND OrderIndex >= @order;
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Ödemelerim', N'Lisans ve AI kredisi için yaptığınız kart ve havale ödemeleri',
            @url, N'fa-solid fa-receipt', @order, NULL, 0, 0, @now, @now, 0);
END

UPDATE dbo.Menus
SET Description = N'Uygulama lisanslarınız, AI krediniz, lisans alma ve kredi yükleme', UpdatedDate = @now
WHERE Url = N'/subscription' AND Description = N'Paketiniz, AI cevap hakkınız, ödemeleriniz ve paket değiştirme';

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
JOIN dbo.Menus m ON m.Url = @url
WHERE r.RoleDescription = N'Sistem Yöneticisi'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
