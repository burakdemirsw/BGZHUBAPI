/*
    Kenar menü: "E-Ticaret AI Asistanı" ayrı başlık ("E-Ticaret SMS"in hemen altı) ve altında
      - Ayarlar               /storefront/settings         (site, alan adları, görünüm, telefon doğrulama, havale bilgisi,
                                                             AI modeli, kurulum kodu, ürün dizini)
      - Mağaza Bilgileri      /storefront/knowledge        (asistanın cevaplarda kullandığı kargo, iade, ödeme… bilgileri)
      - Ödeme Yöntemleri      /storefront/payment-methods  (Havale / EFT, Kapıda Ödeme: aç / kapa, sitedeki numaralar)
      - Arka Plan Servisleri  /background-jobs             (ortak sayfa; ürün taraması işi. Diğer uygulamalardaki gibi ikinci kayıt)

    Roller: Sistem Yöneticisi, Şirket Yöneticisi ve yeni "E-Ticaret AI Asistanı" rolü. Yeni rol diğer dar rollerin ortak
    sayfalarını da alır (Uygulamalar, Genel başlığı, Ana Sayfa, Profil, Sürüm Notları).

    Önkoşul: CreateStorefrontTables.sql. İdempotenttir; tekrar çalıştırılabilir (aynı url, aynı rol ya da aynı rol-menü
    eşleşmesi tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

-- Başlık
DECLARE @titleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = N'E-Ticaret AI Asistanı' AND IsTitle = 1 AND ParentId IS NULL);

IF @titleId IS NULL
BEGIN
    SET @titleId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@titleId, NULL, N'E-Ticaret AI Asistanı', N'E-ticaret sitesine eklenen, ürün sorularını yanıtlayıp sohbetten sipariş alan asistan',
            NULL, N'fa-solid fa-robot', 5, NULL, 0, 0, @now, @now, 1);
END

-- Sayfalar
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/settings')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Ayarlar', N'Asistanın bağlı olduğu site, alan adları, görünüm, telefon doğrulama, havale bilgisi, kurulum kodu, ürün dizini',
            N'/storefront/settings', N'fa-solid fa-sliders', 1, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/knowledge')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Mağaza Bilgileri', N'Asistanın cevaplarda kullandığı kargo, iade, ödeme, beden gibi bilgiler',
            N'/storefront/knowledge', N'fa-solid fa-book-open', 2, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/payment-methods')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Ödeme Yöntemleri', N'Sohbette sunulan Havale / EFT ve Kapıda Ödeme seçenekleri, sitedeki ödeme numaraları',
            N'/storefront/payment-methods', N'fa-solid fa-credit-card', 3, NULL, 0, 0, @now, @now, 0);

-- Arka plan servisleri sayfası ortaktır; diğer uygulamalardaki gibi bu başlığın altında da ikinci kaydı olur.
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/background-jobs' AND ParentId = @titleId)
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Arka Plan Servisleri', N'Asistanın ürün taraması işinin çalışma durumu',
            N'/background-jobs', N'fa-solid fa-clock-rotate-left', 4, NULL, 0, 0, @now, @now, 0);

-- Yeni rol
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleDescription = N'E-Ticaret AI Asistanı')
    INSERT INTO dbo.Roles (Id, RoleDescription, CreatedDate, UpdatedDate)
    VALUES (NEWID(), N'E-Ticaret AI Asistanı', @now, @now);

-- Uygulamanın menüleri → üç rol
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription IN (N'Sistem Yöneticisi', N'Şirket Yöneticisi', N'E-Ticaret AI Asistanı')
  AND (m.Id = @titleId OR m.ParentId = @titleId)
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

-- Yeni rolün ortak sayfaları (diğer dar rollerdeki gibi)
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription = N'E-Ticaret AI Asistanı'
  AND (m.Url IN (N'/apps', N'/dashboard', N'/users/profile', N'/release-notes')
       OR (m.Name = N'Genel' AND m.IsTitle = 1 AND m.ParentId IS NULL))
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
