/*
    Bilgi Kaynağı Tipleri yan menüde tek kayıt olur: "Yönetim" başlığının sonuna /admin/knowledge-types eklenir,
    uygulamaların ayrı menüleri rol eşleşmeleriyle birlikte silinir:
      - AI Sohbet              /ai-chat/knowledge-types
      - Soru & Cevap Merkezi   /marketplace-questions/knowledge-types
      - E-Ticaret AI Asistanı  /storefront/knowledge-types
    Tipler zaten tek tablodadır (dbo.KnowledgeBaseTypes), veri taşınmaz. Eski adresler client'ta yeni sayfaya yönlenir.

    Başlık /system/apps menüsünden bulunur. Sayfayı yalnız Sistem Yöneticisi görür (API'de de ekleme, değiştirme ve silme
    yalnız bu role açıktır: KnowledgeBaseTypesController).

    YALNIZ API ve client bu sayfayla canlıya yayınlandıktan SONRA çalıştırılır (önce çalıştırılırsa canlıdaki eski client'ta
    tipler ekranı açılmaz).

    İdempotenttir; aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez, ikinci çalıştırmada silecek kayıt bulamaz.
    Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @url NVARCHAR(200) = N'/admin/knowledge-types';
DECLARE @parentId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/system/apps');
DECLARE @roleId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Roles WHERE RoleDescription = N'Sistem Yöneticisi');

IF @parentId IS NULL OR @roleId IS NULL
    THROW 50001, N'/system/apps menüsünün başlığı ya da "Sistem Yöneticisi" rolü bulunamadı.', 1;

DECLARE @old TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @old (Id)
SELECT Id FROM dbo.Menus
WHERE Url IN (N'/ai-chat/knowledge-types', N'/marketplace-questions/knowledge-types', N'/storefront/knowledge-types');

IF EXISTS (SELECT 1 FROM dbo.Menus WHERE ParentId IN (SELECT Id FROM @old))
    THROW 50002, N'Kaldırılacak Bilgi Kaynağı Tipleri menülerinden birinin altında başka menü var; önce taşınmalı.', 1;

BEGIN TRANSACTION;

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @parentId, N'Bilgi Kaynağı Tipleri', N'AI uygulamalarının Bilgi Bankası kayıtlarının tipleri; bütün şirketler için ortak',
       @url, N'fa-solid fa-tags',
       ISNULL((SELECT MAX(s.OrderIndex) FROM dbo.Menus s WHERE s.ParentId = @parentId), 0) + 1,
       NULL, 0, 0, @now, @now, 0
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = @url);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), @roleId, m.Id, 0, @now, @now
FROM dbo.Menus m
WHERE m.Url = @url
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = @roleId AND x.MenuId = m.Id);

DELETE FROM dbo.RoleMenus WHERE MenuId IN (SELECT Id FROM @old);
DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @old);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url LIKE N'%/knowledge-types' OR m.Url = N'/system/apps'
ORDER BY p.Name, m.OrderIndex;
GO
