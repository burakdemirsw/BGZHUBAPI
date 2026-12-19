/*
    ⚠️ YENİDEN ÇALIŞTIRILMAZ: iki uygulama 2026-12-19'da yeniden ücretli oldu (kullanıcı kararı; fiyatlar Lisanslar
    ekranından verildi). Bu script fiyatları 0'a çeker. Bilgi Bankası metinleri 2026-12-19/SiteKnowledgeLicences.sql ile
    geri alındı.

    Otomasyonlar (SMART_ALERTS) ve Sepet Hatırlatma (CART_REMINDER) ücretsiz oldu (kullanıcı isteği, 2026-12-18).

    Ücretsiz lisans ayrı bir alan değildir: deneme ve "Teklif alın" olmayan, aylık ve yıllık fiyatı 0 olan aktif lisans
    ücretsizdir (Plan.IsFree). Uygulamaları bütün şirketlerde lisanssız açıktır (IFreeAppService): satın alınmaz, arka
    plan işleri lisans yüzünden durmaz, ana sayfada ve Fiyatlar'da "Ücretsiz" yazar.

      - Otomasyonlar lisansı (A1C0DE07…): fiyatı 0 / 0
      - Sepet Hatırlatma lisansı yoktu (yalnız Hepsi Birlikte ve Deneme açıyordu): 0 / 0 fiyatla açılır (LIS-SEPET)
      - "BGZHUB Web Sitesi" şirketinin Bilgi Bankası (tanıtım sayfalarındaki asistan): yeni ad, ücretsiz olduğu,
        Sepet Hatırlatma'nın siteleri, otomasyonun 30 günlük aralığı

    YALNIZ client ve API bu değişiklikle canlıya yayınlanırken çalıştırılır: eski API ücretsiz lisansı tanımaz (uygulamanın
    arka plan işi lisanssız şirkette durur) ve eski client fiyatı "0 USD" diye satın alma düğmesiyle gösterir.

    İdempotenttir (fiyat yeniden 0 yazılır, lisans ve uygulama bağı tekrar eklenmez, metinler bir kez değişir).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; -- filtreli indeksli tablolar (sqlcmd'de varsayılan kapalı)
SET ANSI_NULLS ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

-- 1) Otomasyonlar ücretsiz
UPDATE dbo.Plans
SET PriceMonthly = 0, PriceYearly = 0, UpdatedDate = @now
WHERE Id = 'A1C0DE07-0B67-4E0A-9C11-2E6D0F5B7A07' AND (PriceMonthly <> 0 OR PriceYearly <> 0);

-- 2) Sepet Hatırlatma lisansı (ücretsiz)
DECLARE @cartPlanId UNIQUEIDENTIFIER = 'A1C0DE08-0B67-4E0A-9C11-2E6D0F5B7A08';

IF NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Id = @cartPlanId)
   AND NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Code = N'LIS-SEPET')
BEGIN
    INSERT INTO dbo.Plans (Id, Name, Description, PriceMonthly, PriceYearly, CurrencyCode, MaxMessageCount,
                           MaxConnectedWebsites, MaxUserCount, MaxConnectedSocialMediaAccountCount, SortOrder, IsActive,
                           CreatedDate, UpdatedDate, IsTrial, TrialDays, IsCustomPrice, MonthlyAiCreditUsd,
                           IsAiCreditUnlimited, Code)
    VALUES (@cartPlanId, N'Sepet Hatırlatma',
            N'Ödemesi yarım kalan siparişin müşterisine kendi SMS hesabınızdan hatırlatma gider, isterseniz hediye çekiyle.',
            0, 0, N'USD', 0, 0, 0, 0, 15, 1, @now, @now, 0, 0, 0, 0, 0, N'LIS-SEPET');
END

IF EXISTS (SELECT 1 FROM dbo.Plans WHERE Id = @cartPlanId)
   AND NOT EXISTS (SELECT 1 FROM dbo.PlanApps WHERE PlanId = @cartPlanId AND AppCode = N'CART_REMINDER')
    INSERT INTO dbo.PlanApps (Id, PlanId, AppCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @cartPlanId, N'CART_REMINDER', SYSDATETIME(), SYSDATETIME());

-- 3) Tanıtım sayfalarındaki asistanın Bilgi Bankası ("BGZHUB Web Sitesi" şirketi). Her kayıt bir kez değişir:
--    yeni metin zaten varsa dokunulmaz (karşılaştırma büyük / küçük harf ayırmaz).

-- Otomasyonlar, Pazaryeri & Site Yönetimi, Depo
UPDATE dbo.KnowledgeBaseEntries
SET Title = REPLACE(Title, N'Akıllı Uyarılar', N'Otomasyonlar'),
    Content = REPLACE(REPLACE(Content,
        N'Akıllı Uyarılar: firma ne olunca haber almak istediğini seçer;',
        N'Otomasyonlar (eski adı Akıllı Uyarılar): firma ne olunca haber almak istediğini seçip otomasyon kurar;'),
        N'Sitede hiçbir kaydı değiştirmez. Gereken: Ticimax sitesi.',
        N'Her otomasyonun başlangıç ve bitiş tarihi vardır, aralık en çok 30 gün olabilir. Sitede hiçbir kaydı değiştirmez. Ücretsizdir, lisans gerekmez. Gereken: Ticimax sitesi.'),
    UpdatedDate = @now
WHERE Id = '83813548-8B28-4014-BBB2-4CF483C25E44'
  AND Content NOT LIKE N'%Otomasyonlar (eski adı Akıllı Uyarılar)%';

-- Uygulamalar (hangi ihtiyaca hangisi)
UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(REPLACE(REPLACE(Content,
        N'Her uygulama ayrı lisanslanır; firma yalnız ihtiyacı olanla başlar, sonra ekler.',
        N'Her uygulama ayrı lisanslanır; Sepet Hatırlatma ve Otomasyonlar ücretsizdir, lisans gerekmez. Firma yalnız ihtiyacı olanla başlar, sonra ekler.'),
        N'→ Sepet Hatırlatma (https://',
        N'→ Sepet Hatırlatma, ücretsiz (https://'),
        N'→ Akıllı Uyarılar (https://',
        N'→ Otomasyonlar, ücretsiz (https://'),
    UpdatedDate = @now
WHERE Id = 'AAB044E4-4E02-4BC2-B831-5A1CE605EF01'
  AND Content NOT LIKE N'%Otomasyonlar ücretsizdir%';

-- Sipariş Takip & İade, E-Ticaret SMS, Sepet Hatırlatma
UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content,
        N'istenirse yanında ona özel hediye çeki olur. Gereken: Ticimax sitesi, Telsam ya da NetGSM hesabı.',
        N'istenirse yanında ona özel hediye çeki olur. Ücretsizdir, lisans gerekmez. Gereken: Ticimax, ikas ya da Shopify sitesi, Telsam ya da NetGSM hesabı.'),
    UpdatedDate = @now
WHERE Id = '48E59CA7-7AFD-4A89-A246-B050E31E75DF'
  AND Content NOT LIKE N'%hediye çeki olur. Ücretsizdir%';

-- Fiyat, lisans ve yapay zekâ kredisi
UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(REPLACE(Content,
        N'Her uygulamanın aylık ve yıllık lisansı ayrıdır.',
        N'Ücretli her uygulamanın aylık ve yıllık lisansı ayrıdır. Sepet Hatırlatma ve Otomasyonlar ücretsizdir: lisans almadan, kayıt olunca kullanılır (SMS ücretini firma kendi SMS operatörüne öder).'),
        N'Sepet Hatırlatma ve Akıllı Uyarılar yapay zekâ kredisi',
        N'Sepet Hatırlatma ve Otomasyonlar yapay zekâ kredisi'),
    UpdatedDate = @now
WHERE Id = '6BDD1763-9976-4909-B0A5-C06F346E6853'
  AND Content NOT LIKE N'%Ücretli her uygulamanın%';

COMMIT TRANSACTION;
GO

SELECT Code, Name, PriceMonthly, PriceYearly, IsActive,
       (SELECT STRING_AGG(AppCode, N',') FROM dbo.PlanApps WHERE PlanId = p.Id) AS Uygulamalar
FROM dbo.Plans p
WHERE Id IN ('A1C0DE07-0B67-4E0A-9C11-2E6D0F5B7A07', 'A1C0DE08-0B67-4E0A-9C11-2E6D0F5B7A08');
GO
