/*
    Tekil "Akıllı Uyarılar" lisansı (SMART_ALERTS): aylık 100 USD, yıllık 1.080 USD (12 ay eksi %10), AI kredisi yok,
    kullanıcı ve web sitesi sınırsız. Listede AI kullanmayan diğer uygulamaların (E-Ticaret SMS, Sipariş Takip & İade) ardındadır.

    Eklendiği anda satıştadır: Aboneliğim ekranında ve ana sayfadaki Fiyatlar panelinde görünür (ana sayfa 5 dk önbellekli).
    "Hepsi Birlikte" ve deneme lisansına uygulamayı AddSmartAlertsMenus.sql ekler.

    Panelden değiştirilen fiyat tekrar çalıştırılınca ezilmez; uygulamayı tek başına satan lisans varsa yenisi açılmaz.
    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @appCode NVARCHAR(50) = N'SMART_ALERTS';
DECLARE @planId UNIQUEIDENTIFIER = 'A1C0DE07-0B67-4E0A-9C11-2E6D0F5B7A07';
DECLARE @monthly DECIMAL(18, 2) = 100;

IF NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Id = @planId)
   AND NOT EXISTS (SELECT 1 FROM dbo.PlanApps a
                   WHERE a.AppCode = @appCode
                     AND NOT EXISTS (SELECT 1 FROM dbo.PlanApps o WHERE o.PlanId = a.PlanId AND o.AppCode <> @appCode))
BEGIN
    INSERT INTO dbo.Plans (Id, Name, Description, PriceMonthly, PriceYearly, CurrencyCode, MaxMessageCount, MonthlyAiCreditUsd, IsAiCreditUnlimited,
                           MaxConnectedWebsites, MaxUserCount, MaxConnectedSocialMediaAccountCount, SortOrder, IsActive, CreatedDate, UpdatedDate,
                           IsTrial, TrialDays, IsCustomPrice)
    VALUES (@planId, N'Akıllı Uyarılar', N'Çok satan ürün bitince, kargo süresi dolarken ya da sipariş kesilince telefonunuza haber gelir.',
            @monthly, @monthly * 12 * 0.9, N'USD', 0, 0, 0, 0, 0, 0, 25, 1, @now, @now, 0, 0, 0);

    INSERT INTO dbo.PlanApps (Id, PlanId, AppCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @planId, @appCode, @now, @now);
END;

COMMIT TRANSACTION;
