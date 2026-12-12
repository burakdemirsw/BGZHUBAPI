/*
    Kenar menü: "Yönetim" başlığının sonuna
      - Veritabanı Şeması  /system/db-schema  (tablolar, kolonlar ve ilişkiler; yalnız okur)

    Başlık /system/apps menüsünden bulunur. Sayfayı yalnız Sistem Yöneticisi görür (API de yalnız bu role açıktır:
    DatabaseSchemaController).

    İdempotenttir; aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/system/db-schema';
DECLARE @parentId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/system/apps');
DECLARE @roleId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Roles WHERE RoleDescription = N'Sistem Yöneticisi');

IF @parentId IS NULL OR @roleId IS NULL
    THROW 50001, N'/system/apps menüsünün başlığı ya da "Sistem Yöneticisi" rolü bulunamadı.', 1;

BEGIN TRANSACTION;

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @parentId, N'Veritabanı Şeması', N'Uygulamaların tabloları, kolonları ve aralarındaki ilişkiler', @url, N'fa-solid fa-diagram-project',
       ISNULL((SELECT MAX(s.OrderIndex) FROM dbo.Menus s WHERE s.ParentId = @parentId), 0) + 1,
       NULL, 0, 0, @now, @now, 0
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = @url);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), @roleId, m.Id, 0, @now, @now
FROM dbo.Menus m
WHERE m.Url = @url
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = @roleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
