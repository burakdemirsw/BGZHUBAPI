/*
    Yeni menüler:
      /ai-usage               AI Kullanımı : "AI Asistan" başlığının en üstünde. Şirket Yöneticisi kendi şirketini, Sistem
                                             Yöneticisi bütün şirketleri görür (yetkiyi API verir).
      /storefront/customers   Müşteriler   : E-Ticaret AI Asistanı'nda Sohbetler'in altında
      /storefront/products    Ürünler      : E-Ticaret AI Asistanı'nda Müşteriler'in altında
                                             (ikisinin rolleri Sohbetler menüsünden kopyalanır)
      /admin/site-references  Referanslar  : Yönetim > Sistem Ayarları; yalnız Sistem Yöneticisi

    İdempotenttir: aynı url / aynı rol-menü eşleşmesi tekrar eklenmez, var olan menülerin sırası yalnız yeni menüye yer
    açmak için kayar. Sonra MoveSetupMenusLast.sql çalıştırılır.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

DECLARE @aiGroupId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE ParentId IS NULL AND IsTitle = 1 AND Name = N'AI Asistan');
DECLARE @storefrontGroupId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/storefront/conversations' AND ParentId IS NOT NULL);
DECLARE @settingsGroupId UNIQUEIDENTIFIER =
    (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/admin/mail-settings' AND ParentId IS NOT NULL);

IF @aiGroupId IS NULL OR @storefrontGroupId IS NULL OR @settingsGroupId IS NULL
    THROW 50001, N'Menülerin ekleneceği grup bulunamadı.', 1;

-- AfterUrl: bu menünün hemen altına (NULL: grubun en üstüne; '': grubun sonuna).
DECLARE @items TABLE (
    SortNo INT NOT NULL,
    Url NVARCHAR(200) NOT NULL,
    ParentId UNIQUEIDENTIFIER NOT NULL,
    AfterUrl NVARCHAR(200) NULL,
    Name NVARCHAR(100) NOT NULL,
    Icon NVARCHAR(100) NOT NULL,
    Description NVARCHAR(500) NOT NULL);

INSERT INTO @items (SortNo, Url, ParentId, AfterUrl, Name, Icon, Description) VALUES
    (1, N'/ai-usage', @aiGroupId, NULL, N'AI Kullanımı', N'fa-solid fa-chart-pie',
        N'Uygulamaların ne kadar yapay zekâ kullandığı: istek ve token sayısı, günlük seyir, uygulamalara dağılım'),
    (2, N'/storefront/customers', @storefrontGroupId, N'/storefront/conversations', N'Müşteriler', N'fa-solid fa-user-group',
        N'Sohbette sipariş bilgisi giren müşteriler, adresleri, siparişleri ve sohbetleri'),
    (3, N'/storefront/products', @storefrontGroupId, N'/storefront/customers', N'Ürünler', N'fa-solid fa-tag',
        N'Asistanın sitenizden taradığı ürünler, stok durumu ve son tarama'),
    (4, N'/admin/site-references', @settingsGroupId, N'', N'Referanslar', N'fa-solid fa-circle',
        N'Ana sayfada logosuyla gösterilen referans firmalar: sıra, site adresi, logo');

DECLARE @sortNo INT = 1;
WHILE @sortNo <= 4
BEGIN
    DECLARE @url NVARCHAR(200), @parentId UNIQUEIDENTIFIER, @afterUrl NVARCHAR(200), @orderIndex INT;
    SELECT @url = Url, @parentId = ParentId, @afterUrl = AfterUrl FROM @items WHERE SortNo = @sortNo;

    IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
    BEGIN
        SET @orderIndex = CASE
            WHEN @afterUrl IS NULL
                THEN ISNULL((SELECT MIN(OrderIndex) FROM dbo.Menus WHERE ParentId = @parentId), 1)
            WHEN @afterUrl = N''
                THEN ISNULL((SELECT MAX(OrderIndex) FROM dbo.Menus WHERE ParentId = @parentId), 0) + 1
            ELSE (SELECT TOP 1 OrderIndex FROM dbo.Menus WHERE Url = @afterUrl AND ParentId = @parentId) + 1
        END;

        UPDATE dbo.Menus
        SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
        WHERE ParentId = @parentId AND OrderIndex >= @orderIndex;

        INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
        SELECT NEWID(), ParentId, Name, Description, Url, Icon, @orderIndex, NULL, 0, 0, @now, @now, 0
        FROM @items
        WHERE SortNo = @sortNo;
    END;

    SET @sortNo += 1;
END;

-- Asistanın menüleri: Sohbetler'i gören roller.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
JOIN dbo.Menus ref ON ref.Url = N'/storefront/conversations'
JOIN dbo.RoleMenus src ON src.MenuId = ref.Id AND src.IsBlocked = 0
WHERE m.Url IN (N'/storefront/customers', N'/storefront/products')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id)
GROUP BY src.RoleId, m.Id;

-- AI Kullanımı: Şirket Yöneticisi ve Sistem Yöneticisi. Referanslar: yalnız Sistem Yöneticisi.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
JOIN dbo.Menus m
    ON (m.Url = N'/ai-usage' AND r.RoleDescription IN (N'Şirket Yöneticisi', N'Sistem Yöneticisi'))
    OR (m.Url = N'/admin/site-references' AND r.RoleDescription = N'Sistem Yöneticisi')
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
