/*
    Tanıtım sayfalarındaki asistanın Bilgi Bankası ("BGZHUB Web Sitesi" şirketi) canlıdaki lisanslara uyar (2026-12-19):

      - Sepet Hatırlatma ve Otomasyonlar yeniden ücretli (kullanıcı kararı, 2026-12-19: fiyatlar Lisanslar ekranından
        verildi, "ücretli kalsın"). 2026-12-18'deki FreeAutomationsAndCartReminder.sql'in yazdığı "ücretsizdir" ifadeleri
        silinir.
      - Sosyal Medya AI Asistanı satışa açıldı (LIS-SOSYAL, AddSocialAssistantLicence.sql): uygulama listesine, kredi
        kullanan uygulamalara ve Sohbetler'e eklenir, kendi kaydı açılır. Yalnız bugün çalışan özellik yazılır
        (mesajlaşmadan sipariş yayınlanmadı, yazılmaz).

    Fiyat rakamı yazılmaz; asistan fiyatı Fiyatlar sayfasına yönlendirir.
    Her değişiklik eski metin duruyorsa yapılır, yeni kayıt sabit kimlikle bir kez açılır. İdempotenttir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @nl NCHAR(1) = NCHAR(10);
DECLARE @companyId UNIQUEIDENTIFIER = '9420F117-5203-4B6B-A257-3EC1F50BA0AB';

-- Uygulamalar (hangi ihtiyaca hangisi)
DECLARE @appsId UNIQUEIDENTIFIER = 'AAB044E4-4E02-4BC2-B831-5A1CE605EF01';
DECLARE @oldIntro NVARCHAR(400) = N'Her uygulama ayrı lisanslanır; Sepet Hatırlatma ve Otomasyonlar ücretsizdir, lisans gerekmez. Firma yalnız ihtiyacı olanla başlar, sonra ekler.';
DECLARE @storefrontLine NVARCHAR(400) = N'→ Web Sitesi AI Asistanı (https://hub.raftakip.com/solutions/storefront-assistant)';
DECLARE @socialLine NVARCHAR(400) = N'- "Instagram''dan gelen mesajlara yapay zekâ cevap versin" → Sosyal Medya AI Asistanı';
DECLARE @oldInbox NVARCHAR(400) = N'- "Site sohbeti ve pazaryeri soruları tek gelen kutusunda olsun"';

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, @oldIntro, N'Her uygulama ayrı lisanslanır; firma yalnız ihtiyacı olanla başlar, sonra ekler.'),
    UpdatedDate = @now
WHERE Id = @appsId AND CHARINDEX(@oldIntro, Content) > 0;

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(REPLACE(Content,
        N'→ Sepet Hatırlatma, ücretsiz (https://', N'→ Sepet Hatırlatma (https://'),
        N'→ Otomasyonlar, ücretsiz (https://', N'→ Otomasyonlar (https://'),
    UpdatedDate = @now
WHERE Id = @appsId
  AND (CHARINDEX(N'→ Sepet Hatırlatma, ücretsiz (https://', Content) > 0
       OR CHARINDEX(N'→ Otomasyonlar, ücretsiz (https://', Content) > 0);

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, @storefrontLine, @storefrontLine + @nl + @socialLine),
    UpdatedDate = @now
WHERE Id = @appsId
  AND CHARINDEX(@storefrontLine, Content) > 0
  AND CHARINDEX(N'→ Sosyal Medya AI Asistanı', Content) = 0;

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, @oldInbox,
        N'- "Site sohbeti, Instagram mesajları ve pazaryeri soruları tek gelen kutusunda olsun"'),
    UpdatedDate = @now
WHERE Id = @appsId AND CHARINDEX(@oldInbox, Content) > 0;

-- Fiyat, lisans ve yapay zekâ kredisi
DECLARE @priceId UNIQUEIDENTIFIER = '6BDD1763-9976-4909-B0A5-C06F346E6853';
DECLARE @oldPrice NVARCHAR(400) = N'Ücretli her uygulamanın aylık ve yıllık lisansı ayrıdır. Sepet Hatırlatma ve Otomasyonlar ücretsizdir: lisans almadan, kayıt olunca kullanılır (SMS ücretini firma kendi SMS operatörüne öder).';
DECLARE @oldCredit NVARCHAR(200) = N'Web Sitesi AI Asistanı da cevap verdikçe kredi kullanır.';

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, @oldPrice, N'Her uygulamanın aylık ve yıllık lisansı ayrıdır.'),
    UpdatedDate = @now
WHERE Id = @priceId AND CHARINDEX(@oldPrice, Content) > 0;

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, @oldCredit,
        N'Web Sitesi AI Asistanı ve Sosyal Medya AI Asistanı da cevap verdikçe kredi kullanır.'),
    UpdatedDate = @now
WHERE Id = @priceId AND CHARINDEX(@oldCredit, Content) > 0;

-- Otomasyonlar, Pazaryeri & Site Yönetimi, Depo / Sipariş Takip & İade, E-Ticaret SMS, Sepet Hatırlatma
UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, N' Ücretsizdir, lisans gerekmez.', N''),
    UpdatedDate = @now
WHERE Id IN ('83813548-8B28-4014-BBB2-4CF483C25E44', '48E59CA7-7AFD-4A89-A246-B050E31E75DF')
  AND CHARINDEX(N' Ücretsizdir, lisans gerekmez.', Content) > 0;

-- Soru & Cevap Merkezi ve Sohbetler
DECLARE @oldConversations NVARCHAR(200) = N'Sohbetler: pazaryeri soruları ile sitedeki sohbetler aynı gelen kutusunda durur.';

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, @oldConversations,
        N'Sohbetler: pazaryeri soruları, sitedeki sohbetler ve Instagram mesajları aynı gelen kutusunda durur.'),
    UpdatedDate = @now
WHERE Id = 'DEAA4ACA-E4F9-4FD9-A463-7326932D2F16' AND CHARINDEX(@oldConversations, Content) > 0;

-- Sosyal Medya AI Asistanı (yeni kayıt, Web Sitesi AI Asistanı'nın ardında)
DECLARE @socialId UNIQUEIDENTIFIER = 'B6D1A0C3-5E2F-4C19-9A7E-3F0C2D8E1A45';
DECLARE @typeId UNIQUEIDENTIFIER = (SELECT TypeId FROM dbo.KnowledgeBaseEntries WHERE Id = '52C2705D-A76A-4A04-A3E1-3073852AE950');

IF @typeId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries WHERE Id = @socialId)
   AND NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries
                   WHERE CompanyId = @companyId AND AppCode = N'STOREFRONT_ASSISTANT' AND Title = N'Sosyal Medya AI Asistanı')
    INSERT INTO dbo.KnowledgeBaseEntries (Id, AppCode, CompanyId, TypeId, Title, Content, SortOrder, IsActive,
                                          CreatedDate, UpdatedDate, IsAiSuggested)
    VALUES (@socialId, N'STOREFRONT_ASSISTANT', @companyId, @typeId, N'Sosyal Medya AI Asistanı',
        N'Firmanın Instagram hesabına gelen mesajlara (DM) yapay zekâ cevap verir. Web Sitesi AI Asistanı''ndan ayrı bir uygulamadır ve ayrı lisanslanır; sitede sohbet penceresi açmaz, yalnız mesajlaşmada çalışır.' + @nl
        + N'Ürün satan firmada: aranan ürünü bulur ve ürün kartıyla (görsel, fiyat, bağlantı) gösterir, ürün sorularını yanıtlar, ürünün ne zaman geleceğini söyler, ürün gelince ya da fiyatı düşünce müşteriye haber verilmesini kaydeder, iade / değişim ve iptal talebini alır.' + @nl
        + N'Ürün satmayan firmada: firmanın Bilgi Bankası''na yazdığı bilgilerle hizmeti anlatır; teklif ya da görüşme isteyenden talep alır.' + @nl
        + N'Mesajlar panelde Sohbetler ekranında görünür; temsilci istediği an yazışmayı devralır, o sırada yapay zekâ susar. Firma çalışma saatlerini ve cevap verilmeyecek hesapları kendisi belirler.' + @nl
        + N'Cevap verdikçe yapay zekâ kredisi kullanır. Gereken: işletme ya da içerik üreticisi (profesyonel) Instagram hesabı; ürün bilgisi için Ticimax, ikas ya da Shopify sitesi. WhatsApp henüz yok; sorulursa söz verme.',
        55, 1, @now, @now, 0);

COMMIT TRANSACTION;
GO

SELECT Title, SortOrder, LEN(Content) AS Uzunluk, CONVERT(VARCHAR(16), UpdatedDate, 120) AS Guncellendi
FROM dbo.KnowledgeBaseEntries
WHERE CompanyId = '9420F117-5203-4B6B-A257-3EC1F50BA0AB'
ORDER BY SortOrder;
GO
