/*
    AddAppsMenu.sql'in 2. adımı: YALNIZ client /apps ile canlıya yayınlandıktan SONRA çalıştırılır.
    (Önce çalıştırılırsa canlıdaki eski client girişten sonra /modules'te /error/403 açar.)

      - Eski /modules kaydının adı "Uygulamalar", adresi /apps olur; Id'si ve rol eşleşmeleri korunur.
      - AddAppsMenu.sql'in eklediği gizli /apps geçiş kaydı ve rol eşleşmeleri silinir.

    İdempotenttir; tekrar çalıştırılabilir (/modules kaydı kalmadıysa bir şey değişmez).
    BgzHub'da 12.12.2026'da çalıştırıldı.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @modulesId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Url IN (N'/modules', N'modules') ORDER BY CreatedDate);

IF @modulesId IS NOT NULL
BEGIN
    DECLARE @bridge TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
    INSERT INTO @bridge (Id)
    SELECT Id FROM dbo.Menus WHERE Url IN (N'/apps', N'apps') AND IsInvisible = 1;

    DELETE FROM dbo.RoleMenus WHERE MenuId IN (SELECT Id FROM @bridge);
    DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @bridge);

    IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/apps', N'apps'))
        UPDATE dbo.Menus
        SET Url = N'/apps',
            Name = N'Uygulamalar',
            UpdatedDate = @now
        WHERE Id = @modulesId;
END

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.IsBlocked, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
WHERE m.Url IN (N'/modules', N'modules', N'/apps', N'apps')
ORDER BY m.Url;
GO
