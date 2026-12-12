/*
    AI Sohbet "Neler yapabilirim?" listesi, 2. bölüm: web siteleri (Ticimax, İkas, Shopify, Ideasoft) ve pazaryerleri
    (Hepsiburada, Trendyol, Beymen, Boyner, Çiçeksepeti) için eklenen yeni AI araçlarının özellikleri.

    AddExtensionChatFeatures.sql'den sonra, yeni araçların bulunduğu API ile birlikte çalıştırılır.
      - Eklentide bu scriptin özelliklerinden hiçbiri yoksa hepsi eklenir; biri bile varsa eklentiye dokunulmaz
        (ekrandan silinen / değiştirilen özellik tekrar çalıştırınca geri gelmez).
      - Kısa özet (ChatSummary) yalnız ilk scriptin yazdığı hâliyle duruyorsa yenilenir; ekrandan değiştirilen özet kalır.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME2 = SYSDATETIME();

-- Sağlayıcı → eklenti kodu / etiketi (@ olmadan) olarak geçebilecek adlar (Turkish_CI_AS: büyük / küçük harf fark etmez)
DECLARE @Providers TABLE (ProviderCode NVARCHAR(50) NOT NULL, Alias NVARCHAR(100) NOT NULL);
INSERT INTO @Providers (ProviderCode, Alias) VALUES
    (N'ticimax', N'ticimax'),
    (N'ikas', N'ikas'),
    (N'shopify', N'shopify'),
    (N'ideasoft', N'ideasoft'),
    (N'hepsiburada', N'hepsiburada'),
    (N'trendyol', N'trendyol'),
    (N'beymen', N'beymen'),
    (N'boyner', N'boyner'),
    (N'ciceksepeti', N'ciceksepeti'), (N'ciceksepeti', N'çiçeksepeti'), (N'ciceksepeti', N'çiçek sepeti');

DECLARE @Summaries TABLE (ProviderCode NVARCHAR(50) NOT NULL, OldSummary NVARCHAR(300) NOT NULL, NewSummary NVARCHAR(300) NOT NULL);
INSERT INTO @Summaries (ProviderCode, OldSummary, NewSummary) VALUES
    (N'ticimax', N'Sipariş sorgulama, ürünler ve stok',
        N'Siparişler, satış özeti, müşteriler, ödemeler, ürün yorumları; sipariş durumu ve stok güncelleme'),
    (N'ikas', N'Siparişler, ürünler ve depo bazında stok',
        N'Siparişler, satış özeti, müşteriler, ürünler; kargoya verme, stok ve fiyat güncelleme'),
    (N'shopify', N'Sipariş sorgulama', N'Siparişler, ürünler, stok ve müşteriler'),
    (N'ideasoft', N'Siparişler', N'Siparişler ve müşteriler'),
    (N'hepsiburada', N'Siparişler ve Satıcıya Sor müşteri soruları',
        N'Siparişler, ürünler, stok güncelleme ve Satıcıya Sor müşteri soruları'),
    (N'trendyol', N'Sipariş, ürün, stok ve fiyat, müşteri soruları ve iadeler',
        N'Sipariş, ürün, komisyon, stok ve fiyat, müşteri soruları ve iadeler'),
    (N'beymen', N'Siparişler ve müşteri ürün soruları', N'Siparişler, ürünler, stok ve müşteri ürün soruları'),
    (N'boyner', N'Siparişler, ürünler, stok ve fiyat', N'Siparişler, ürünler, müşteriler; stok ve fiyat güncelleme'),
    (N'ciceksepeti', N'Sipariş, ürün, stok ve fiyat, iadeler ve ürün soruları',
        N'Sipariş, ürün, stok ve fiyat, iadeler, ürün soruları ve fatura gönderme');

DECLARE @Features TABLE (ProviderCode NVARCHAR(50) NOT NULL, SortOrder INT NOT NULL, Title NVARCHAR(200) NOT NULL,
                         ExamplePrompt NVARCHAR(500) NOT NULL, IsAction BIT NOT NULL);
INSERT INTO @Features (ProviderCode, SortOrder, Title, ExamplePrompt, IsAction) VALUES
    (N'ticimax', 110, N'Siparişleri tarihe, duruma ve müşteriye göre listele', N'Bugün gelen siparişleri listele', 0),
    (N'ticimax', 120, N'Satış özeti: ciro, sipariş adedi, en çok satanlar', N'Bu ay ne kadar sattık, en çok satan ürünler neler?', 0),
    (N'ticimax', 130, N'Siparişin durum geçmişini gör', N'ABC123 numaralı sipariş ne zaman kargoya verildi?', 0),
    (N'ticimax', 140, N'Müşteri bul, son üye olanları gör', N'0532 123 45 67 numaralı müşterinin bilgilerini getir', 0),
    (N'ticimax', 150, N'Ödemesi hata alan müşterileri gör', N'Dün ödeme yapamayan müşteriler kimler, hangi hatayı almışlar?', 0),
    (N'ticimax', 160, N'İptal ve iade geri ödemelerini gör', N'Bu hafta yapılan geri ödemeleri listele', 0),
    (N'ticimax', 170, N'Ürüne yazılan müşteri yorumlarını gör', N'ABC123 kodlu ürüne gelen yorumları özetle', 0),
    (N'ticimax', 180, N'Yeni eklenen, düzenlenen ya da stoğu değişen ürünler', N'Bu hafta eklenen ürünleri listele', 0),
    (N'ticimax', 190, N'Hediye çekini koduyla sorgula', N'HOSGELDIN10 hediye çeki hâlâ geçerli mi?', 0),
    (N'ticimax', 200, N'Sipariş durumunu ve kargo takip numarasını güncelle', N'ABC123 numaralı siparişi kargoya verildi yap, takip numarası 1234567890', 1),
    (N'ticimax', 210, N'Stok güncelle', N'8690000000000 barkodlu ürünün stoğunu 20 yap', 1),

    (N'ikas', 110, N'Siparişleri durumuna göre listele (sipariş, kargo, ödeme)', N'Henüz kargoya verilmemiş siparişleri listele', 0),
    (N'ikas', 120, N'Satış özeti: ciro, sipariş adedi, en çok satanlar', N'Bu ay ne kadar sattık, en çok satan ürünler neler?', 0),
    (N'ikas', 130, N'Müşteri bul, sipariş adedini ve harcamasını gör', N'Ayşe Yılmaz kaç sipariş vermiş, ne kadar harcamış?', 0),
    (N'ikas', 140, N'Son değişen ürünleri gör', N'Bugün değişen ürünler hangileri?', 0),
    (N'ikas', 150, N'Depo ve mağazaları listele', N'Hangi depolarımız var?', 0),
    (N'ikas', 160, N'Siparişi kargoya ver, takip bilgisini yaz', N'1001 numaralı siparişi kargoya ver, takip numarası 1234567890', 1),
    (N'ikas', 170, N'Paketin durumunu değiştir (kargoya hazır, teslim edildi …)', N'1001 numaralı siparişin paketini teslim edildi yap', 1),
    (N'ikas', 180, N'Depo bazında stok güncelle', N'8690000000000 barkodlu ürünün stoğunu 20 yap', 1),
    (N'ikas', 190, N'Satış ve indirimli fiyatı güncelle', N'ABC123 kodlu ürünün indirimli fiyatını 499 TL yap', 1),

    (N'shopify', 110, N'Siparişleri tarihe, ödeme ve kargo durumuna göre listele', N'Henüz kargolanmamış siparişleri listele', 0),
    (N'shopify', 120, N'Ürün ara: varyant, fiyat ve toplam stok', N'Keten gömleğin bedenleri ve fiyatı ne?', 0),
    (N'shopify', 130, N'Yeni eklenen ya da değişen ürünler', N'Bu hafta eklenen ürünleri listele', 0),
    (N'shopify', 140, N'Barkod ya da ürün koduyla depo bazında stok', N'ABC123 kodlu ürünün depolardaki stoğu ne?', 0),
    (N'shopify', 150, N'Müşteri bul, sipariş adedini ve harcamasını gör', N'Ayşe Yılmaz ne kadar harcamış?', 0),

    (N'ideasoft', 110, N'Müşteri bul', N'Ayşe Yılmaz''ın müşteri bilgilerini getir', 0),

    (N'hepsiburada', 110, N'Siparişleri gün gün listele: ürün, tutar, son kargolama tarihi', N'Dün gelen siparişleri son kargolama tarihiyle listele', 0),
    (N'hepsiburada', 120, N'Ürünleri marka, kategori ve durumuyla gör', N'8690000000000 barkodlu ürünün bilgilerini getir', 0),
    (N'hepsiburada', 130, N'Satışa kapalı, kilitli ya da stoğu biten ürünler', N'Satışa kapalı ürünler hangileri?', 0),
    (N'hepsiburada', 140, N'Barkod ya da ürün koduyla stok ve fiyat', N'ABC123 kodlu ürünün stoğu ve fiyatı ne?', 0),
    (N'hepsiburada', 150, N'Sipariş alan ürünleri gör', N'Bu hafta hangi ürünler satıldı?', 0),
    (N'hepsiburada', 160, N'Siparişlerden müşterileri gör', N'Bu hafta sipariş veren müşterileri listele', 0),
    (N'hepsiburada', 170, N'Stok güncelle, sonucunu kontrol et', N'8690000000000 barkodlu ürünün stoğunu 20 yap', 1),

    (N'trendyol', 110, N'Ürünün komisyonunu, kilit ve satış durumunu gör', N'Kilitli ürünler hangileri, neden kilitlenmiş?', 0),
    (N'trendyol', 120, N'Yeni eklenen ya da değişen ürünler', N'Bu hafta eklenen ürünleri listele', 0),
    (N'trendyol', 130, N'Siparişlerden müşterileri gör', N'Bu hafta sipariş veren müşterileri listele', 0),

    (N'beymen', 110, N'Ürünleri stok, fiyat ve durumuyla gör', N'Stoğu tükenen ürünleri listele', 0),
    (N'beymen', 120, N'Sipariş alan ürünleri gör', N'Bu hafta hangi ürünler satıldı?', 0),
    (N'beymen', 130, N'Siparişlerden müşterileri gör', N'Bu hafta sipariş veren müşterileri listele', 0),

    (N'boyner', 110, N'Yeni eklenen ya da değişen ürünler', N'Bu hafta eklenen ürünleri listele', 0),
    (N'boyner', 120, N'Siparişlerden müşterileri gör', N'Bu hafta sipariş veren müşterileri listele', 0),
    (N'boyner', 130, N'Stok ve fiyat güncelle, sonucunu kontrol et', N'8690000000000 barkodlu ürünün stoğunu 20 yap', 1),

    (N'ciceksepeti', 110, N'Müşteriye fatura gönder', N'123456 numaralı siparişin faturasını müşteriye gönder', 1);

-- Bu scriptin özelliklerinden hiçbiri bulunmayan, bir sağlayıcıyla eşleşen eklentiler
DECLARE @Seed TABLE (ExtensionId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY, ProviderCode NVARCHAR(50) NOT NULL);
INSERT INTO @Seed (ExtensionId, ProviderCode)
SELECT m.ExtensionId, m.ProviderCode
FROM (
    SELECT d.Id AS ExtensionId, MIN(p.ProviderCode) AS ProviderCode
    FROM dbo.ExtensionDefinitions d
    JOIN @Providers p
      ON LTRIM(RTRIM(d.Code)) = p.Alias
      OR REPLACE(LTRIM(RTRIM(ISNULL(d.Mention, N''))), N'@', N'') = p.Alias
    GROUP BY d.Id
) m
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.ExtensionChatFeatures x
    JOIN @Features f ON f.ProviderCode = m.ProviderCode AND f.Title = x.Title
    WHERE x.ExtensionId = m.ExtensionId);

INSERT INTO dbo.ExtensionChatFeatures (Id, ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), s.ExtensionId, f.Title, f.ExamplePrompt, f.IsAction, f.SortOrder, 1, @now, @now
FROM @Seed s
JOIN @Features f ON f.ProviderCode = s.ProviderCode;

UPDATE d
SET ChatSummary = sm.NewSummary
FROM dbo.ExtensionDefinitions d
JOIN @Seed s ON s.ExtensionId = d.Id
JOIN @Summaries sm ON sm.ProviderCode = s.ProviderCode
WHERE d.ChatSummary = sm.OldSummary;

COMMIT TRANSACTION;
GO

SELECT d.Name, d.Code, d.ChatSummary,
       (SELECT COUNT(*) FROM dbo.ExtensionChatFeatures f WHERE f.ExtensionId = d.Id) AS FeatureCount
FROM dbo.ExtensionDefinitions d
ORDER BY d.CategoryCode, d.Name;
GO
