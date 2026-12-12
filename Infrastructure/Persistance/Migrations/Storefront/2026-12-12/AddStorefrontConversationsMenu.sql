/*
    Kenar menü: "E-Ticaret AI Asistanı" başlığının en üstüne
      - Sohbetler  /storefront/conversations  (sitedeki sohbetleri canlı izleme, temsilci olarak cevaplama)

    Grup, /storefront/settings menüsünün bağlı olduğu kayıttan bulunur; menü grubun en üstüne konur (diğerlerinin en
    küçük sırasından küçük). Sayfayı /storefront/settings'i gören roller görür (Sistem Yöneticisi, Şirket Yöneticisi,
    E-Ticaret AI Asistanı).

    Önkoşul: AddStorefrontMenus.sql. İdempotenttir; tekrar çalıştırılabilir (aynı url ya da aynı rol-menü eşleşmesi
    tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/settings' AND ParentId IS NOT NULL);

IF @parentId IS NULL
    THROW 50001, N'"E-Ticaret AI Asistanı Ayarlar" menüsü (/storefront/settings) ya da bağlı olduğu grup bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/storefront/conversations')
BEGIN
    DECLARE @orderIndex INT = ISNULL((SELECT MIN(OrderIndex) FROM dbo.Menus WHERE ParentId = @parentId), 1) - 1;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Sohbetler', N'Sitedeki sohbetleri canlı izleyin, gerektiğinde temsilci olarak cevaplayın',
            N'/storefront/conversations', N'fa-solid fa-comments', @orderIndex, NULL, 0, 0, @now, @now, 0);
END

-- Ayarlar'ı gören roller
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus settings ON settings.Id = rm.MenuId AND settings.Url = N'/storefront/settings') src
CROSS JOIN dbo.Menus m
WHERE m.Url = N'/storefront/conversations'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
