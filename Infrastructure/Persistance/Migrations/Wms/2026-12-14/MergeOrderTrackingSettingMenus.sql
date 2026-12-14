/*
    Kenar menü, "Sipariş Takip & İade": şirketin değiştirdiği bütün ayarlar tek menüde, "Ayarlar" (/otp/settings).
      - "Ayarlar"ın adresi /otp/customer-panel'den /otp/settings'e geçer.
      - Ayarlar'a taşınan ekranların menüleri kapatılır (silinmez): Sayfa Ayarları (/otp/settings'in eski sahibi; kapanırken
        /otp/customer-panel adresini alır), E-Ticaret Siteleri, SMS Operatörü, İade Nedenleri, İade Bilgilendirme Maddeleri,
        İade Kargo Şirketleri, İade Kuralları.
      - Bütün şirketlere ait tanımlar "Platform Tanımları" grubunda toplanır, yalnız Sistem Yöneticisi görür: İade Talebi
        Durumları, İade Sonrası İşlem Tipleri, Ayar Tanımları.
      - Sıra: ..., Platform Tanımları, Kurulum Sihirbazı, Ayarlar, Bildirim Ayarları.

    Client'ın bu ekranı içeren sürümü yayınlanır yayınlanmaz çalıştırılır. Önce çalışırsa eski client'ta "Ayarlar" eski Sayfa
    Ayarları ekranını açar; geç çalışırsa Sayfa Ayarları menüsü atanmamış rol Ayarlar'a giremez (eski adres /otp/settings'e
    yönlenir, yetki o adresten sorulur).

    Ayarlar'ı, eski "Ayarlar"ı ve "Sayfa Ayarları"nı gören roller görür. Kapatılan menülerden birini görüp Ayarlar'ı görmeyen
    rol sonda listelenir; görmesi gerekiyorsa /admin/role-menus'ten eklenir.

    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @titleId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/otp/setup');
DECLARE @adminRoleId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Roles WHERE RoleDescription = N'Sistem Yöneticisi');

IF @titleId IS NULL OR @adminRoleId IS NULL
    THROW 50001, N'/otp/setup menüsünün başlığı ya da "Sistem Yöneticisi" rolü bulunamadı.', 1;

DECLARE @merged TABLE (Url NVARCHAR(200) PRIMARY KEY);
INSERT INTO @merged VALUES
    (N'/otp/ecommerce-sites'), (N'/otp/sms-operator'), (N'/otp/return-reasons'), (N'/otp/return-instructions'),
    (N'/otp/claim-cargo-companies'), (N'/otp/return-rules');

DECLARE @platform TABLE (Url NVARCHAR(200) PRIMARY KEY, Seq INT);
INSERT INTO @platform VALUES
    (N'/otp/claim-status', 1), (N'/otp/after-return-actions', 2), (N'/otp/setting-definitions', 3);

BEGIN TRANSACTION;

-- 1) Ayarlar /otp/settings'e geçer, o adresteki Sayfa Ayarları kapanır. Tekrar çalışınca açık /otp/customer-panel kalmadığından atlanır.
DECLARE @panelId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Menus WHERE Url = N'/otp/customer-panel' AND IsBlocked = 0);
IF @panelId IS NOT NULL
BEGIN
    INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
    SELECT NEWID(), src.RoleId, @panelId, 0, @now, @now
    FROM (SELECT DISTINCT rm.RoleId
          FROM dbo.RoleMenus rm
          JOIN dbo.Menus old ON old.Id = rm.MenuId AND old.Url = N'/otp/settings'
          WHERE rm.IsBlocked = 0) src
    WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = @panelId);

    UPDATE dbo.Menus
    SET Url = N'/otp/customer-panel', IsBlocked = 1, UpdatedDate = @now
    WHERE Url = N'/otp/settings';

    UPDATE dbo.Menus
    SET Url = N'/otp/settings',
        Description = N'Müşteri sayfası, iade formu, SMS metinleri, e-ticaret siteleri ve SMS operatörü',
        ParentId = @titleId,
        UpdatedDate = @now
    WHERE Id = @panelId;
END

-- 2) Ayarlar'a taşınan ekranlar
UPDATE m
SET IsBlocked = 1, UpdatedDate = @now
FROM dbo.Menus m
JOIN @merged x ON x.Url = m.Url
WHERE m.IsBlocked = 0;

-- 3) Platform Tanımları: Ayar Tanımları'nın bugünkü grubu kullanılır, yoksa açılır
DECLARE @groupId UNIQUEIDENTIFIER =
    (SELECT TOP 1 g.Id
     FROM dbo.Menus m
     JOIN dbo.Menus g ON g.Id = m.ParentId
     WHERE m.Url = N'/otp/setting-definitions' AND g.Id <> @titleId AND ISNULL(g.IsTitle, 0) = 0 AND ISNULL(g.Url, N'') = N'');

IF @groupId IS NULL
BEGIN
    SET @groupId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@groupId, @titleId, N'Platform Tanımları', N'Bütün şirketlere ait tanımlar (yalnız Sistem Yöneticisi)', NULL, N'fa-solid fa-sliders', 0, NULL, 0, 0, @now, @now, 0);
END
ELSE
    UPDATE dbo.Menus
    SET Name = N'Platform Tanımları', Description = N'Bütün şirketlere ait tanımlar (yalnız Sistem Yöneticisi)',
        ParentId = @titleId, IsBlocked = 0, UpdatedDate = @now
    WHERE Id = @groupId AND (Name <> N'Platform Tanımları' OR ParentId <> @titleId OR IsBlocked = 1);

UPDATE m
SET ParentId = @groupId, OrderIndex = p.Seq, UpdatedDate = @now
FROM dbo.Menus m
JOIN @platform p ON p.Url = m.Url
WHERE ISNULL(m.ParentId, @titleId) <> @groupId OR m.OrderIndex <> p.Seq;

-- 4) Grubu ve sayfalarını yalnız Sistem Yöneticisi görür
DECLARE @platformMenus TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @platformMenus
SELECT @groupId
UNION
SELECT m.Id FROM dbo.Menus m JOIN @platform p ON p.Url = m.Url;

UPDATE rm
SET IsBlocked = CASE WHEN rm.RoleId = @adminRoleId THEN 0 ELSE 1 END, UpdatedDate = @now
FROM dbo.RoleMenus rm
JOIN @platformMenus p ON p.Id = rm.MenuId
WHERE rm.IsBlocked <> CASE WHEN rm.RoleId = @adminRoleId THEN 0 ELSE 1 END;

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), @adminRoleId, p.Id, 0, @now, @now
FROM @platformMenus p
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = @adminRoleId AND x.MenuId = p.Id);

-- 5) İçinde açık menü kalmayan gruplar
UPDATE g
SET IsBlocked = 1, UpdatedDate = @now
FROM dbo.Menus g
WHERE g.ParentId = @titleId AND ISNULL(g.Url, N'') = N'' AND g.IsBlocked = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.Menus c WHERE c.ParentId = g.Id AND c.IsBlocked = 0);

-- 6) Sıra
DECLARE @lastOrder INT =
    (SELECT ISNULL(MAX(OrderIndex), 0)
     FROM dbo.Menus
     WHERE ParentId = @titleId AND Id <> @groupId AND ISNULL(Url, N'') NOT IN (N'/otp/setup', N'/otp/settings', N'/otp/notifications'));

UPDATE m
SET OrderIndex = @lastOrder + s.Seq, UpdatedDate = @now
FROM dbo.Menus m
JOIN (SELECT Id, CASE Url WHEN N'/otp/setup' THEN 2 WHEN N'/otp/settings' THEN 3 WHEN N'/otp/notifications' THEN 4 ELSE 1 END AS Seq
      FROM dbo.Menus
      WHERE Id = @groupId OR Url IN (N'/otp/setup', N'/otp/settings', N'/otp/notifications')) s ON s.Id = m.Id
WHERE m.ParentId = @titleId AND m.OrderIndex <> @lastOrder + s.Seq;

COMMIT TRANSACTION;

-- Sonuç: uygulamanın açık menüleri ve gören roller
SELECT ISNULL(p.Name + N' > ', N'') + m.Name AS Menu, m.Url, m.OrderIndex,
       STUFF((SELECT N', ' + r.RoleDescription
              FROM dbo.RoleMenus rm JOIN dbo.Roles r ON r.Id = rm.RoleId
              WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0
              FOR XML PATH(N''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'') AS Roles
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId AND p.Id <> @titleId
WHERE (m.ParentId = @titleId OR p.ParentId = @titleId) AND m.IsBlocked = 0
ORDER BY ISNULL(p.OrderIndex, m.OrderIndex), CASE WHEN p.Id IS NULL THEN 0 ELSE 1 END, m.OrderIndex;

-- Kapatılan menülerden birini görüp Ayarlar'ı görmeyen roller
SELECT DISTINCT r.RoleDescription AS AyarlariGormeyenRol, m.Name AS GorduguEskiMenu
FROM dbo.RoleMenus rm
JOIN dbo.Menus m ON m.Id = rm.MenuId
JOIN @merged x ON x.Url = m.Url
JOIN dbo.Roles r ON r.Id = rm.RoleId
WHERE rm.IsBlocked = 0
  AND NOT EXISTS (SELECT 1
                  FROM dbo.RoleMenus s JOIN dbo.Menus sm ON sm.Id = s.MenuId
                  WHERE s.RoleId = rm.RoleId AND s.IsBlocked = 0 AND sm.Url = N'/otp/settings');
GO
