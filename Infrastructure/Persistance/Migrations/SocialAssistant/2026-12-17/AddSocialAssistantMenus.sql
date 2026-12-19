/*
    Kenar menü: "Sosyal Medya AI Asistanı" ayrı başlık ("Web Sitesi AI Asistanı"nın hemen altı; o yoksa en sonda) ve altında
      - Sohbetler             /conversations                        (ortak ekran; bu gruptaki satır, ötekiler gibi)
      - Müşteri Şikâyetleri   /conversations/complaints             (ortak ekran)
      - Talepler              /storefront/leads                     (ortak ekran: Web Sitesi AI Asistanı'nın Talepler'i; 2026-12-18)
      - Hazır Cevaplar        /social-assistant/canned-answers
      - Bilgi Bankası         /social-assistant/knowledge
      - Arka Plan Servisleri  /social-assistant/background-jobs
      - Ayarlar               /social-assistant/settings            (kanallar, ürün sitesi, mesajlar, yönlendirmeler, mesai, AI, bildirim)
      - Sosyal Medya Mesajları /social-assistant/conversations      (gizli: Sohbetler'de Instagram mesajlarını kimin göreceği buradan)

    Roller: Sistem Yöneticisi, Şirket Yöneticisi ve yeni "Sosyal Medya AI Asistanı" rolü. Yeni rol diğer dar rollerin ortak
    sayfalarını da alır (Uygulamalar, Genel başlığı, Ana Sayfa, Profil, Sürüm Notları).

    Uygulama kaydı (dbo.Applications, SOCIAL_ASSISTANT): ilk açılışta engelli olmayan bütün kullanıcılar bağlanır (yeni
    kullanıcılar zaten AuthService.GrantDefaultAccessAsync ile bağlanır). Uygulama önceden açıldıysa bağlara dokunulmaz.
    Eski, kullanılmayan SOCIAL_MEDIA_AI_CHAT kaydına dokunulmaz.

    AI modeli: Web Sitesi AI Asistanı'nın genel model seçimi (firmaya özel olmayan) bu uygulamaya da kopyalanır; sonra Ayarlar →
    Yapay Zekâ'dan (Sistem Yöneticisi) ayrıca değişir. Kayıt varsa dokunulmaz.

    Lisans: "Hepsi Birlikte" ve deneme lisansına eklenir. Tekil "Sosyal Medya AI Asistanı" lisansı burada açılmaz; fiyatı
    Lisanslar ekranından (/admin/plans) girilir.

    Tabloları kurmaz (AddSocialAssistant.sql, API açılırken kendiliğinden çalışır). API ve client yayınından SONRA çalıştırılır;
    önce çalışırsa menü açılmayan sayfaya gider ve Instagram mesajları eski API'de görünmeye devam eder. İdempotenttir (aynı url,
    rol, rol-menü eşleşmesi, uygulama kodu ya da lisans bağı tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @appName NVARCHAR(100) = N'Sosyal Medya AI Asistanı';
DECLARE @appCode NVARCHAR(50) = N'SOCIAL_ASSISTANT';
DECLARE @appDescription NVARCHAR(500) =
    N'Instagram mesajlarını yapay zekâ ile cevaplar: ürün önerir, beden sorar, gerektiğinde müşteri temsilcisine bırakır';

-- Başlık
DECLARE @titleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = @appName AND IsTitle = 1 AND ParentId IS NULL);

IF @titleId IS NULL
BEGIN
    DECLARE @orderIndex INT = ISNULL(
        (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Name = N'Web Sitesi AI Asistanı' AND IsTitle = 1 AND ParentId IS NULL),
        ISNULL((SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId IS NULL), 0)) + 1;

    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId IS NULL AND OrderIndex >= @orderIndex;

    SET @titleId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@titleId, NULL, @appName, @appDescription, NULL, N'fa-solid fa-hashtag', @orderIndex, NULL, 0, 0, @now, @now, 1);
END;

-- Sayfalar (Sohbetler ve Müşteri Şikâyetleri ortak ekran: başka grupta da aynı adresle durur, bu grupta yoksa eklenir)
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @titleId, p.Name, p.Description, p.Url, p.Icon, p.OrderIndex, NULL, 0, p.IsInvisible, @now, @now, 0
FROM (VALUES
    (N'Sohbetler',              N'Instagram mesajları ve AI asistanın cevapları',                         N'/conversations',                    N'fa-solid fa-comments',          0, 0, 1),
    (N'Müşteri Şikâyetleri',    N'Sohbetlerden kaydedilen müşteri şikâyetleri',                           N'/conversations/complaints',         N'fa-regular fa-flag',            1, 0, 1),
    (N'Hazır Cevaplar',         N'Sosyal medya mesajlarında kullanılan hazır cevaplar',                   N'/social-assistant/canned-answers',  N'fa-solid fa-bolt',              2, 0, 0),
    (N'Bilgi Bankası',          N'Asistanın talimatları, politikalar ve bilgiler',                        N'/social-assistant/knowledge',       N'fa-solid fa-book-open',         3, 0, 0),
    (N'Arka Plan Servisleri',   N'Mesajları çeken ve cevaplayan servislerin durumu',                      N'/social-assistant/background-jobs', N'fa-solid fa-clock-rotate-left', 4, 0, 0),
    (N'Ayarlar',                N'Kanallar, ürün sitesi, mesajlar, yönlendirmeler, mesai saatleri, AI',   N'/social-assistant/settings',        N'fa-solid fa-sliders',           5, 0, 0),
    (N'Sosyal Medya Mesajları', N'Sohbetler ekranında sosyal medya mesajlarını görme yetkisi',            N'/social-assistant/conversations',   N'fa-brands fa-instagram',        6, 1, 0)
) p (Name, Description, Url, Icon, OrderIndex, IsInvisible, IsShared)
WHERE (p.IsShared = 0 AND NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = p.Url))
   OR (p.IsShared = 1 AND NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = p.Url AND m.ParentId = @titleId));

-- Talepler (2026-12-18): asistanın Instagram'da aldığı teklif / randevu / demo talepleri Web Sitesi AI Asistanı'nın Talepler
-- ekranına düşer; bu gruba da aynı adresle eklenir, Müşteri Şikâyetleri'nin altına.
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/leads' AND ParentId = @titleId)
BEGIN
    UPDATE dbo.Menus SET OrderIndex = OrderIndex + 1, UpdatedDate = @now WHERE ParentId = @titleId AND OrderIndex >= 2;
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Talepler', N'Mesajlardan bırakılan teklif, randevu ve demo talepleri', N'/storefront/leads', N'fa-solid fa-clipboard-list', 2, NULL, 0, 0, @now, @now, 0);
END;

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

-- AI modeli: Web Sitesi AI Asistanı'nın genel seçimi
INSERT INTO dbo.AiAppModelSettings (Id, AppCode, CompanyId, AiProviderId, AiModelId, CreatedDate, UpdatedDate)
SELECT TOP 1 NEWID(), @appCode, NULL, s.AiProviderId, s.AiModelId, SYSUTCDATETIME(), SYSUTCDATETIME()
FROM dbo.AiAppModelSettings s
WHERE s.AppCode = N'STOREFRONT_ASSISTANT' AND s.CompanyId IS NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.AiAppModelSettings x WHERE x.AppCode = @appCode AND x.CompanyId IS NULL);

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
WHERE m.Url LIKE N'/social-assistant%'
   OR (m.Name = N'Sosyal Medya AI Asistanı' AND m.IsTitle = 1)
   OR m.ParentId = (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = N'Sosyal Medya AI Asistanı' AND IsTitle = 1 AND ParentId IS NULL)
ORDER BY m.IsTitle DESC, m.OrderIndex;
GO
