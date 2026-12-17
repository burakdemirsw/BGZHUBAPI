/*
    Kenar menü → Yönetim altına "Şirket Raporları" (/admin/company-reports) eklenir: uygulamaların şirket şirket kullanımı
    (client: views/admin/company-reports, API: CompanyReportsController).

    Rol: yalnız Sistem Yöneticisi. Uygulamaların ayrıntılı raporlarındaki şirket seçimi de bu menüyü görene açılır; başka
    şirketin raporunu okuma yetkisini yine API verir.

    YALNIZ client /admin/company-reports sayfasıyla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan
    sayfaya gider. İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/admin/company-reports';
DECLARE @parentId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = N'Yönetim' AND ParentId IS NULL AND IsBlocked = 0);
DECLARE @roleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Roles WHERE RoleDescription = N'Sistem Yöneticisi');

IF @parentId IS NULL
    THROW 50000, N'Yönetim menüsü bulunamadı; Şirket Raporları eklenmedi.', 1;
IF @roleId IS NULL
    THROW 50000, N'Sistem Yöneticisi rolü bulunamadı; Şirket Raporları eklenmedi.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = @url)
BEGIN
    -- Şirket'in (1) hemen altı boşsa oraya, değilse sona
    DECLARE @order INT = 2;
    IF EXISTS (SELECT 1 FROM dbo.Menus WHERE ParentId = @parentId AND OrderIndex = @order)
        SELECT @order = MAX(OrderIndex) + 1 FROM dbo.Menus WHERE ParentId = @parentId;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Şirket Raporları', N'Uygulamaların şirket şirket kullanımı: sayılar, lisans ve son hareket',
            @url, N'fa-solid fa-chart-column', @order, NULL, 0, 0, @now, @now, 0);
END;

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), @roleId, m.Id, 0, @now, @now
FROM dbo.Menus m
WHERE m.Url = @url
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = @roleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.OrderIndex, p.Name AS ParentName, r.RoleDescription
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
LEFT JOIN dbo.RoleMenus rm ON rm.MenuId = m.Id AND rm.IsBlocked = 0
LEFT JOIN dbo.Roles r ON r.Id = rm.RoleId
WHERE m.Url = N'/admin/company-reports';
GO
