/*
    Kenar menü: "Nebim" kendi başlığı olur ve Nebim ekranları onun altında toplanır.
      - "AI Asistan" altındaki Nebim grubu başlığa çevrilir; alt menüleri (Nebim Sorguları, gizli duran Nebim Şema ve
        sonradan eklenenler) kayıt ve rolleriyle birlikte gelir.
      - Özel Sorgular (/ai-chat/custom-queries) ve varsa Özel Raporlar (/ai-chat/saved-reports) AI Sohbet başlığından
        buraya taşınır. Özel Raporlar'ın kaydını AddAiReportsMenu.sql ekler; o da doğrudan bu başlığın altına yazar.
    Adresler ve sayfaların rolleri değişmez. Başlık, altında görünür menüsü olan rollere atanır.
    Başlık sırası: uygulamaların altında, Eklentiler'in (25) üstünde; diğer başlıkların sırasına dokunulmaz.

    Grup, /admin/nebim-queries menüsünün bağlı olduğu kayıttan bulunur. İdempotenttir; başlık zaten kuruluysa sırası ve
    alt menülerin sırası değiştirilmez.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @nebimId UNIQUEIDENTIFIER =
    (SELECT TOP 1 p.Id
     FROM dbo.Menus m
     JOIN dbo.Menus p ON p.Id = m.ParentId
     WHERE m.Url = N'/admin/nebim-queries' AND p.Name = N'Nebim');

IF @nebimId IS NULL
    THROW 50001, N'"Nebim" menü grubu (/admin/nebim-queries menüsünün bağlı olduğu kayıt) bulunamadı.', 1;

-- Grup → başlık
UPDATE dbo.Menus
SET ParentId = NULL, IsTitle = 1, OrderIndex = 20, UpdatedDate = @now
WHERE Id = @nebimId AND (ParentId IS NOT NULL OR IsTitle = 0);

-- AI Sohbet'ten taşınan ekranlar ve sıra (yalnız taşınırken)
IF EXISTS (SELECT 1 FROM dbo.Menus
           WHERE Url IN (N'/ai-chat/saved-reports', N'/ai-chat/custom-queries')
             AND (ParentId IS NULL OR ParentId <> @nebimId))
BEGIN
    UPDATE m
    SET ParentId = @nebimId, OrderIndex = d.OrderIndex, UpdatedDate = @now
    FROM dbo.Menus m
    JOIN (VALUES (N'/ai-chat/saved-reports',  1),
                 (N'/ai-chat/custom-queries', 2),
                 (N'/admin/nebim-queries',    3),
                 (N'/admin/nebim-schema',     4)) d (Url, OrderIndex) ON d.Url = m.Url;
END

-- Üçüncü düzeydeki nokta simgesi yerine başlık altındaki diğer menüler gibi kendi simgesi
UPDATE m
SET Icon = d.Icon, UpdatedDate = @now
FROM dbo.Menus m
JOIN (VALUES (N'/admin/nebim-queries', N'fa-solid fa-code'),
             (N'/admin/nebim-schema',  N'fa-solid fa-diagram-project')) d (Url, Icon) ON d.Url = m.Url
WHERE m.ParentId = @nebimId AND m.Icon = N'fa-solid fa-circle';

-- Başlık, altındaki menülerden birini gören her role
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, @nebimId, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus m ON m.Id = rm.MenuId
      WHERE m.ParentId = @nebimId AND m.IsBlocked = 0 AND m.IsInvisible = 0 AND rm.IsBlocked = 0) src
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = @nebimId);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.Icon, m.OrderIndex, m.IsTitle, m.IsInvisible, p.Name AS ParentName,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Name = N'Nebim' OR p.Name = N'Nebim'
ORDER BY m.IsTitle DESC, m.OrderIndex;
GO
