/*
    Uygulamanın adı "E-Ticaret AI Asistanı" yerine "Web Sitesi AI Asistanı" oldu: asistan artık e-ticaret dışındaki sitelerde
    (danışmanlık, yazılım, "Kendi Sitem") de çalışıyor. Kod (STOREFRONT_ASSISTANT), lisans kodu (LIS-AI-ASISTAN) ve adresler
    (/storefront/...) değişmez; yalnız ekranda görünen adlar değişir.

    İdempotenttir: yalnız eski adı taşıyan kayıt değişir, panelde verilmiş başka bir ada dokunulmaz.
    Yeni adı taşıyan API ve client yayınlandıktan sonra çalıştırılır. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @old NVARCHAR(100) = N'E-Ticaret AI Asistanı';
DECLARE @new NVARCHAR(100) = N'Web Sitesi AI Asistanı';

-- Yan menü başlığı
UPDATE dbo.Menus SET Name = @new, UpdatedDate = @now WHERE Name = @old;
UPDATE dbo.Menus
SET Description = N'Web sitenize eklenen, ziyaretçinin sorularını yanıtlayan, sipariş ve talep alan asistan', UpdatedDate = @now
WHERE Name = @new AND Description = N'E-ticaret sitesine eklenen, ürün sorularını yanıtlayıp sohbetten sipariş alan asistan';

-- Uygulama Tanımları, lisans, rol ve arka plan servisi
UPDATE dbo.Applications SET Name = @new, UpdatedDate = @now WHERE Name = @old;
UPDATE dbo.Applications SET Description = @new, UpdatedDate = @now WHERE Description = @old;
UPDATE dbo.Plans SET Name = @new, UpdatedDate = @now WHERE Name = @old;
UPDATE dbo.Roles SET RoleDescription = @new, UpdatedDate = @now WHERE RoleDescription = @old;
UPDATE dbo.BackgroundJobs SET Name = REPLACE(Name, @old, @new), UpdatedDate = @now WHERE Name LIKE @old + N'%';

-- E-Ticaret SMS: sitenin sipariş kaynakları
UPDATE dbo.OrderSmsProviderChannels
SET ChannelName = REPLACE(ChannelName, @old, @new), UpdatedDate = @now
WHERE ChannelName LIKE @old + N'%';

COMMIT TRANSACTION;
GO
