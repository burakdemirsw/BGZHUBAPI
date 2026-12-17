/*
    Kenar menü, en üst düzey: "Uygulamalar"ın (/apps) hemen altına "Genel Bakış" (/overview) eklenir. Sayfa kullanıcının
    açabildiği uygulamaların seçilen dönemdeki özetini, lisansını ve kalan AI kredisini gösterir (client: views/overview).

    Sıra: Uygulamalar'dan sonraki üst düzey menüler bir aşağı kayar (aralarındaki sıra değişmez); yalnız menü ilk kez
    eklenirken yapılır.
    Roller: Uygulamalar'ı görebilen bütün roller (Şirket Yöneticisi dahil). Kutular yine kullanıcının rapor menülerine göre
    süzülür; verinin yetkisini her uygulamanın rapor ucu verir.

    YALNIZ client /overview sayfasıyla canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menü açılmayan sayfaya gider.
    İdempotenttir (aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @appsId UNIQUEIDENTIFIER;
DECLARE @appsOrder INT;

SELECT TOP 1 @appsId = Id, @appsOrder = OrderIndex
FROM dbo.Menus
WHERE Url IN (N'/apps', N'apps') AND ParentId IS NULL AND IsBlocked = 0;

IF @appsId IS NULL
    THROW 50000, N'Uygulamalar menüsü (/apps) bulunamadı; Genel Bakış eklenmedi.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/overview', N'overview'))
BEGIN
    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId IS NULL AND OrderIndex > @appsOrder;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), NULL, N'Genel Bakış', N'Uygulamalarınızın seçilen dönemdeki özeti: sayılar, günlük seyir, lisans ve AI kredisi',
            N'/overview', N'fa-solid fa-gauge-high', @appsOrder + 1, NULL, 0, 0, @now, @now, 0);
END;

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.RoleId, overview.Id, 0, @now, @now
FROM dbo.Menus overview
CROSS JOIN (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    WHERE rm.MenuId = @appsId AND rm.IsBlocked = 0
) r
WHERE overview.Url IN (N'/overview', N'overview')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.RoleId AND x.MenuId = overview.Id);

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
WHERE m.ParentId IS NULL AND m.IsBlocked = 0 AND m.OrderIndex <= 3
ORDER BY m.OrderIndex;
GO
