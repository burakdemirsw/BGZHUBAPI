/*
    Sosyal Medya AI Asistanı satışa açılınca lisanslar güncellendi (kullanıcı seçimi, 2026-12-19):

      - "Hepsi Birlikte" (LIS-HEPSI): aylık 250 → 290 USD, yıllık 3.000 → 3.480 USD. Sekiz uygulamanın tek tek
        toplamı aylık 340 USD oldu; önceki indirim oranı (~%15) korunur. Uygulama bağı (SOCIAL_ASSISTANT)
        AddSocialAssistantMenus.sql'de zaten eklenmişti. Abonelik kaydı fiyat tutmaz, otomatik yenileme yoktur:
        süren abonelikler bitişine kadar sürer, yenilerken yeni fiyat geçerlidir.
      - Sosyal Medya AI Asistanı (LIS-SOSYAL) açıklamasından "sipariş alır" çıkar: mesajlaşmadan sipariş henüz
        yayınlanmadı. Yayınlanınca Lisanslar ekranından geri eklenir.

    Yalnız eski değer duruyorsa değişir: panelden sonradan verilen fiyat ya da metin ezilmez. İdempotenttir.
    Ana sayfadaki Fiyatlar 5 dk önbelleklidir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; -- UQ_Plans_Code filtreli indeks (sqlcmd'de varsayılan kapalı)
SET ANSI_NULLS ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

UPDATE dbo.Plans
SET PriceMonthly = 290, PriceYearly = 3480, UpdatedDate = @now
WHERE Id = 'A1C0DE06-0B67-4E0A-9C11-2E6D0F5B7A06' AND PriceMonthly = 250 AND PriceYearly = 3000;

UPDATE dbo.Plans
SET Description = N'Instagram mesajlarınızı yapay zekâ cevaplar: ürün önerir, soruları yanıtlar, gerektiğinde yazışmayı size bırakır.',
    UpdatedDate = @now
WHERE Id = 'A1C0DE09-0B67-4E0A-9C11-2E6D0F5B7A09'
  AND Description = N'Instagram mesajlarınızı yapay zekâ cevaplar: ürün önerir, sipariş alır, gerektiğinde yazışmayı size bırakır.';

COMMIT TRANSACTION;
GO

SELECT Code, Name, Description, PriceMonthly, PriceYearly, IsActive,
       (SELECT STRING_AGG(AppCode, N',') FROM dbo.PlanApps WHERE PlanId = p.Id) AS Uygulamalar
FROM dbo.Plans p
WHERE Id IN ('A1C0DE06-0B67-4E0A-9C11-2E6D0F5B7A06', 'A1C0DE09-0B67-4E0A-9C11-2E6D0F5B7A09');
GO
