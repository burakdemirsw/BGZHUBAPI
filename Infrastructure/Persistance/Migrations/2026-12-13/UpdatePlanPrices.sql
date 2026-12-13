/*
    Paket fiyatları: Başlangıç aylık 150 → 99 USD ve 1 → 3 kullanıcı; yıllık fiyatlar 10 aylık ücrete iner (2 ay indirim).
    Yalnız eski değerindeki kayıt değişir; ekrandan sonradan düzeltilen fiyat ezilmez, tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

UPDATE dbo.Plans
SET PriceMonthly = 99, PriceYearly = 990, MaxUserCount = 3, UpdatedDate = @now
WHERE Name = N'Başlangıç Planı' AND CurrencyCode = N'USD' AND PriceMonthly = 150 AND PriceYearly = 1800 AND MaxUserCount = 1;

UPDATE dbo.Plans
SET PriceYearly = PriceMonthly * 10, UpdatedDate = @now
WHERE CurrencyCode = N'USD'
  AND ((Name = N'Profesyonel Plan' AND PriceMonthly = 300 AND PriceYearly = 3600)
    OR (Name = N'Kurumsal Plan' AND PriceMonthly = 500 AND PriceYearly = 6000));

COMMIT TRANSACTION;
GO
