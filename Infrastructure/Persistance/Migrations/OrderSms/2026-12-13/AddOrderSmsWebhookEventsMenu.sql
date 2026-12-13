/*
    Kenar menü: "E-Ticaret SMS" başlığının altına, Gönderim Kayıtları'ndan hemen sonra
      - Site Bildirimleri     /order-sms/webhook-events  (siteden gelen webhook istekleri ve SMS sonuçları)

    Gönderim Kayıtları'nı gören roller bu sayfayı da görür. Sonraki menüler (Raporlar, Kurulum Sihirbazı, Bildirim
    Ayarları) bir sıra aşağı kayar; kendi aralarındaki sıra değişmez.

    Önkoşul: OrderSms/2026-12-12/AddOrderSmsMenus.sql. İdempotenttir; tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @messagesId UNIQUEIDENTIFIER, @titleId UNIQUEIDENTIFIER, @messagesOrder INT;

SELECT TOP 1 @messagesId = Id, @titleId = ParentId, @messagesOrder = OrderIndex
FROM dbo.Menus
WHERE Url = N'/order-sms/messages';

IF @messagesId IS NULL
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR(N'Gönderim Kayıtları menüsü (/order-sms/messages) bulunamadı; önce AddOrderSmsMenus.sql çalıştırılmalı.', 16, 1);
    RETURN;
END

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/order-sms/webhook-events')
BEGIN
    UPDATE dbo.Menus
    SET OrderIndex = OrderIndex + 1, UpdatedDate = @now
    WHERE ParentId = @titleId AND OrderIndex > @messagesOrder;

    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Site Bildirimleri', N'E-ticaret sitesinden gelen sipariş bildirimleri (webhook) ve sonuçları',
            N'/order-sms/webhook-events', N'fa-solid fa-satellite-dish', @messagesOrder + 1, NULL, 0, 0, @now, @now, 0);
END

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), rm.RoleId, m.Id, 0, @now, @now
FROM dbo.Menus m
CROSS JOIN (SELECT DISTINCT RoleId FROM dbo.RoleMenus WHERE MenuId = @messagesId AND IsBlocked = 0) rm
WHERE m.Url = N'/order-sms/webhook-events'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = rm.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
