/*
    Kenar menü: "Sipariş Takip & İade" başlığı
      Sipariş Takip Ayarları grubunun sonuna
        - E-Ticaret Siteleri  /otp/ecommerce-sites  (uygulamada kullanılacak siteler)
        - SMS Operatörü       /otp/sms-operator     (müşteriye SMS gönderen operatör)
      Başlığın en sonuna
        - Kurulum Sihirbazı   /otp/setup

    Grup ve başlık /otp/settings menüsünden bulunur. Sayfaları /otp/settings'i gören roller görür (Sistem Yöneticisi,
    Şirket Yöneticisi).

    İdempotenttir; aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @groupId UNIQUEIDENTIFIER = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url = N'/otp/settings');
DECLARE @rootId UNIQUEIDENTIFIER = (SELECT ParentId FROM dbo.Menus WHERE Id = @groupId);

IF @groupId IS NULL OR @rootId IS NULL
    THROW 50001, N'/otp/settings menüsü ya da bağlı olduğu "Sipariş Takip & İade" başlığı bulunamadı.', 1;

BEGIN TRANSACTION;

DECLARE @menus TABLE (ParentId UNIQUEIDENTIFIER, Name NVARCHAR(100), Description NVARCHAR(300), Url NVARCHAR(200), Icon NVARCHAR(100), Seq INT);
INSERT INTO @menus VALUES
    (@groupId, N'E-Ticaret Siteleri', N'Sipariş Takip & İade''de kullanılacak e-ticaret siteleri', N'/otp/ecommerce-sites', N'fa-solid fa-store', 1),
    (@groupId, N'SMS Operatörü', N'Müşteriye SMS gönderecek operatör', N'/otp/sms-operator', N'fa-solid fa-comment-sms', 2),
    (@rootId, N'Kurulum Sihirbazı', N'Sipariş Takip & İade kurulumu: e-ticaret siteleri, SMS operatörü', N'/otp/setup', N'fa-solid fa-wand-magic-sparkles', 1);

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), n.ParentId, n.Name, n.Description, n.Url, n.Icon,
       ISNULL((SELECT MAX(s.OrderIndex) FROM dbo.Menus s WHERE s.ParentId = n.ParentId), 0) + n.Seq,
       NULL, 0, 0, @now, @now, 0
FROM @menus n
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = n.Url);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus settings ON settings.Id = rm.MenuId AND settings.Url = N'/otp/settings'
      WHERE rm.IsBlocked = 0) src
CROSS JOIN dbo.Menus m
WHERE m.Url IN (SELECT Url FROM @menus)
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
