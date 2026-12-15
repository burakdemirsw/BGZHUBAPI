/*
    Uygulamaların "Bildirim Ayarları" menüleri kalkar; bildirimler uygulamanın Ayarlar ekranındaki "Bildirimler"
    bölümündedir:
      - Sipariş Takip & İade   /otp/notifications                    → /otp/settings?section=notifications
      - E-Ticaret SMS          /order-sms/notifications              → /order-sms/settings?section=notifications
      - Akıllı Uyarılar        /smart-alerts/notifications           → /smart-alerts/settings?section=notifications
      - E-Ticaret AI Asistanı  /storefront/notifications             → /storefront/settings?section=notifications
      - AI Sohbet              /ai-chat/notifications                → /ai-chat/settings?section=notifications
      - Soru & Cevap Merkezi   /marketplace-questions/notifications  → /marketplace-questions/settings?section=notifications
    Eski adresler client'ta yeni yerine yönlenir. Bütün uygulamaların bildirimlerini gösteren genel sayfa
    (/settings/notifications, Profil'den açılır) kalır.

    YALNIZ client bu bölümlerle canlıya yayınlandıktan SONRA çalıştırılır (önce çalıştırılırsa canlıdaki eski client'ta
    bildirim ayarları açılmaz). SplitAiSettingsMenusByApp.sql'den sonra çalıştırılır: Soru & Cevap Merkezi'nin Ayarlar
    menüsünü (/marketplace-questions/settings) o açar. Ayarlar menülerinden biri yoksa ya da gizliyse bir şey silinmez,
    hata verir.

    Rol eklenmez: bildirim menüsünü görüp Ayarlar ekranını göremeyen rol varsa ilk sonuçta listelenir, ayar yetkisi
    isteniyorsa /admin/role-menus'ten verilir.

    AddNotificationSettingsMenus.sql ya da AddSmartAlertsMenus.sql yeniden çalıştırılırsa menüler geri gelir; ardından bu
    script de çalıştırılır. İdempotenttir; ikinci çalıştırmada silecek kayıt bulamaz.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @moved TABLE (OldUrl NVARCHAR(200) NOT NULL PRIMARY KEY, NewUrl NVARCHAR(200) NOT NULL);
INSERT INTO @moved (OldUrl, NewUrl) VALUES
    (N'/otp/notifications',                   N'/otp/settings'),
    (N'/order-sms/notifications',             N'/order-sms/settings'),
    (N'/smart-alerts/notifications',          N'/smart-alerts/settings'),
    (N'/storefront/notifications',            N'/storefront/settings'),
    (N'/ai-chat/notifications',               N'/ai-chat/settings'),
    (N'/marketplace-questions/notifications', N'/marketplace-questions/settings');

DECLARE @old TABLE (Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY, NewUrl NVARCHAR(200) NOT NULL);
INSERT INTO @old (Id, NewUrl)
SELECT m.Id, v.NewUrl
FROM dbo.Menus m
JOIN @moved v ON v.OldUrl = m.Url;

IF EXISTS (SELECT 1 FROM @old o
           WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus t WHERE t.Url = o.NewUrl AND t.IsBlocked = 0 AND t.IsInvisible = 0))
    THROW 50001, N'Bildirimlerin taşındığı Ayarlar menülerinden biri yok ya da gizli. Önce SplitAiSettingsMenusByApp.sql çalıştırılmalı.', 1;

IF EXISTS (SELECT 1 FROM dbo.Menus WHERE ParentId IN (SELECT Id FROM @old))
    THROW 50002, N'Kaldırılacak Bildirim Ayarları menülerinden birinin altında başka menü var; önce taşınmalı.', 1;

-- Bildirim menüsünü görüp yeni yerini göremeyen roller (boş olması beklenir)
SELECT r.RoleDescription, m.Url AS OldUrl, o.NewUrl
FROM @old o
JOIN dbo.Menus m ON m.Id = o.Id
JOIN dbo.RoleMenus rm ON rm.MenuId = o.Id AND rm.IsBlocked = 0
JOIN dbo.Roles r ON r.Id = rm.RoleId
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.RoleMenus x
    JOIN dbo.Menus t ON t.Id = x.MenuId
    WHERE x.RoleId = rm.RoleId AND x.IsBlocked = 0 AND t.Url = o.NewUrl)
ORDER BY r.RoleDescription, m.Url;

DELETE FROM dbo.RoleMenus WHERE MenuId IN (SELECT Id FROM @old);
DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @old);

COMMIT TRANSACTION;
GO

-- Yalnız genel sayfa (/settings/notifications) kalır
SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url LIKE N'%/notifications'
ORDER BY p.Name, m.OrderIndex;
GO
