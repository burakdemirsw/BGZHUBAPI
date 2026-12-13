/*
    Satışa çıkan uygulama lisansları. AddAppLicences.sql ve yeni API / client yayınından SONRA çalıştırılır (eski API kredisi 0
    olan lisansı sınırsız sayar).

    - Beş uygulamanın lisansı ve "Hepsi Birlikte" eklenir. Yıllık fiyat = 10 aylık (2 ay hediye).
    - Her AI uygulaması aylık 20 hediye krediyle gelir (2 USD, 1 USD = 10 kredi); kalan kullanım yüklenen krediden düşer.
    - Eski paketler satıştan kalkar (pasif olur), silinmez: süren abonelikler bitene kadar çalışır.
    - Deneme paketi "Deneme" adını alır, süresi ve uygulamaları değişmez.
    - Menüdeki "Planlar" adı "Lisanslar" olur.

    Panelden değiştirilen fiyat tekrar çalıştırılınca ezilmez (var olan satıra dokunulmaz). İdempotenttir. sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @licences TABLE (Id UNIQUEIDENTIFIER, Name NVARCHAR(100), Description NVARCHAR(500), Monthly DECIMAL(18, 2), CreditUsd DECIMAL(18, 8), SortOrder INT, AppCodes NVARCHAR(200));
INSERT INTO @licences (Id, Name, Description, Monthly, CreditUsd, SortOrder, AppCodes) VALUES
('A1C0DE01-0B67-4E0A-9C11-2E6D0F5B7A01', N'E-Ticaret SMS', N'Sipariş durumu değişince müşterinize kendi SMS hesabınızdan bilgi gider.', 39, 0, 10, N'ORDER_SMS'),
('A1C0DE02-0B67-4E0A-9C11-2E6D0F5B7A02', N'Sipariş Takip & İade', N'Müşteriniz siparişini takip eder, iadesini sizi aramadan başlatır.', 49, 0, 20, N'ORDER_TRACKING'),
('A1C0DE03-0B67-4E0A-9C11-2E6D0F5B7A03', N'Soru & Cevap Merkezi', N'Pazaryeri sorularını tek ekrandan cevaplayın; isterseniz yapay zekâ cevaplasın.', 59, 2, 30, N'MARKETPLACE_QUESTIONS'),
('A1C0DE04-0B67-4E0A-9C11-2E6D0F5B7A04', N'E-Ticaret AI Asistanı', N'Sitenizdeki sohbet penceresi ürün önerir, soruları cevaplar, sipariş alır.', 79, 2, 40, N'STOREFRONT_ASSISTANT'),
('A1C0DE05-0B67-4E0A-9C11-2E6D0F5B7A05', N'AI Sohbet', N'Satış, stok ve siparişlerinizi yapay zekâya sorun; raporunuz hazır gelsin.', 79, 2, 50, N'AI_CHAT'),
('A1C0DE06-0B67-4E0A-9C11-2E6D0F5B7A06', N'Hepsi Birlikte', N'Bütün uygulamalar tek lisansta, ayrı ayrı almaktan daha uygun.', 249, 6, 60, N'ORDER_SMS,ORDER_TRACKING,MARKETPLACE_QUESTIONS,STOREFRONT_ASSISTANT,AI_CHAT');

INSERT INTO dbo.Plans (Id, Name, Description, PriceMonthly, PriceYearly, CurrencyCode, MaxMessageCount, MonthlyAiCreditUsd, IsAiCreditUnlimited,
                       MaxConnectedWebsites, MaxUserCount, MaxConnectedSocialMediaAccountCount, SortOrder, IsActive, CreatedDate, UpdatedDate,
                       IsTrial, TrialDays, IsCustomPrice)
SELECT l.Id, l.Name, l.Description, l.Monthly, l.Monthly * 10, N'USD', 0, l.CreditUsd, 0, 0, 0, 0, l.SortOrder, 1, @now, @now, 0, 0, 0
FROM @licences l
WHERE NOT EXISTS (SELECT 1 FROM dbo.Plans p WHERE p.Id = l.Id);

INSERT INTO dbo.PlanApps (Id, PlanId, AppCode, CreatedDate, UpdatedDate)
SELECT NEWID(), l.Id, code.value, @now, @now
FROM @licences l
CROSS APPLY STRING_SPLIT(l.AppCodes, N',') code
WHERE NOT EXISTS (SELECT 1 FROM dbo.PlanApps a WHERE a.PlanId = l.Id);

UPDATE dbo.Plans SET IsActive = 0, UpdatedDate = @now
WHERE IsActive = 1 AND Name IN (N'Başlangıç Planı', N'Profesyonel Plan', N'Kurumsal Plan', N'Sınırsız Plan');

UPDATE dbo.Plans SET Name = N'Deneme', Description = N'Bütün uygulamaları deneme süresince ücretsiz kullanın.', UpdatedDate = @now
WHERE IsTrial = 1 AND Name = N'Giriş Planı';

UPDATE dbo.Menus SET Name = N'Lisanslar' WHERE Url = N'/admin/plans' AND Name = N'Planlar';

COMMIT TRANSACTION;
