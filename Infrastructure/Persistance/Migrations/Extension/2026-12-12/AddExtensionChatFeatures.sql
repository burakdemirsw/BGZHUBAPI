/*
    AI Sohbet "Neler yapabilirim?" listesi: eklentiyle sohbette yapılabilen işler (örnek soruyla).

      - dbo.ExtensionChatFeatures: eklenti başına özellik (Title, ExamplePrompt, IsAction = kaydı değiştiren iş,
        SortOrder, IsActive). Bütün şirketlerde ortaktır; AI'a verilmez, yalnız sohbet ekranında gösterilir.
      - dbo.ExtensionDefinitions.ChatSummary / ChatNote: eklenti kartındaki kısa özet ve listenin altındaki not.

    İlk kayıtlar API'deki AI araçlarından (MarketplaceToolRouter.GetTools, Nebim için NebimQueryCategories) müşterinin
    diliyle yazıldı. Eklenti kodu ya da etiketi (@ olmadan) @Providers'taki adlardan biriyle eşleşen tanıma eklenir.
    Yalnız hiç özelliği olmayan eklentiye eklenir: ekrandan silinen / değiştirilen kayıt tekrar çalıştırınca geri gelmez,
    sonradan tanımlanan eklenti (Çiçeksepeti, n11 …) script tekrar çalıştırılınca listesini alır.

    İdempotenttir; tekrar çalıştırılabilir. API'den önce çalıştırılır (API yeni kolonları okur).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

-- 1) Eklentinin sohbet özeti ve notu
IF COL_LENGTH(N'dbo.ExtensionDefinitions', N'ChatSummary') IS NULL
    ALTER TABLE dbo.ExtensionDefinitions ADD ChatSummary NVARCHAR(300) NULL;
GO

IF COL_LENGTH(N'dbo.ExtensionDefinitions', N'ChatNote') IS NULL
    ALTER TABLE dbo.ExtensionDefinitions ADD ChatNote NVARCHAR(500) NULL;
GO

-- 2) Özellik tablosu
IF OBJECT_ID(N'dbo.ExtensionChatFeatures', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExtensionChatFeatures
    (
        Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExtensionChatFeatures PRIMARY KEY DEFAULT NEWID(),
        ExtensionId   UNIQUEIDENTIFIER NOT NULL,
        Title         NVARCHAR(200)    NOT NULL,
        ExamplePrompt NVARCHAR(500)    NOT NULL,
        IsAction      BIT              NOT NULL CONSTRAINT DF_ExtensionChatFeatures_IsAction DEFAULT 0,
        SortOrder     INT              NOT NULL CONSTRAINT DF_ExtensionChatFeatures_SortOrder DEFAULT 0,
        IsActive      BIT              NOT NULL CONSTRAINT DF_ExtensionChatFeatures_IsActive DEFAULT 1,
        CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_ExtensionChatFeatures_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_ExtensionChatFeatures_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT FK_ExtensionChatFeatures_ExtensionDefinitions
            FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id) ON DELETE CASCADE
    );

    CREATE UNIQUE INDEX UX_ExtensionChatFeatures_ExtensionId_Title
        ON dbo.ExtensionChatFeatures(ExtensionId, Title);
END
GO

-- 3) İlk kayıtlar
BEGIN TRANSACTION;

DECLARE @now DATETIME2 = SYSDATETIME();

-- Sağlayıcı → eklenti kodu / etiketi (@ olmadan) olarak geçebilecek adlar (Turkish_CI_AS: büyük / küçük harf fark etmez)
DECLARE @Providers TABLE (ProviderCode NVARCHAR(50) NOT NULL, Alias NVARCHAR(100) NOT NULL);
INSERT INTO @Providers (ProviderCode, Alias) VALUES
    (N'trendyol', N'trendyol'),
    (N'hepsiburada', N'hepsiburada'),
    (N'ciceksepeti', N'ciceksepeti'), (N'ciceksepeti', N'çiçeksepeti'), (N'ciceksepeti', N'çiçek sepeti'),
    (N'n11', N'n11'),
    (N'idefix', N'idefix'),
    (N'beymen', N'beymen'),
    (N'boyner', N'boyner'),
    (N'modanisa', N'modanisa'),
    (N'ticimax', N'ticimax'),
    (N'ikas', N'ikas'),
    (N'ideasoft', N'ideasoft'),
    (N'shopify', N'shopify'),
    (N'dhlcargo', N'dhl'), (N'dhlcargo', N'dhl kargo'), (N'dhlcargo', N'dhlkargo'), (N'dhlcargo', N'dhlcargo'),
    (N'hepsijetcargo', N'hepsijet'), (N'hepsijetcargo', N'hepsijet kargo'), (N'hepsijetcargo', N'hepsijetkargo'),
    (N'yurticicargo', N'yurtici'), (N'yurticicargo', N'yurtiçi'), (N'yurticicargo', N'yurtiçi kargo'), (N'yurticicargo', N'yurticikargo'),
    (N'arascargo', N'aras'), (N'arascargo', N'aras kargo'), (N'arascargo', N'araskargo'),
    (N'suratcargo', N'surat'), (N'suratcargo', N'sürat'), (N'suratcargo', N'sürat kargo'), (N'suratcargo', N'suratkargo'),
    (N'trendyolefaturam', N'trendyolefaturam'), (N'trendyolefaturam', N'trendyol e-faturam'), (N'trendyolefaturam', N'efaturam'),
    (N'nebim', N'nebim');

DECLARE @Summaries TABLE (ProviderCode NVARCHAR(50) NOT NULL, Summary NVARCHAR(300) NOT NULL, Note NVARCHAR(500) NULL);
INSERT INTO @Summaries (ProviderCode, Summary, Note) VALUES
    (N'trendyol', N'Sipariş, ürün, stok ve fiyat, müşteri soruları ve iadeler', NULL),
    (N'hepsiburada', N'Siparişler ve Satıcıya Sor müşteri soruları', NULL),
    (N'ciceksepeti', N'Sipariş, ürün, stok ve fiyat, iadeler ve ürün soruları', NULL),
    (N'n11', N'Sipariş, ürün, stok ve fiyat, müşteri soruları, iadeler ve fatura', NULL),
    (N'idefix', N'Sipariş, ürün, stok ve fiyat, iadeler, ürün ve sipariş soruları', NULL),
    (N'beymen', N'Siparişler ve müşteri ürün soruları', NULL),
    (N'boyner', N'Siparişler, ürünler, stok ve fiyat', NULL),
    (N'modanisa', N'Siparişler, ürünler, stok ve fiyat güncelleme', NULL),
    (N'ticimax', N'Sipariş sorgulama, ürünler ve stok', NULL),
    (N'ikas', N'Siparişler, ürünler ve depo bazında stok', NULL),
    (N'ideasoft', N'Siparişler', NULL),
    (N'shopify', N'Sipariş sorgulama', NULL),
    (N'dhlcargo', N'Gönderi takibi: kargonun nerede olduğu ve teslim durumu', NULL),
    (N'hepsijetcargo', N'Gönderi takibi: kargonun nerede olduğu ve teslim durumu', NULL),
    (N'yurticicargo', N'Gönderi takibi: kargonun nerede olduğu ve teslim durumu', NULL),
    (N'arascargo', N'Gönderi takibi: kargonun nerede olduğu ve teslim durumu', NULL),
    (N'suratcargo', N'Gönderi takibi: kargonun nerede olduğu ve teslim durumu', NULL),
    (N'trendyolefaturam', N'E-fatura ve e-arşiv durumu, mükellef sorgusu, iptal ve yeniden gönderim', NULL),
    (N'nebim', N'Sipariş, fatura, müşteri / cari ve banka hareketleri',
        N'Sorulabilecek konular firmanız için Nebim''de tanımlanan sorgulara göre değişir.');

DECLARE @Features TABLE (ProviderCode NVARCHAR(50) NOT NULL, SortOrder INT NOT NULL, Title NVARCHAR(200) NOT NULL,
                         ExamplePrompt NVARCHAR(500) NOT NULL, IsAction BIT NOT NULL);
INSERT INTO @Features (ProviderCode, SortOrder, Title, ExamplePrompt, IsAction) VALUES
    (N'trendyol', 10, N'Siparişleri tarih aralığına göre listele', N'Dün gelen siparişleri listele', 0),
    (N'trendyol', 20, N'Sipariş ya da paket numarasıyla sipariş bul', N'123456789 numaralı sipariş ne durumda?', 0),
    (N'trendyol', 30, N'Ürünlerin stok ve fiyatını gör', N'Stoğu 5''in altına düşen ürünleri göster', 0),
    (N'trendyol', 40, N'Barkodla ürünün onay ve satış durumunu gör', N'8690000000000 barkodlu ürün satışta mı?', 0),
    (N'trendyol', 50, N'Stok ve fiyat güncelle, sonucunu kontrol et', N'8690000000000 barkodlu ürünün stoğunu 20 yap', 1),
    (N'trendyol', 60, N'Cevap bekleyen müşteri sorularını listele', N'Cevap bekleyen müşteri soruları neler?', 0),
    (N'trendyol', 70, N'Müşteri sorusunu cevapla', N'Bekleyen ilk soruya cevap taslağı hazırla', 1),
    (N'trendyol', 80, N'İade taleplerini listele', N'İşlem bekleyen iadeleri göster', 0),
    (N'trendyol', 90, N'Bekleyen iadeyi onayla', N'İşlem bekleyen iadelerden onaylanabilecekleri listele', 1),

    (N'hepsiburada', 10, N'Siparişleri listele', N'Bugün gelen siparişleri listele', 0),
    (N'hepsiburada', 20, N'Cevap bekleyen müşteri sorularını listele', N'Cevap bekleyen sorular neler?', 0),
    (N'hepsiburada', 30, N'Soruların durumlara göre sayısını gör', N'Kaç soru cevap bekliyor?', 0),
    (N'hepsiburada', 40, N'Müşteri sorusunu cevapla', N'Bekleyen ilk soruya cevap taslağı hazırla', 1),

    (N'ciceksepeti', 10, N'Siparişleri listele (en fazla 14 günlük aralık)', N'Son 7 günün siparişlerini listele', 0),
    (N'ciceksepeti', 20, N'Ürünleri stok, fiyat ve durumlarıyla gör', N'Stoğu tükenen ürünleri listele', 0),
    (N'ciceksepeti', 30, N'Stok ve fiyat güncelle, sonucunu kontrol et', N'ABC123 stok kodlu ürünün fiyatını 499 TL yap', 1),
    (N'ciceksepeti', 40, N'İade ve değişim taleplerini listele', N'Son bir ayın iade taleplerini göster', 0),
    (N'ciceksepeti', 50, N'İade ürününün size ulaştığını bildir', N'123456 numaralı siparişin iadesi elimize ulaştı', 1),
    (N'ciceksepeti', 60, N'Ürün sorularını listele', N'Cevaplanmamış ürün sorularını göster', 0),
    (N'ciceksepeti', 70, N'Ürün sorusunu cevapla ya da uygunsuz olarak bildir', N'Bekleyen ilk soruya cevap taslağı hazırla', 1),

    (N'n11', 10, N'Siparişleri listele', N'Bu hafta gelen siparişleri listele', 0),
    (N'n11', 20, N'Ürünleri stok ve fiyatlarıyla gör', N'Stoğu biten ürünleri listele', 0),
    (N'n11', 30, N'Stok ve fiyat güncelle, sonucunu kontrol et', N'ABC123 stok kodlu ürünün stoğunu 15 yap', 1),
    (N'n11', 40, N'Kategori ara', N'Kadın elbise kategorisi hangisi?', 0),
    (N'n11', 50, N'Müşteri sorularını listele', N'Cevap bekleyen müşteri soruları neler?', 0),
    (N'n11', 60, N'Müşteri sorusunu cevapla', N'Bekleyen ilk soruya cevap taslağı hazırla', 1),
    (N'n11', 70, N'İade taleplerini listele', N'Bekleyen iade taleplerini göster', 0),
    (N'n11', 80, N'İadeyi onayla, reddet ya da beklet', N'Bekleyen iadeleri ve nedenlerini göster', 1),
    (N'n11', 90, N'Siparişe fatura bağlantısı ekle', N'123456 numaralı siparişe fatura bağlantısını ekle', 1),

    (N'idefix', 10, N'Siparişleri listele', N'Bugün gelen siparişleri listele', 0),
    (N'idefix', 20, N'Ürünleri stok ve fiyatlarıyla gör', N'Ürünlerimi stok ve fiyatlarıyla listele', 0),
    (N'idefix', 30, N'Stok ve fiyat güncelle, sonucunu kontrol et', N'8690000000000 barkodlu ürünün fiyatını 349 TL yap', 1),
    (N'idefix', 40, N'Siparişe fatura bağlantısı gönder', N'123456 numaralı siparişe fatura bağlantısını gönder', 1),
    (N'idefix', 50, N'İadeleri listele', N'Bu haftaki iadeleri göster', 0),
    (N'idefix', 60, N'Ürün sorularını listele ve cevapla', N'Cevap bekleyen ürün soruları neler?', 1),
    (N'idefix', 70, N'Sipariş sorularını listele ve cevapla', N'Siparişlerle ilgili cevap bekleyen sorular neler?', 1),

    (N'beymen', 10, N'Siparişleri listele', N'Bu hafta gelen siparişleri listele', 0),
    (N'beymen', 20, N'Müşteri sorularını listele', N'Cevap bekleyen müşteri soruları neler?', 0),
    (N'beymen', 30, N'Müşteri sorusunu cevapla', N'Bekleyen ilk soruya cevap taslağı hazırla', 1),
    (N'beymen', 40, N'Uygunsuz soruyu Beymen''e bildir', N'Uygunsuz içerikli soruları göster', 1),

    (N'boyner', 10, N'Siparişleri listele', N'Bugün gelen siparişleri listele', 0),
    (N'boyner', 20, N'Ürünleri stok ve fiyatlarıyla gör', N'Ürünlerimi stok ve fiyatlarıyla listele', 0),
    (N'boyner', 30, N'Barkod ya da ürün koduyla beden / renk bazında stok', N'ABC123 ürün kodunun beden bazında stoğu ne?', 0),

    (N'modanisa', 10, N'Siparişleri listele (en fazla 7 günlük aralık)', N'Son 7 günün siparişlerini listele', 0),
    (N'modanisa', 20, N'Gönderilen ürünleri ve gönderim hatalarını gör', N'Gönderiminde hata olan ürünleri göster', 0),
    (N'modanisa', 30, N'Satış fiyatını güncelle', N'8690000000000 barkodlu ürünün fiyatını 599 TL yap', 1),
    (N'modanisa', 40, N'Stok adedini güncelle', N'8690000000000 barkodlu ürünün stoğunu 10 yap', 1),

    (N'ticimax', 10, N'Sipariş numarasıyla sipariş bul', N'12345 numaralı sipariş ne durumda?', 0),
    (N'ticimax', 20, N'Ürünleri varyant, stok ve fiyatlarıyla gör', N'Siyah elbisenin bedenleri ve fiyatı ne?', 0),
    (N'ticimax', 30, N'Barkod ya da ürün koduyla stok durumu', N'ABC123 kodlu ürün stokta var mı?', 0),

    (N'ikas', 10, N'Siparişleri listele', N'Bugün gelen siparişleri listele', 0),
    (N'ikas', 20, N'Ürün ara: varyant, fiyat ve depo stoğu', N'Keten gömleğin renkleri ve fiyatı ne?', 0),
    (N'ikas', 30, N'Barkod ya da ürün koduyla depo bazında stok', N'ABC123 kodlu ürünün depolardaki stoğu ne?', 0),
    (N'ikas', 40, N'Azalan ve kritik stokları gör', N'Stoğu azalan ürünler hangileri?', 0),

    (N'ideasoft', 10, N'Siparişleri listele', N'Bugün gelen siparişleri listele', 0),

    (N'shopify', 10, N'Sipariş numarasıyla sipariş detayı', N'1001 numaralı siparişin detayını göster', 0),

    (N'dhlcargo', 10, N'Takip numarasıyla gönderinin durumunu ve hareketlerini gör', N'1234567890 takip numaralı gönderi nerede?', 0),
    (N'hepsijetcargo', 10, N'Gönderi barkoduyla durumunu ve hareketlerini gör', N'1234567890 barkodlu gönderi nerede?', 0),
    (N'yurticicargo', 10, N'Takip numarasıyla gönderinin durumunu ve hareketlerini gör', N'1234567890 takip numaralı gönderi nerede?', 0),
    (N'arascargo', 10, N'Takip numarasıyla gönderinin durumunu ve hareketlerini gör', N'1234567890 takip numaralı gönderi nerede?', 0),
    (N'suratcargo', 10, N'Sipariş koduyla gönderinin durumunu ve hareketlerini gör', N'123456 sipariş kodlu gönderi nerede?', 0),

    (N'trendyolefaturam', 10, N'Vergi / TC kimlik numarasının e-fatura mükellefi olup olmadığını sorgula', N'1234567890 vergi numarası e-fatura mükellefi mi?', 0),
    (N'trendyolefaturam', 20, N'E-arşiv faturanın durumunu gör', N'ABC2026000000123 numaralı e-arşiv faturanın durumu ne?', 0),
    (N'trendyolefaturam', 30, N'Giden e-faturanın durumunu gör', N'ABC2026000000123 numaralı e-faturanın durumu ne?', 0),
    (N'trendyolefaturam', 40, N'Alıcının e-faturaya verdiği yanıtı gör (kabul / red / iade)', N'ABC2026000000123 faturasına alıcı ne yanıt verdi?', 0),
    (N'trendyolefaturam', 50, N'E-arşiv faturayı iptal et', N'ABC2026000000123 numaralı e-arşiv faturayı iptal et', 1),
    (N'trendyolefaturam', 60, N'E-faturayı yeniden gönder', N'ABC2026000000123 numaralı e-faturayı yeniden gönder', 1),

    (N'nebim', 10, N'Sipariş ve satış siparişlerini sorgula', N'Bugün açılan satış siparişlerini listele', 0),
    (N'nebim', 20, N'Fatura ve e-fatura belgelerini incele', N'Bu ay kesilen faturaların toplamı ne?', 0),
    (N'nebim', 30, N'Müşteri ve cari kart bilgilerini gör', N'En çok alışveriş yapan 10 müşteri kim?', 0),
    (N'nebim', 40, N'Banka ve ödeme hareketlerine bak', N'Dünkü banka hareketlerini göster', 0);

-- Henüz hiç özelliği olmayan, bir sağlayıcıyla eşleşen eklentiler
DECLARE @Seed TABLE (ExtensionId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY, ProviderCode NVARCHAR(50) NOT NULL);
INSERT INTO @Seed (ExtensionId, ProviderCode)
SELECT d.Id, MIN(p.ProviderCode)
FROM dbo.ExtensionDefinitions d
JOIN @Providers p
  ON LTRIM(RTRIM(d.Code)) = p.Alias
  OR REPLACE(LTRIM(RTRIM(ISNULL(d.Mention, N''))), N'@', N'') = p.Alias
WHERE NOT EXISTS (SELECT 1 FROM dbo.ExtensionChatFeatures x WHERE x.ExtensionId = d.Id)
GROUP BY d.Id;

INSERT INTO dbo.ExtensionChatFeatures (Id, ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), s.ExtensionId, f.Title, f.ExamplePrompt, f.IsAction, f.SortOrder, 1, @now, @now
FROM @Seed s
JOIN @Features f ON f.ProviderCode = s.ProviderCode;

UPDATE d
SET ChatSummary = sm.Summary,
    ChatNote = sm.Note
FROM dbo.ExtensionDefinitions d
JOIN @Seed s ON s.ExtensionId = d.Id
JOIN @Summaries sm ON sm.ProviderCode = s.ProviderCode
WHERE d.ChatSummary IS NULL AND d.ChatNote IS NULL;

COMMIT TRANSACTION;
GO

SELECT d.Name, d.Code, d.ChatSummary,
       (SELECT COUNT(*) FROM dbo.ExtensionChatFeatures f WHERE f.ExtensionId = d.Id) AS FeatureCount
FROM dbo.ExtensionDefinitions d
ORDER BY d.CategoryCode, d.Name;
GO
