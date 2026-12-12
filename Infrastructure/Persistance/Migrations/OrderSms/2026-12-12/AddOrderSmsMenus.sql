/*
    Kenar menü: "E-Ticaret SMS" ayrı başlık ("Sipariş Takip & İade"nin hemen altı) ve altında
      - Ayarlar               /order-sms/settings        (uygulamayı aç / kapa, e-ticaret sitesi, SMS terminali, durum)
      - SMS Metinleri         /order-sms/templates       (sitenin her sipariş durumu için ayrı metin)
      - Kargo Eşleme          /order-sms/cargo-mappings  (sitedeki kargo → uygulamadaki kargo)
      - Gönderim Kayıtları    /order-sms/messages        (hangi siparişe hangi SMS gitti)
      - Raporlar              /order-sms/reports         (gönderim sayıları, günlük dağılım, hata nedenleri)
      - Arka Plan Servisleri  /background-jobs           (ortak sayfa; Soru & Cevap Merkezi'ndeki gibi ikinci menü kaydı)
      - Kurulum Sihirbazı     /order-sms/setup           (site, SMS terminali, durum metinleri, arka plan işi, açma; her uygulamada
                                                         kurulum en sondadır)

    Roller: Sistem Yöneticisi, Şirket Yöneticisi ve yeni "E-Ticaret SMS" rolü. Yeni rol diğer dar rollerin ortak
    sayfalarını da alır (Uygulamalar, Genel başlığı, Ana Sayfa, Profil, Sürüm Notları).

    Uygulamanın ilk adı "Sipariş SMS" idi; o adla açılmış başlık ve rol yeni ada çevrilir.

    Önkoşul: CreateOrderSmsTables.sql. İdempotenttir; tekrar çalıştırılabilir (aynı url, aynı rol ya da aynı rol-menü
    eşleşmesi tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

-- Eski ad ("Sipariş SMS") → yeni ad
UPDATE dbo.Menus SET Name = N'E-Ticaret SMS', UpdatedDate = @now
WHERE Name = N'Sipariş SMS' AND IsTitle = 1 AND ParentId IS NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Name = N'E-Ticaret SMS' AND IsTitle = 1 AND ParentId IS NULL);

UPDATE dbo.Roles SET RoleDescription = N'E-Ticaret SMS', UpdatedDate = @now
WHERE RoleDescription = N'Sipariş SMS'
  AND NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleDescription = N'E-Ticaret SMS');

-- Eski açıklamalar (ilk ad ve "uygulama" teriminden önceki metin) yenisiyle değiştirilir
UPDATE dbo.Menus SET Description = N'E-Ticaret SMS uygulamasını açma, e-ticaret sitesi ve SMS terminali seçimi, uygulama durumu', UpdatedDate = @now
WHERE Url = N'/order-sms/settings'
  AND Description IN (N'Sipariş SMS modülünü açma, e-ticaret sitesi ve SMS terminali seçimi, modül durumu',
                      N'E-Ticaret SMS modülünü açma, e-ticaret sitesi ve SMS terminali seçimi, modül durumu');

-- Başlık
DECLARE @titleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = N'E-Ticaret SMS' AND IsTitle = 1 AND ParentId IS NULL);

IF @titleId IS NULL
BEGIN
    SET @titleId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@titleId, NULL, N'E-Ticaret SMS', N'E-ticaret siparişlerinin durumu değişince müşteriye otomatik SMS',
            NULL, N'fa-solid fa-comment-sms', 4, NULL, 0, 0, @now, @now, 1);
END

-- Sayfalar
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/settings')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Ayarlar', N'E-Ticaret SMS uygulamasını açma, e-ticaret sitesi ve SMS terminali seçimi, uygulama durumu',
            N'/order-sms/settings', N'fa-solid fa-sliders', 1, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/templates')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'SMS Metinleri', N'Sipariş durumlarına göre gönderilecek SMS metinleri',
            N'/order-sms/templates', N'fa-solid fa-message', 2, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/cargo-mappings')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Kargo Eşleme', N'E-ticaret sitesindeki kargo firmalarının uygulamadaki karşılığı',
            N'/order-sms/cargo-mappings', N'fa-solid fa-truck-arrow-right', 3, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/messages')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Gönderim Kayıtları', N'Siparişlere gönderilen SMS''ler ve gönderilemeyenlerin nedeni',
            N'/order-sms/messages', N'fa-solid fa-list-check', 4, NULL, 0, 0, @now, @now, 0);

-- Kurulum, rapor ve arka plan servisleri (12.12.2026)
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/setup')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Kurulum Sihirbazı', N'E-Ticaret SMS kurulumu: e-ticaret sitesi, SMS terminali, durum metinleri, arka plan servisi',
            N'/order-sms/setup', N'fa-solid fa-wand-magic-sparkles', 7, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/reports')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Raporlar', N'Gönderilen ve gönderilemeyen SMS sayıları, günlük dağılım, sipariş durumuna göre kırılım, hata nedenleri',
            N'/order-sms/reports', N'fa-solid fa-chart-column', 5, NULL, 0, 0, @now, @now, 0);

-- Arka plan servisleri sayfası ortaktır; Soru & Cevap Merkezi gibi bu başlığın altında da ikinci kaydı olur.
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/background-jobs' AND ParentId = @titleId)
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Arka Plan Servisleri', N'E-Ticaret SMS gönderim işinin çalışma durumu',
            N'/background-jobs', N'fa-solid fa-clock-rotate-left', 6, NULL, 0, 0, @now, @now, 0);

-- Yeni rol
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleDescription = N'E-Ticaret SMS')
    INSERT INTO dbo.Roles (Id, RoleDescription, CreatedDate, UpdatedDate)
    VALUES (NEWID(), N'E-Ticaret SMS', @now, @now);

-- E-Ticaret SMS menüleri → üç rol
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription IN (N'Sistem Yöneticisi', N'Şirket Yöneticisi', N'E-Ticaret SMS')
  AND (m.Id = @titleId OR m.ParentId = @titleId)
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

-- Yeni rolün ortak sayfaları (diğer dar rollerdeki gibi)
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription = N'E-Ticaret SMS'
  AND (m.Url IN (N'/apps', N'/dashboard', N'/users/profile', N'/release-notes')
       OR (m.Name = N'Genel' AND m.IsTitle = 1 AND m.ParentId IS NULL))
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
