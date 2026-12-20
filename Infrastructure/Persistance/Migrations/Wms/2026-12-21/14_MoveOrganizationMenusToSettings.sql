/*
    Kenar menü, RAFTAKİP (WMS) → Depo ve Kuruluş (kullanıcı isteği, 2026-12-21: "ofis, depo ve mağazalar da /wms/settings'e geçsin").

    - Depolar (/wms/warehouses), Ofisler (/wms/offices) ve Mağazalar (/wms/stores) RAFTAKİP Ayarları'nın "Depo ve Kuruluş"
      bölümlerine taşındı (/wms/settings?section=warehouses | offices | stores). Menü kayıtları SİLİNMEZ, gizlenir (IsInvisible = 1):
      bölümü kimin göreceği ve uçların yetkisi bu menülerden gelir (client SettingsSection.menuUrl, API MenuUrls). Rol eşleşmelerine
      dokunulmaz.
    - Raflar (/wms/shelves) menüde kalır; Depo ve Kuruluş grubu yalnız onu gösterir.

    YALNIZ client bu bölümlerle canlıya yayınlandıktan SONRA çalıştırılır; önce çalışırsa menüde gizlenen sayfaya ulaşılamaz.

    Yalnız ana veritabanında (BgzHub) çalışır. İdempotenttir (görünürlük her çalıştırmada aynı değere yazılır).
    Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

UPDATE dbo.Menus
SET IsInvisible = 1, UpdatedDate = @now
WHERE Url IN (N'/wms/warehouses', N'wms/warehouses',
              N'/wms/offices', N'wms/offices',
              N'/wms/stores', N'wms/stores')
  AND IsInvisible = 0;

COMMIT TRANSACTION;
GO

SELECT g.Name AS GroupName, m.Name, m.Url, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
JOIN dbo.Menus g ON g.Id = m.ParentId
WHERE g.Id = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/wms/shelves')
ORDER BY m.IsInvisible, m.OrderIndex;
GO
