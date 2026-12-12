/*
    Telefon bildirimleri (Web Push) menüleri.
      - Genel   : /settings/notifications — bütün uygulamaların bildirimleri tek sayfada. Profil ve Sürüm Notları gibi
                  kenar menüde görünmez (IsInvisible); Profil'deki karttan ve adresle açılır. Şirket Yöneticisi ve
                  Sistem Yöneticisi görür.
      - Her uygulamanın menüsünde görünen "Bildirim Ayarları" (yalnız o uygulamanın bildirimleri):
          AI Sohbet              /ai-chat/notifications                (grup: /ai-chat/settings'in grubu)
          Soru & Cevap Merkezi   /marketplace-questions/notifications  (grup: /marketplace-questions/ai-settings'in grubu)
          Sipariş Takip & İade   /otp/notifications                    (grup: Sipariş Takip Ayarları, /otp/settings'in grubu)
          E-Ticaret SMS          /order-sms/notifications              (grup: /order-sms/settings'in grubu)
          E-Ticaret AI Asistanı  /storefront/notifications             (grup: /storefront/settings'in grubu)
        Menü grubunun sonuna eklenir; kurulum sihirbazı yine en sona alınır (MoveSetupMenusLast.sql ile aynı kural).
        Rolleri uygulamanın ayar menüsünden kopyalanır (o ayarı gören roller bildirim ayarını da görür).
    Yetkiyi API verir: ayarlar firmanın kendi kaydıdır, başka firmanın ayarı yalnız Sistem Yöneticisi'ne açıktır.

    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez, kurulum zaten en
    sondaysa dokunulmaz).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @name NVARCHAR(100) = N'Bildirim Ayarları';
DECLARE @icon NVARCHAR(100) = N'fa-regular fa-bell';

-- Url: yeni menü. GroupUrl: grubu bulunacak menü. RoleUrl: rolleri kopyalanacak menü (NULL: aşağıdaki rol adları).
DECLARE @items TABLE (
    Url NVARCHAR(200) NOT NULL,
    GroupUrl NVARCHAR(200) NOT NULL,
    RoleUrl NVARCHAR(200) NULL,
    IsInvisible BIT NOT NULL,
    Description NVARCHAR(500) NOT NULL,
    ParentId UNIQUEIDENTIFIER NULL);

INSERT INTO @items (Url, GroupUrl, RoleUrl, IsInvisible, Description) VALUES
    (N'/settings/notifications',              N'/users/profile',                     NULL,                                  1, N'Bütün uygulamaların telefon bildirimleri: bu cihaz ve firmanın bildirim tipleri'),
    (N'/ai-chat/notifications',               N'/ai-chat/settings',                  N'/ai-chat/settings',                  0, N'AI Sohbet telefon bildirimleri'),
    (N'/marketplace-questions/notifications', N'/marketplace-questions/ai-settings', N'/marketplace-questions/ai-settings', 0, N'Soru & Cevap Merkezi telefon bildirimleri: yeni soru, AI''ın beklettiği cevap, süresi dolmak üzere olan sorular'),
    (N'/otp/notifications',                   N'/otp/settings',                      N'/otp/settings',                      0, N'Sipariş Takip & İade telefon bildirimleri'),
    (N'/order-sms/notifications',             N'/order-sms/settings',                N'/order-sms/settings',                0, N'E-Ticaret SMS telefon bildirimleri'),
    (N'/storefront/notifications',            N'/storefront/settings',               N'/storefront/settings',               0, N'E-Ticaret AI Asistanı telefon bildirimleri');

UPDATE i
SET ParentId = (SELECT TOP 1 m.ParentId FROM dbo.Menus m WHERE m.Url = i.GroupUrl AND m.ParentId IS NOT NULL)
FROM @items i;

IF EXISTS (SELECT 1 FROM @items WHERE ParentId IS NULL)
    THROW 50001, N'Bildirim Ayarları menüsünün ekleneceği grup bulunamadı.', 1;

-- Menüler (yoksa eklenir): grubun sonuna.
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), i.ParentId, @name, i.Description, i.Url, @icon,
       ISNULL((SELECT MAX(o.OrderIndex) FROM dbo.Menus o WHERE o.ParentId = i.ParentId), 0) + 1,
       NULL, 0, i.IsInvisible, @now, @now, 0
FROM @items i
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = i.Url);

-- Kurulum sihirbazı uygulamanın menüsünde en sonda kalır.
UPDATE s
SET OrderIndex = x.MaxOrderIndex + 1, UpdatedDate = @now
FROM dbo.Menus s
CROSS APPLY (SELECT MAX(o.OrderIndex) AS MaxOrderIndex FROM dbo.Menus o WHERE o.ParentId = s.ParentId AND o.Id <> s.Id) x
WHERE s.ParentId IN (SELECT ParentId FROM @items)
  AND s.Url LIKE N'%/setup'
  AND x.MaxOrderIndex IS NOT NULL
  AND s.OrderIndex <= x.MaxOrderIndex;

-- Uygulama menüleri: uygulamanın ayar menüsünü gören roller.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM @items i
JOIN dbo.Menus ref ON ref.Url = i.RoleUrl
JOIN dbo.RoleMenus src ON src.MenuId = ref.Id AND src.IsBlocked = 0
JOIN dbo.Menus m ON m.Url = i.Url
WHERE i.RoleUrl IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id)
GROUP BY src.RoleId, m.Id;

-- Genel menü: Şirket Yöneticisi ve Sistem Yöneticisi.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
JOIN @items i ON i.RoleUrl IS NULL
JOIN dbo.Menus m ON m.Url = i.Url
WHERE r.RoleDescription IN (N'Şirket Yöneticisi', N'Sistem Yöneticisi')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.Icon, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.ParentId IN (SELECT ParentId FROM dbo.Menus WHERE Url LIKE N'%/notifications')
ORDER BY p.Name, m.OrderIndex;
GO
