-- =====================================================================================
-- Takım ekranlarının menü kayıtlarını kaldırır.
-- Ekranlar client'tan, uçlar API'den kaldırıldı; menüleri kalırsa yan menüde boş sayfaya giden
-- bağlantı olarak görünürler.
--
-- Kayıtlar Id ile değil adresle bulunur; her veritabanında çalışır. Tekrar çalıştırıldığında
-- silecek kayıt bulamaz, hata vermez.
-- Alt menüleri yalnız takım menülerinden oluşan, kendi adresi olmayan üst grup ("Takımlar") da silinir.
-- =====================================================================================

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

DECLARE @TeamMenus TABLE (Id uniqueidentifier PRIMARY KEY, ParentId uniqueidentifier NULL);

INSERT INTO @TeamMenus (Id, ParentId)
SELECT Id, ParentId
FROM dbo.Menus
WHERE Url IN (
    N'admin/teams',             N'/admin/teams',
    N'admin/team-settings',     N'/admin/team-settings',
    N'admin/team-invitations',  N'/admin/team-invitations',
    N'admin/team-users',        N'/admin/team-users'
);

DECLARE @EmptyParents TABLE (Id uniqueidentifier PRIMARY KEY);

INSERT INTO @EmptyParents (Id)
SELECT p.Id
FROM dbo.Menus p
WHERE p.Id IN (SELECT ParentId FROM @TeamMenus WHERE ParentId IS NOT NULL)
  AND NULLIF(LTRIM(RTRIM(p.Url)), N'') IS NULL
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Menus c
      WHERE c.ParentId = p.Id
        AND c.Id NOT IN (SELECT Id FROM @TeamMenus)
  );

DELETE FROM dbo.RoleMenus
WHERE MenuId IN (SELECT Id FROM @TeamMenus UNION SELECT Id FROM @EmptyParents);
PRINT CONCAT(N'RoleMenus silinen: ', @@ROWCOUNT);

DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @TeamMenus);
PRINT CONCAT(N'Menus (takım menüleri) silinen: ', @@ROWCOUNT);

DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @EmptyParents);
PRINT CONCAT(N'Menus (boş kalan üst grup) silinen: ', @@ROWCOUNT);

COMMIT TRANSACTION;
GO
