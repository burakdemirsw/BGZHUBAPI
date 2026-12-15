/*
    Her uygulamanın AI ayarları kendi "Ayarlar" ekranındadır; ortak AI Ayarları sayfası (/ai-settings) kalktı. Yan menü:
      - AI Sohbet              /ai-chat/settings               adı "Ayarlar" olur
      - Soru & Cevap Merkezi   /marketplace-questions/settings  eski /marketplace-questions/ai-settings kaydının adresi ve
                                                               adı değişir (Id, sıra ve rol eşleşmeleri korunur)
      - E-Ticaret AI Asistanı  /storefront/settings            zaten var; /storefront/ai-settings kaydı silinir
      - Ortak /ai-settings kaydı (AddAiSettingsMenu.sql) silinir.

    Ayarlar ekranının bölümü olan sayfaların kaydı SİLİNMEZ, gizlenir (IsInvisible = 1): bölümü kimin göreceği bu
    kayıtların rol eşleşmesinden gelir, özel raporların bildirimi de /ai-chat/saved-reports'u görebilenlere gider.
      - /ai-chat/extensions, /ai-chat/tool-permissions, /ai-chat/saved-reports, /marketplace-questions/test
    Bu sayfalardan birini gören role uygulamanın Ayarlar menüsü de atanır; yoksa bölümüne yan menüden ulaşamaz.

    YALNIZ client bu ekranlarla canlıya yayınlandıktan SONRA çalıştırılır (önce çalıştırılırsa canlıdaki eski client'ta
    Soru & Cevap Merkezi'nin AI Ayarları açılmaz, gizlenen sayfalar menüden ulaşılamaz olur).
    RemoveAppNotificationMenus.sql bundan sonra çalıştırılır.

    Hiç çalıştırılmamış MergeAiSettingsMenus.sql'in yerine geçer.
    İdempotenttir; bilerek yeniden gösterilen bölüm menüsü tekrar çalıştırmada yine gizlenir.
    Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @chatUrl NVARCHAR(200) = N'/ai-chat/settings';
DECLARE @mqUrl NVARCHAR(200) = N'/marketplace-questions/settings', @mqOldUrl NVARCHAR(200) = N'/marketplace-questions/ai-settings';
DECLARE @storefrontUrl NVARCHAR(200) = N'/storefront/settings', @storefrontOldUrl NVARCHAR(200) = N'/storefront/ai-settings';

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @chatUrl)
    THROW 50001, N'AI Sohbet''in Ayarlar menüsü (/ai-chat/settings) yok; önce 2026-12-12/AddAiChatSettingsMenu.sql çalıştırılmalı.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (@mqUrl, @mqOldUrl))
    THROW 50002, N'Soru & Cevap Merkezi''nin AI Ayarları menüsü (/marketplace-questions/ai-settings) yok; önce 2026-12-11/AddMarketplaceQuestionMenus.sql çalıştırılmalı.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @storefrontUrl)
    THROW 50003, N'E-Ticaret AI Asistanı''nın Ayarlar menüsü (/storefront/settings) yok.', 1;

-- Ayarlar ekranının bölümü olan sayfalar
DECLARE @sections TABLE (Url NVARCHAR(200) NOT NULL PRIMARY KEY, SettingsUrl NVARCHAR(200) NOT NULL);
INSERT INTO @sections (Url, SettingsUrl) VALUES
    (N'/ai-chat/extensions',         @chatUrl),
    (N'/ai-chat/tool-permissions',   @chatUrl),
    (N'/ai-chat/saved-reports',      @chatUrl),
    (N'/marketplace-questions/test', @mqUrl);

BEGIN TRANSACTION;

-- Soru & Cevap: kayıt yeni adrese geçer. Yeni adres elle açılmışsa eski kaydın rolleri ona aktarılır, eski kayıt aşağıda silinir.
UPDATE dbo.Menus
SET Url = @mqUrl, UpdatedDate = @now
WHERE Url = @mqOldUrl AND NOT EXISTS (SELECT 1 FROM dbo.Menus x WHERE x.Url = @mqUrl);

UPDATE m
SET Name = N'Ayarlar', Description = v.Description, IsInvisible = 0, UpdatedDate = @now
FROM dbo.Menus m
JOIN (VALUES
    (@chatUrl, N'AI Sohbet ayarları: yapay zekâ modeli, eklentiler, araç izinleri, özel raporlar ve bildirimler'),
    (@mqUrl,   N'Soru & Cevap Merkezi ayarları: yapay zekâ modeli, cevaplama, test alanı ve bildirimler')
) v (Url, Description) ON v.Url = m.Url
WHERE m.Name <> N'Ayarlar' OR m.IsInvisible = 1;

-- Bölümlerden birini (ya da eski AI Ayarları kaydını) gören rol Ayarlar menüsünü de görür
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, src.SettingsMenuId, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId, t.Id AS SettingsMenuId
      FROM (SELECT Url, SettingsUrl FROM @sections UNION ALL SELECT @mqOldUrl, @mqUrl) s
      JOIN dbo.Menus m ON m.Url = s.Url AND m.IsBlocked = 0
      JOIN dbo.RoleMenus rm ON rm.MenuId = m.Id AND rm.IsBlocked = 0
      JOIN dbo.Menus t ON t.Url = s.SettingsUrl) src
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = src.SettingsMenuId);

UPDATE m
SET IsInvisible = 1, UpdatedDate = @now
FROM dbo.Menus m
JOIN @sections s ON s.Url = m.Url
WHERE m.IsInvisible = 0;

-- Yerine Ayarlar ekranı geçen kayıtlar
DECLARE @old TABLE (Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY);
INSERT INTO @old (Id)
SELECT Id FROM dbo.Menus WHERE Url IN (N'/ai-settings', @mqOldUrl, @storefrontOldUrl);

IF EXISTS (SELECT 1 FROM dbo.Menus WHERE ParentId IN (SELECT Id FROM @old))
    THROW 50004, N'Kaldırılacak AI Ayarları menülerinden birinin altında başka menü var; önce taşınmalı.', 1;

-- E-Ticaret AI Asistanı'nın AI Ayarları'nı görüp Ayarlar'ını göremeyen roller (boş olması beklenir). Ayarlar ekranı mağazanın
-- bütün ayarlarını değiştirdiğinden rol kendiliğinden eklenmez; isteniyorsa /admin/role-menus'ten verilir.
SELECT r.RoleDescription, @storefrontOldUrl AS OldUrl, @storefrontUrl AS NewUrl
FROM dbo.Menus m
JOIN dbo.RoleMenus rm ON rm.MenuId = m.Id AND rm.IsBlocked = 0
JOIN dbo.Roles r ON r.Id = rm.RoleId
WHERE m.Url = @storefrontOldUrl
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x JOIN dbo.Menus t ON t.Id = x.MenuId
                  WHERE x.RoleId = rm.RoleId AND x.IsBlocked = 0 AND t.Url = @storefrontUrl)
ORDER BY r.RoleDescription;

DELETE FROM dbo.RoleMenus WHERE MenuId IN (SELECT Id FROM @old);
DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @old);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex, m.IsBlocked, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url LIKE N'/ai-chat/%' OR m.Url LIKE N'/marketplace-questions/%' OR m.Url LIKE N'%/ai-settings' OR m.Url = N'/storefront/settings'
ORDER BY p.Name, m.OrderIndex;
GO
