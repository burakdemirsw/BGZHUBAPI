/*
    Pazaryeri soruları ve web sitesi sohbetleri tek ekranda: Sohbetler (/conversations).
      - Mesaj Merkezi (/inbox) menüsü Sohbetler (/conversations) olur; rolleri aynı kalır.
      - Sorular (/marketplace-questions) ve eski Sohbetler (/storefront/conversations) menüleri kenar menüden kalkar ama
        SİLİNMEZ: kullanıcının hangi kanalı göreceğine API bu iki menünün rol eşleşmesine bakarak karar verir
        (InboxAccessService); telefon bildirimlerinin yetkisi de onlardadır.

    API ile client yayınlandıktan SONRA çalıştırılır; eski client'ta /conversations adresi yoktur.
    İdempotenttir; tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @name NVARCHAR(100) = N'Sohbetler';
DECLARE @description NVARCHAR(250) = N'Web sitesi sohbetleri ve pazaryeri soruları tek ekranda: okuma, cevaplama, atama';
DECLARE @icon NVARCHAR(100) = N'fa-solid fa-comments';

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/marketplace-questions', N'/storefront/conversations'))
    THROW 50001, N'Sorular (/marketplace-questions) ve Sohbetler (/storefront/conversations) menüleri bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/conversations')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/inbox')
        UPDATE dbo.Menus
        SET Url = N'/conversations', Name = @name, Description = @description, Icon = @icon, IsInvisible = 0, UpdatedDate = @now
        WHERE Url = N'/inbox';
    ELSE
        INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
        SELECT NEWID(), NULL, @name, @description, N'/conversations', @icon, MIN(ISNULL(p.OrderIndex, m.OrderIndex)), NULL, 0, 0, @now, @now, 0
        FROM dbo.Menus m
        LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
        WHERE m.Url IN (N'/marketplace-questions', N'/storefront/conversations');
END;

-- Eski iki menüden birini gören her rol yeni ekranı görür.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, target.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus m ON m.Id = rm.MenuId
      WHERE rm.IsBlocked = 0 AND m.Url IN (N'/marketplace-questions', N'/storefront/conversations')) src
-- Üst düzeydeki satır; uygulama gruplarındaki Sohbetler satırlarının rolleri ConversationMenusInAppGroups.sql'dedir
CROSS JOIN (SELECT TOP 1 Id FROM dbo.Menus WHERE Url = N'/conversations' AND ParentId IS NULL) target
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = target.Id);

UPDATE dbo.Menus
SET IsInvisible = 1, UpdatedDate = @now
WHERE Url IN (N'/marketplace-questions', N'/storefront/conversations') AND IsInvisible = 0;

-- Servisler ekranındaki ad; iş kaydı ilk çalışmada açılır, adını sonradan kod değiştirmez.
UPDATE dbo.BackgroundJobs
SET Name = N'Sohbetler eşitlemesi',
    Description = N'Pazaryeri sorularını ve site sohbetlerini Sohbetler ekranının ortak listesinde toplar; anlık aktarımda kaçanları yakalar (takip: dbo.InboxSyncStates).',
    UpdatedDate = GETUTCDATE()
WHERE Code = N'INBOX_SYNC' AND Name = N'Mesaj Merkezi eşitlemesi';

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.Icon, m.OrderIndex, m.IsInvisible, p.Name AS ParentName,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url IN (N'/conversations', N'/marketplace-questions', N'/storefront/conversations', N'/inbox');
GO
