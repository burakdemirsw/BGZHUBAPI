/*
    Kenar menü: "Akıllı Uyarılar" ayrı başlık ("E-Ticaret SMS"in hemen altı; o yoksa en sonda) ve altında
      - Uyarılar             /smart-alerts                (süren ve geçmiş uyarılar)
      - Uyarı Ayarları       /smart-alerts/settings       (uygulamayı aç / kapa, satış kanalları, altı uyarının sınırları)
      - Kurulum Sihirbazı    /smart-alerts/setup
      - Bildirim Ayarları    /smart-alerts/notifications  (telefon bildirimleri; her uygulamada en sondadır)

    Roller: Sistem Yöneticisi, Şirket Yöneticisi ve yeni "Akıllı Uyarılar" rolü. Yeni rol diğer dar rollerin ortak
    sayfalarını da alır (Uygulamalar, Genel başlığı, Ana Sayfa, Profil, Sürüm Notları).

    Uygulama kaydı (dbo.Applications, SMART_ALERTS): ilk açılışta engelli olmayan bütün kullanıcılar bağlanır (yeni
    kullanıcılar zaten AuthService.GrantDefaultAccessAsync ile bağlanır). Uygulama önceden açıldıysa bağlara dokunulmaz.

    Lisans: "Hepsi Birlikte" ve deneme lisansına eklenir. Tekil "Akıllı Uyarılar" lisansı burada açılmaz; fiyatı Lisanslar
    ekranından (/admin/plans) girilir.

    Tabloları kurmaz (AddSmartAlerts.sql, API açılırken kendiliğinden çalışır). API ve client yayınından SONRA çalıştırılır;
    önce çalışırsa menü açılmayan sayfaya gider. İdempotenttir (aynı url, rol, rol-menü eşleşmesi, uygulama kodu ya da
    lisans bağı tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @appName NVARCHAR(100) = N'Akıllı Uyarılar';
DECLARE @appCode NVARCHAR(50) = N'SMART_ALERTS';
DECLARE @appDescription NVARCHAR(500) =
    N'Çok satan ürün bitince, kargo süresi dolarken, sipariş kesilince ya da fiyat hatalı görününce haber verir';

-- Başlık
DECLARE @titleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = @appName AND IsTitle = 1 AND ParentId IS NULL);

IF @titleId IS NULL
BEGIN
    DECLARE @orderIndex INT = ISNULL(
        (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Name = N'E-Ticaret SMS' AND IsTitle = 1 AND ParentId IS NULL),
        ISNULL((SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId IS NULL), 0)) + 1;

    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId IS NULL AND OrderIndex >= @orderIndex;

    SET @titleId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@titleId, NULL, @appName, @appDescription, NULL, N'fa-solid fa-bolt', @orderIndex, NULL, 0, 0, @now, @now, 1);
END;

-- Sayfalar
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @titleId, p.Name, p.Description, p.Url, p.Icon, p.OrderIndex, NULL, 0, 0, @now, @now, 0
FROM (VALUES
    (N'Uyarılar',          N'Süren ve geçmiş uyarılar',                                                     N'/smart-alerts',               N'fa-solid fa-triangle-exclamation', 1),
    (N'Uyarı Ayarları',    N'Uygulamayı açma, izlenecek satış kanalları, hangi durumda uyarı geleceği',     N'/smart-alerts/settings',      N'fa-solid fa-sliders',              2),
    (N'Kurulum Sihirbazı', N'Akıllı Uyarılar kurulumu: satış kanalları, uyarılar, telefon bildirimi, açma', N'/smart-alerts/setup',         N'fa-solid fa-wand-magic-sparkles',  3),
    (N'Bildirim Ayarları', N'Akıllı Uyarılar telefon bildirimleri',                                         N'/smart-alerts/notifications', N'fa-regular fa-bell',               4)
) p (Name, Description, Url, Icon, OrderIndex)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = p.Url);

-- Yeni rol
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleDescription = @appName)
    INSERT INTO dbo.Roles (Id, RoleDescription, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @appName, @now, @now);

-- Uygulamanın menüleri → üç rol
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription IN (N'Sistem Yöneticisi', N'Şirket Yöneticisi', @appName)
  AND (m.Id = @titleId OR m.ParentId = @titleId)
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

-- Yeni rolün ortak sayfaları (diğer dar rollerdeki gibi)
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription = @appName
  AND (m.Url IN (N'/apps', N'/dashboard', N'/users/profile', N'/release-notes')
       OR (m.Name = N'Genel' AND m.IsTitle = 1 AND m.ParentId IS NULL))
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

-- Uygulama kaydı ve kullanıcı bağları
IF NOT EXISTS (SELECT 1 FROM dbo.Applications WHERE Code = @appCode)
BEGIN
    DECLARE @applicationId UNIQUEIDENTIFIER = NEWID();

    INSERT INTO dbo.Applications (Id, Code, Name, Description, IsActive, CreatedDate, UpdatedDate)
    VALUES (@applicationId, @appCode, @appName, @appDescription, 1, @now, @now);

    INSERT INTO dbo.ApplicationUsers (Id, ApplicationId, UserId, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @applicationId, u.Id, 1, @now, @now
    FROM dbo.Users u
    WHERE u.IsBlocked = 0;
END;

-- Lisanslar: "Hepsi Birlikte" ve deneme
INSERT INTO dbo.PlanApps (Id, PlanId, AppCode, CreatedDate, UpdatedDate)
SELECT NEWID(), p.Id, @appCode, @now, @now
FROM dbo.Plans p
WHERE (p.Id = 'A1C0DE06-0B67-4E0A-9C11-2E6D0F5B7A06' OR p.IsTrial = 1)
  AND NOT EXISTS (SELECT 1 FROM dbo.PlanApps a WHERE a.PlanId = p.Id AND a.AppCode = @appCode);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.OrderIndex, (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
WHERE m.Url LIKE N'/smart-alerts%' OR (m.Name = N'Akıllı Uyarılar' AND m.IsTitle = 1)
ORDER BY m.IsTitle DESC, m.OrderIndex;
GO
