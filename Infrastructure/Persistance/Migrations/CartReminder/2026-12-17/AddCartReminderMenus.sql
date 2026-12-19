/*
    Kenar menü: "Sepet Hatırlatma" ayrı başlık ("E-Ticaret SMS"in hemen altı; o yoksa en sonda) ve altında
      - Hatırlatmalar         /cart-reminder                  (giden, bekleyen ve gönderilmeyen SMS'ler)
      - Ayarlar               /cart-reminder/settings         (site, SMS terminali, kurallar, hediye çeki, metin, bildirim, durum)
      - Arka Plan Servisleri  /cart-reminder/background-jobs
      - Kurulum Sihirbazı     /cart-reminder/setup            (gizli: Ayarlar ekranındaki düğmeden açılır)

    Roller: Sistem Yöneticisi, Şirket Yöneticisi ve yeni "Sepet Hatırlatma" rolü. Yeni rol diğer dar rollerin ortak sayfalarını da
    alır (Uygulamalar, Genel başlığı, Ana Sayfa, Profil, Sürüm Notları).

    Uygulama kaydı (dbo.Applications, CART_REMINDER): ilk açılışta engelli olmayan bütün kullanıcılar bağlanır (yeni kullanıcılar
    zaten AuthService.GrantDefaultAccessAsync ile bağlanır). Uygulama önceden açıldıysa bağlara dokunulmaz.

    Lisans: "Hepsi Birlikte" ve deneme lisansına eklenir. Tekil "Sepet Hatırlatma" lisansı burada açılmaz; fiyatı Lisanslar
    ekranından (/admin/plans) girilir.

    Tabloları kurmaz (AddCartReminder.sql, API açılırken kendiliğinden çalışır). API ve client yayınından SONRA çalıştırılır; önce
    çalışırsa menü açılmayan sayfaya gider. İdempotenttir (aynı url, rol, rol-menü eşleşmesi, uygulama kodu ya da lisans bağı tekrar
    eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @appName NVARCHAR(100) = N'Sepet Hatırlatma';
DECLARE @appCode NVARCHAR(50) = N'CART_REMINDER';
DECLARE @appDescription NVARCHAR(500) =
    N'Ödemesi yarım kalan siparişin müşterisine SMS ile hatırlatma gönderir, isterseniz hediye çeki de verir';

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
    VALUES (@titleId, NULL, @appName, @appDescription, NULL, N'fa-solid fa-cart-arrow-down', @orderIndex, NULL, 0, 0, @now, @now, 1);
END;

-- Sayfalar
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @titleId, p.Name, p.Description, p.Url, p.Icon, p.OrderIndex, NULL, 0, p.IsInvisible, @now, @now, 0
FROM (VALUES
    (N'Hatırlatmalar',        N'Giden, bekleyen ve gönderilmeyen hatırlatma SMS''leri',                         N'/cart-reminder',                 N'fa-solid fa-comment-sms',         1, 0),
    (N'Ayarlar',              N'E-ticaret sitesi, SMS terminali, gönderim kuralları, hediye çeki ve SMS metni', N'/cart-reminder/settings',        N'fa-solid fa-sliders',             2, 0),
    (N'Arka Plan Servisleri', N'Sepet hatırlatma servisinin durumu',                                            N'/cart-reminder/background-jobs', N'fa-solid fa-gears',               3, 0),
    (N'Kurulum Sihirbazı',    N'Sepet Hatırlatma kurulumu: site, SMS terminali, hediye çeki, metin, açma',      N'/cart-reminder/setup',           N'fa-solid fa-wand-magic-sparkles', 4, 1)
) p (Name, Description, Url, Icon, OrderIndex, IsInvisible)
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
  AND (m.Url IN (N'/apps', N'/overview', N'/dashboard', N'/users/profile', N'/release-notes')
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

SELECT m.Name, m.Url, m.OrderIndex, m.IsInvisible, (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
WHERE m.Url LIKE N'/cart-reminder%' OR (m.Name = N'Sepet Hatırlatma' AND m.IsTitle = 1)
ORDER BY m.IsTitle DESC, m.OrderIndex;
GO
