/*
    Tekil "Sosyal Medya AI Asistanı" lisansı (SOCIAL_ASSISTANT, LIS-SOSYAL): aylık 50 USD, yıllık 600 USD (Web Sitesi AI
    Asistanı ile aynı; kullanıcı seçimi, 2026-12-19). Lisansla AI kredisi gelmez (kredi ayrı satılır), kullanıcı ve hesap
    sınırı yok. Listede Web Sitesi AI Asistanı'nın (40) ardında, AI Sohbet'in (50) önündedir.

    Eklendiği anda satıştadır (kullanıcı kararı, 2026-12-19; önce pasif eklendi, aynı gün aktif yapıldı): Abonelik ve Kredi
    ekranında ve ana sayfadaki Fiyatlar'da görünür (ana sayfa 5 dk önbellekli). Meta uygulaması o gün hâlâ Geliştirme
    modundaydı; satıştan çekmek için Lisanslar ekranından (/admin/plans) Pasif yapılır.
    "Hepsi Birlikte" ve deneme lisansına uygulamayı AddSocialAssistantMenus.sql zaten ekledi.

    Panelden değiştirilen fiyat ya da durum tekrar çalıştırılınca ezilmez; uygulamayı tek başına satan lisans varsa yenisi
    açılmaz. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; -- UQ_Plans_Code filtreli indeks (sqlcmd'de varsayılan kapalı)
SET ANSI_NULLS ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @appCode NVARCHAR(50) = N'SOCIAL_ASSISTANT';
DECLARE @planId UNIQUEIDENTIFIER = 'A1C0DE09-0B67-4E0A-9C11-2E6D0F5B7A09';
DECLARE @monthly DECIMAL(18, 2) = 50;

IF NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Id = @planId OR Code = N'LIS-SOSYAL')
   AND NOT EXISTS (SELECT 1 FROM dbo.PlanApps a
                   WHERE a.AppCode = @appCode
                     AND NOT EXISTS (SELECT 1 FROM dbo.PlanApps o WHERE o.PlanId = a.PlanId AND o.AppCode <> @appCode))
BEGIN
    INSERT INTO dbo.Plans (Id, Name, Description, PriceMonthly, PriceYearly, CurrencyCode, MaxMessageCount,
                           MaxConnectedWebsites, MaxUserCount, MaxConnectedSocialMediaAccountCount, SortOrder, IsActive,
                           CreatedDate, UpdatedDate, IsTrial, TrialDays, IsCustomPrice, MonthlyAiCreditUsd,
                           IsAiCreditUnlimited, Code)
    VALUES (@planId, N'Sosyal Medya AI Asistanı',
            N'Instagram mesajlarınızı yapay zekâ cevaplar: ürün önerir, soruları yanıtlar, gerektiğinde yazışmayı size bırakır.',
            @monthly, @monthly * 12, N'USD', 0, 0, 0, 0, 45, 1, @now, @now, 0, 0, 0, 0, 0, N'LIS-SOSYAL');
END;

IF EXISTS (SELECT 1 FROM dbo.Plans WHERE Id = @planId)
   AND NOT EXISTS (SELECT 1 FROM dbo.PlanApps WHERE PlanId = @planId AND AppCode = @appCode)
    INSERT INTO dbo.PlanApps (Id, PlanId, AppCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @planId, @appCode, @now, @now);

COMMIT TRANSACTION;
GO

SELECT Code, Name, PriceMonthly, PriceYearly, SortOrder, IsActive,
       (SELECT STRING_AGG(AppCode, N',') FROM dbo.PlanApps WHERE PlanId = p.Id) AS Uygulamalar
FROM dbo.Plans p
WHERE EXISTS (SELECT 1 FROM dbo.PlanApps a WHERE a.PlanId = p.Id AND a.AppCode = N'SOCIAL_ASSISTANT')
ORDER BY SortOrder;
GO
