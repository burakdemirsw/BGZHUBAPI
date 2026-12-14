/*
    Kenar menü, "Sipariş Takip & İade": "Müşteri Paneli" ekranı (/otp/customer-panel) uygulamanın bütün ayarlarını
    taşıdığından menüdeki adı "Ayarlar" olur ve sona iner: ..., Kurulum Sihirbazı, Ayarlar, Bildirim Ayarları.
    Adres ve rol eşleşmeleri değişmez.

    İdempotenttir: ad ve sıra zaten doğruysa dokunulmaz. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER, @lastOrder INT;
SELECT TOP 1 @parentId = ParentId FROM dbo.Menus WHERE Url = N'/otp/customer-panel';

IF @parentId IS NULL
    THROW 50001, N'/otp/customer-panel menüsü ya da bağlı olduğu "Sipariş Takip & İade" başlığı bulunamadı.', 1;

BEGIN TRANSACTION;

UPDATE dbo.Menus
SET Name = N'Ayarlar',
    Description = N'Sipariş takip ve iade ayarları: müşteri sayfası, iade kuralları, sipariş durumu, SMS',
    Icon = N'fa-solid fa-gear',
    UpdatedDate = @now
WHERE Url = N'/otp/customer-panel' AND Name <> N'Ayarlar';

SELECT @lastOrder = ISNULL(MAX(OrderIndex), 0)
FROM dbo.Menus
WHERE ParentId = @parentId
  AND ISNULL(Url, N'') NOT IN (N'/otp/setup', N'/otp/customer-panel', N'/otp/notifications');

UPDATE m
SET OrderIndex = @lastOrder + s.Seq, UpdatedDate = @now
FROM dbo.Menus m
JOIN (VALUES (N'/otp/setup', 1), (N'/otp/customer-panel', 2), (N'/otp/notifications', 3)) s (Url, Seq) ON s.Url = m.Url
WHERE m.ParentId = @parentId AND m.OrderIndex <> @lastOrder + s.Seq;

COMMIT TRANSACTION;
GO
