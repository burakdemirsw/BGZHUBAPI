/*
    AI Sohbet Araç İzinleri: AI araçlarının (function tool) kaydı, tipi ve hangi şirkette kullanılabildiği.

      - dbo.ExtensionFunctionTools'a kolonlar:
          ToolType            READ (yalnız okur) / WRITE (karşı sistemde kaydı değiştirir). Koddan gelir: açıklamasında
                              "yazma işlemidir" geçen araç WRITE'tır; API açılışındaki eşitleme tipi günceller.
          IsAllowedByDefault  Kendi seçimini yapmamış şirkette araç açık mı.
          DisplayName         Araç İzinleri ekranında müşterinin diliyle görünen ad.
        Var olan IsActive = aracın bütün şirketler için açık olması (Sistem Yöneticisi).
      - dbo.CompanyExtensionToolPermissions: şirketin araç bazında kendi seçimi (IsAllowed).

    Sohbet bir aracı ancak kodda varsa, IsActive = 1 ise ve şirket izin verdiyse (şirketin seçimi, yoksa
    IsAllowedByDefault) kullanır.

    Araç kayıtları (@Tools, koddaki MarketplaceToolRouter araçlarıyla aynı liste): eklenti kodu ya da etiketi (@ olmadan)
    @Providers'taki adlardan biriyle eşleşen tanıma, kaydı olmayan araç eklenir. Açıklama ve parametre şeması API
    açılışında koddan doldurulur (ExtensionFunctionToolSyncHostedService); buradaki açıklama o ana kadar yer tutar.
      - Okuma araçları ve bu yapıdan önce de sohbette çalışan yazma araçları açık eklenir (IsOpen = 1).
      - Yeni eklenen, gerçek mağazada denenmemiş yazma araçları kapalı eklenir (IsOpen = 0: IsActive = 0,
        IsAllowedByDefault = 0): Sistem Yöneticisi açar, ardından her şirket kendi iznini verir.
      - Var olan kaydın IsActive / IsAllowedByDefault değerine dokunulmaz; tipi yazılır, görünen adı boşsa doldurulur.
    Bu listede olmayan, sonradan koda eklenen araç API açılışında kendiliğinden kaydedilir: okuma açık, yazma kapalı.
    Kapalı başlayan yazma aracının "Neler yapabilirim?" özelliği (dbo.ExtensionChatFeatures) de pasif yapılır.

    İdempotenttir; tekrar çalıştırılabilir (sonradan tanımlanan eklenti tekrar çalıştırınca araçlarını alır).
    API'den önce çalıştırılır (API yeni kolonları okur). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

-- 1) Araç tipi, varsayılan izin ve görünen ad
IF COL_LENGTH(N'dbo.ExtensionFunctionTools', N'ToolType') IS NULL
    ALTER TABLE dbo.ExtensionFunctionTools
        ADD ToolType NVARCHAR(20) NOT NULL CONSTRAINT DF_ExtensionFunctionTools_ToolType DEFAULT N'READ';
GO

IF COL_LENGTH(N'dbo.ExtensionFunctionTools', N'IsAllowedByDefault') IS NULL
    ALTER TABLE dbo.ExtensionFunctionTools
        ADD IsAllowedByDefault BIT NOT NULL CONSTRAINT DF_ExtensionFunctionTools_IsAllowedByDefault DEFAULT 1;
GO

IF COL_LENGTH(N'dbo.ExtensionFunctionTools', N'DisplayName') IS NULL
    ALTER TABLE dbo.ExtensionFunctionTools ADD DisplayName NVARCHAR(200) NULL;
GO

-- 2) Şirketin araç izni
IF OBJECT_ID(N'dbo.CompanyExtensionToolPermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanyExtensionToolPermissions
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanyExtensionToolPermissions PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ExtensionFunctionToolId UNIQUEIDENTIFIER NOT NULL,
        IsAllowed               BIT              NOT NULL,
        CreatedDate             DATETIME2        NOT NULL CONSTRAINT DF_CompanyExtensionToolPermissions_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate             DATETIME2        NOT NULL CONSTRAINT DF_CompanyExtensionToolPermissions_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT FK_CompanyExtensionToolPermissions_Companies
            FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id) ON DELETE CASCADE,
        CONSTRAINT FK_CompanyExtensionToolPermissions_ExtensionFunctionTools
            FOREIGN KEY (ExtensionFunctionToolId) REFERENCES dbo.ExtensionFunctionTools(Id) ON DELETE CASCADE
    );

    CREATE UNIQUE INDEX UX_CompanyExtensionToolPermissions_CompanyId_ToolId
        ON dbo.CompanyExtensionToolPermissions(CompanyId, ExtensionFunctionToolId);
END
GO

-- 3) Araç kayıtları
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
    (N'trendyolefaturam', N'trendyolefaturam'), (N'trendyolefaturam', N'trendyol e-faturam'), (N'trendyolefaturam', N'efaturam');

-- IsWrite: yazma aracı. IsOpen: kayıt açılırken açık mı (yalnız yeni yazma araçları 0).
DECLARE @Tools TABLE (ProviderCode NVARCHAR(50) NOT NULL, SortOrder INT NOT NULL, ToolName NVARCHAR(200) NOT NULL,
                      DisplayName NVARCHAR(200) NOT NULL, IsWrite BIT NOT NULL, IsOpen BIT NOT NULL);
INSERT INTO @Tools (ProviderCode, SortOrder, ToolName, DisplayName, IsWrite, IsOpen) VALUES
    (N'ticimax', 0, N'ticimax_get_order_by_order_id', N'Siparişi kayıt numarasıyla getir', 0, 1),
    (N'ticimax', 1, N'ticimax_get_order_by_order_number', N'Sipariş numarasıyla sipariş bul', 0, 1),
    (N'ticimax', 2, N'ticimax_get_products', N'Ürünleri varyant, stok ve fiyatlarıyla listele', 0, 1),
    (N'ticimax', 3, N'ticimax_get_stocks', N'Barkod ya da ürün koduyla stok sorgula', 0, 1),
    (N'ticimax', 4, N'ticimax_get_orders', N'Siparişleri tarihe, duruma ve müşteriye göre listele', 0, 1),
    (N'ticimax', 5, N'ticimax_get_sales_summary', N'Satış özeti (ciro, sipariş adedi, en çok satanlar)', 0, 1),
    (N'ticimax', 6, N'ticimax_get_order_status_history', N'Siparişin durum geçmişini gör', 0, 1),
    (N'ticimax', 7, N'ticimax_get_customers', N'Müşteri ara', 0, 1),
    (N'ticimax', 8, N'ticimax_get_refund_payments', N'İptal ve iade geri ödemelerini listele', 0, 1),
    (N'ticimax', 9, N'ticimax_get_failed_payments', N'Hata alan ödemeleri listele', 0, 1),
    (N'ticimax', 10, N'ticimax_get_product_reviews', N'Ürün yorumlarını gör', 0, 1),
    (N'ticimax', 11, N'ticimax_get_gift_voucher', N'Hediye çeki sorgula', 0, 1),
    (N'ticimax', 12, N'ticimax_get_products_by_date', N'Yeni eklenen ve değişen ürünleri listele', 0, 1),
    (N'ticimax', 13, N'ticimax_update_order_status', N'Sipariş durumunu ve kargo takip numarasını güncelle', 1, 0),
    (N'ticimax', 14, N'ticimax_update_stock', N'Stok güncelle', 1, 0),
    (N'ikas', 0, N'ikas_get_orders', N'Siparişleri listele ve durumuna göre süz', 0, 1),
    (N'ikas', 1, N'ikas_get_products', N'Ürün ara (varyant, fiyat, depo stoğu)', 0, 1),
    (N'ikas', 2, N'ikas_get_stocks', N'Barkod ya da ürün koduyla depo bazında stok sorgula', 0, 1),
    (N'ikas', 3, N'ikas_get_sales_summary', N'Satış özeti (ciro, sipariş adedi, en çok satanlar)', 0, 1),
    (N'ikas', 4, N'ikas_get_customers', N'Müşteri ara', 0, 1),
    (N'ikas', 5, N'ikas_get_stock_locations', N'Depo ve mağazaları listele', 0, 1),
    (N'ikas', 6, N'ikas_get_products_by_date', N'Son değişen ürünleri listele', 0, 1),
    (N'ikas', 7, N'ikas_update_stocks', N'Stok güncelle', 1, 0),
    (N'ikas', 8, N'ikas_update_prices', N'Satış ve indirimli fiyatı güncelle', 1, 0),
    (N'ikas', 9, N'ikas_fulfill_order', N'Siparişi kargoya ver', 1, 0),
    (N'ikas', 10, N'ikas_update_package_status', N'Paketin durumunu ve kargo takip bilgisini güncelle', 1, 0),
    (N'hepsiburada', 0, N'hepsiburada_get_orders', N'Sipariş sorgula', 0, 1),
    (N'hepsiburada', 1, N'hepsiburada_get_customer_questions', N'Müşteri sorularını listele', 0, 1),
    (N'hepsiburada', 2, N'hepsiburada_answer_customer_question', N'Müşteri sorusunu cevapla', 1, 1),
    (N'hepsiburada', 3, N'hepsiburada_get_customer_question_counts', N'Soruların durumlara göre sayısını gör', 0, 1),
    (N'hepsiburada', 4, N'hepsiburada_get_order_list', N'Siparişleri tarihe göre listele', 0, 1),
    (N'hepsiburada', 5, N'hepsiburada_get_products', N'Ürünleri listele', 0, 1),
    (N'hepsiburada', 6, N'hepsiburada_get_ordered_products', N'Sipariş alan ürünleri listele', 0, 1),
    (N'hepsiburada', 7, N'hepsiburada_get_listings', N'Satış kayıtlarını listele (fiyat, stok, satış durumu)', 0, 1),
    (N'hepsiburada', 8, N'hepsiburada_get_product_stock', N'Barkod ya da ürün koduyla stok ve fiyat sorgula', 0, 1),
    (N'hepsiburada', 9, N'hepsiburada_update_stock', N'Stok güncelle', 1, 0),
    (N'hepsiburada', 10, N'hepsiburada_get_stock_upload_result', N'Stok güncellemesinin sonucunu kontrol et', 0, 1),
    (N'hepsiburada', 11, N'hepsiburada_get_customers', N'Siparişlerden müşteri bul', 0, 1),
    (N'shopify', 0, N'shopify_get_orders', N'Siparişin detayını getir', 0, 1),
    (N'shopify', 1, N'shopify_get_order_list', N'Siparişleri tarihe, ödeme ve kargo durumuna göre listele', 0, 1),
    (N'shopify', 2, N'shopify_get_products', N'Ürün ara ve listele', 0, 1),
    (N'shopify', 3, N'shopify_get_products_by_date', N'Yeni eklenen ve değişen ürünleri listele', 0, 1),
    (N'shopify', 4, N'shopify_get_stock', N'Barkod ya da ürün koduyla depo bazında stok sorgula', 0, 1),
    (N'shopify', 5, N'shopify_get_customers', N'Müşteri ara', 0, 1),
    (N'trendyol', 0, N'trendyol_get_orders', N'Siparişleri listele', 0, 1),
    (N'trendyol', 1, N'trendyol_get_orders_by_date', N'Siparişleri tarih aralığına göre listele', 0, 1),
    (N'trendyol', 2, N'trendyol_get_order_by_order_number', N'Sipariş numarasıyla sipariş bul', 0, 1),
    (N'trendyol', 3, N'trendyol_get_order_by_package_number', N'Paket numarasıyla sipariş bul', 0, 1),
    (N'trendyol', 4, N'trendyol_get_products_inventory', N'Ürünlerin stok ve fiyatını listele', 0, 1),
    (N'trendyol', 5, N'trendyol_update_price_and_inventory', N'Stok ve fiyat güncelle', 1, 1),
    (N'trendyol', 6, N'trendyol_get_batch_request_result', N'Stok ve fiyat güncellemesinin sonucunu kontrol et', 0, 1),
    (N'trendyol', 7, N'trendyol_get_product_by_barcode', N'Barkodla ürünün onay ve satış durumunu gör', 0, 1),
    (N'trendyol', 8, N'trendyol_get_customer_questions', N'Müşteri sorularını listele', 0, 1),
    (N'trendyol', 9, N'trendyol_answer_customer_question', N'Müşteri sorusunu cevapla', 1, 1),
    (N'trendyol', 10, N'trendyol_get_claims', N'İade taleplerini listele', 0, 1),
    (N'trendyol', 11, N'trendyol_approve_claim_items', N'İade talebini onayla', 1, 1),
    (N'trendyol', 12, N'trendyol_get_products', N'Ürünlerin komisyon, kilit ve satış durumunu listele', 0, 1),
    (N'trendyol', 13, N'trendyol_get_customers', N'Siparişlerden müşteri bul', 0, 1),
    (N'beymen', 0, N'beymen_get_orders', N'Siparişleri listele', 0, 1),
    (N'beymen', 1, N'beymen_get_customer_questions', N'Müşteri sorularını listele', 0, 1),
    (N'beymen', 2, N'beymen_answer_customer_question', N'Müşteri sorusunu cevapla', 1, 1),
    (N'beymen', 3, N'beymen_report_question_issue', N'Uygunsuz soruyu Beymen''e bildir', 1, 1),
    (N'beymen', 4, N'beymen_get_products', N'Ürünleri stok, fiyat ve durumuyla listele', 0, 1),
    (N'beymen', 5, N'beymen_get_ordered_products', N'Sipariş alan ürünleri listele', 0, 1),
    (N'beymen', 6, N'beymen_get_customers', N'Siparişlerden müşteri bul', 0, 1),
    (N'boyner', 0, N'boyner_get_orders', N'Siparişleri listele', 0, 1),
    (N'boyner', 1, N'boyner_get_product_stock', N'Barkod ya da ürün koduyla stok ve fiyat sorgula', 0, 1),
    (N'boyner', 2, N'boyner_get_products', N'Ürünleri stok ve fiyatlarıyla listele', 0, 1),
    (N'boyner', 3, N'boyner_get_batch_request_result', N'Stok ve fiyat güncellemesinin sonucunu kontrol et', 0, 1),
    (N'boyner', 4, N'boyner_get_products_by_date', N'Yeni eklenen ve değişen ürünleri listele', 0, 1),
    (N'boyner', 5, N'boyner_update_price_and_inventory', N'Stok ve fiyat güncelle', 1, 0),
    (N'boyner', 6, N'boyner_get_customers', N'Siparişlerden müşteri bul', 0, 1),
    (N'ideasoft', 0, N'ideasoft_get_orders', N'Siparişleri listele', 0, 1),
    (N'ideasoft', 1, N'ideasoft_get_customers', N'Müşteri ara', 0, 1),
    (N'ciceksepeti', 0, N'ciceksepeti_get_orders', N'Siparişleri listele', 0, 1),
    (N'ciceksepeti', 1, N'ciceksepeti_get_products', N'Ürünleri stok, fiyat ve durumuyla listele', 0, 1),
    (N'ciceksepeti', 2, N'ciceksepeti_update_price_and_stock', N'Stok ve fiyat güncelle', 1, 1),
    (N'ciceksepeti', 3, N'ciceksepeti_get_batch_status', N'Stok ve fiyat güncellemesinin sonucunu kontrol et', 0, 1),
    (N'ciceksepeti', 4, N'ciceksepeti_get_claims', N'İade ve değişim taleplerini listele', 0, 1),
    (N'ciceksepeti', 5, N'ciceksepeti_mark_refund_received', N'İade ürününün ulaştığını bildir', 1, 1),
    (N'ciceksepeti', 6, N'ciceksepeti_get_customer_questions', N'Ürün sorularını listele', 0, 1),
    (N'ciceksepeti', 7, N'ciceksepeti_answer_customer_question', N'Ürün sorusunu cevapla', 1, 1),
    (N'ciceksepeti', 8, N'ciceksepeti_get_question_actions', N'Soru cevaplama seçeneklerini gör', 0, 1),
    (N'ciceksepeti', 9, N'ciceksepeti_send_invoice', N'Faturayı müşteriye gönder', 1, 0),
    (N'n11', 0, N'n11_get_orders', N'Siparişleri listele', 0, 1),
    (N'n11', 1, N'n11_get_products', N'Ürünleri stok ve fiyatlarıyla listele', 0, 1),
    (N'n11', 2, N'n11_update_price_and_stock', N'Stok ve fiyat güncelle', 1, 1),
    (N'n11', 3, N'n11_get_task_detail', N'Stok ve fiyat güncellemesinin sonucunu kontrol et', 0, 1),
    (N'n11', 4, N'n11_search_categories', N'Kategori ara', 0, 1),
    (N'n11', 5, N'n11_get_customer_questions', N'Müşteri sorularını listele', 0, 1),
    (N'n11', 6, N'n11_get_customer_question_detail', N'Müşteri sorusunun detayını gör', 0, 1),
    (N'n11', 7, N'n11_answer_customer_question', N'Müşteri sorusunu cevapla', 1, 1),
    (N'n11', 8, N'n11_get_claims', N'İade taleplerini listele', 0, 1),
    (N'n11', 9, N'n11_get_claim_deny_reasons', N'İade ret nedenlerini gör', 0, 1),
    (N'n11', 10, N'n11_get_claim_pending_reasons', N'İade erteleme nedenlerini gör', 0, 1),
    (N'n11', 11, N'n11_approve_claim', N'İade talebini onayla', 1, 1),
    (N'n11', 12, N'n11_deny_claim', N'İade talebini reddet', 1, 1),
    (N'n11', 13, N'n11_pend_claim', N'İade talebini ertele', 1, 1),
    (N'n11', 14, N'n11_save_invoice_link', N'Siparişe fatura bağlantısı kaydet', 1, 1),
    (N'n11', 15, N'n11_save_n11faturam_invoice_link', N'n11faturam faturasını siparişe bağla', 1, 1),
    (N'modanisa', 0, N'modanisa_get_orders', N'Siparişleri listele', 0, 1),
    (N'modanisa', 1, N'modanisa_get_products', N'Gönderilen ürünleri ve durumlarını listele', 0, 1),
    (N'modanisa', 2, N'modanisa_update_price', N'Fiyat güncelle', 1, 1),
    (N'modanisa', 3, N'modanisa_update_stock', N'Stok güncelle', 1, 1),
    (N'idefix', 0, N'idefix_get_orders', N'Siparişleri listele', 0, 1),
    (N'idefix', 1, N'idefix_get_claims', N'İade taleplerini listele', 0, 1),
    (N'idefix', 2, N'idefix_get_products', N'Ürünleri stok ve fiyatlarıyla listele', 0, 1),
    (N'idefix', 3, N'idefix_update_price_and_inventory', N'Stok ve fiyat güncelle', 1, 1),
    (N'idefix', 4, N'idefix_get_inventory_result', N'Stok ve fiyat güncellemesinin sonucunu kontrol et', 0, 1),
    (N'idefix', 5, N'idefix_send_invoice_link', N'Siparişe fatura bağlantısı gönder', 1, 1),
    (N'idefix', 6, N'idefix_get_customer_questions', N'Ürün sorularını listele', 0, 1),
    (N'idefix', 7, N'idefix_get_customer_question', N'Ürün sorusunun detayını gör', 0, 1),
    (N'idefix', 8, N'idefix_answer_customer_question', N'Ürün sorusunu cevapla', 1, 1),
    (N'idefix', 9, N'idefix_get_order_questions', N'Sipariş sorularını listele', 0, 1),
    (N'idefix', 10, N'idefix_get_order_question', N'Sipariş sorusunun detayını gör', 0, 1),
    (N'idefix', 11, N'idefix_answer_order_question', N'Sipariş sorusunu cevapla', 1, 1),
    (N'dhlcargo', 0, N'dhl_get_package_status', N'Gönderinin durumunu sorgula', 0, 1),
    (N'hepsijetcargo', 0, N'hepsijet_get_tracking', N'Gönderinin durumunu sorgula', 0, 1),
    (N'yurticicargo', 0, N'yurtici_get_tracking', N'Gönderinin durumunu sorgula', 0, 1),
    (N'arascargo', 0, N'aras_get_tracking', N'Gönderinin durumunu sorgula', 0, 1),
    (N'suratcargo', 0, N'surat_get_tracking', N'Gönderinin durumunu sorgula', 0, 1),
    (N'trendyolefaturam', 0, N'trendyolefaturam_get_taxpayers', N'E-fatura mükellefi sorgula', 0, 1),
    (N'trendyolefaturam', 1, N'trendyolefaturam_get_earchive_status', N'E-arşiv faturanın durumunu gör', 0, 1),
    (N'trendyolefaturam', 2, N'trendyolefaturam_get_einvoice_status', N'E-faturanın durumunu gör', 0, 1),
    (N'trendyolefaturam', 3, N'trendyolefaturam_get_sent_reply', N'Alıcının e-faturaya verdiği yanıtı gör', 0, 1),
    (N'trendyolefaturam', 4, N'trendyolefaturam_cancel_earchive', N'E-arşiv faturayı iptal et', 1, 1),
    (N'trendyolefaturam', 5, N'trendyolefaturam_resend_einvoice', N'E-faturayı yeniden gönder', 1, 1);

-- Eklenti ↔ sağlayıcı
DECLARE @Extensions TABLE (ExtensionId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY, ProviderCode NVARCHAR(50) NOT NULL);
INSERT INTO @Extensions (ExtensionId, ProviderCode)
SELECT d.Id, MIN(p.ProviderCode)
FROM dbo.ExtensionDefinitions d
JOIN @Providers p
  ON LTRIM(RTRIM(d.Code)) = p.Alias
  OR REPLACE(LTRIM(RTRIM(ISNULL(d.Mention, N''))), N'@', N'') = p.Alias
GROUP BY d.Id;

-- Var olan kayıt: tip koddaki gibi, görünen ad boşsa doldurulur
UPDATE t
SET ToolType = CASE WHEN s.IsWrite = 1 THEN N'WRITE' ELSE N'READ' END,
    DisplayName = ISNULL(NULLIF(LTRIM(RTRIM(t.DisplayName)), N''), s.DisplayName),
    UpdatedDate = @now
FROM dbo.ExtensionFunctionTools t
JOIN @Extensions e ON e.ExtensionId = t.ExtensionId
JOIN @Tools s ON s.ProviderCode = e.ProviderCode AND s.ToolName = t.ToolName
WHERE t.CompanyId IS NULL
  AND (t.ToolType <> CASE WHEN s.IsWrite = 1 THEN N'WRITE' ELSE N'READ' END
       OR NULLIF(LTRIM(RTRIM(t.DisplayName)), N'') IS NULL);

-- Kaydı olmayan araç
INSERT INTO dbo.ExtensionFunctionTools
    (Id, ExtensionId, CompanyId, ToolName, ToolDescription, ParametersJson, SchemaJson, ExamplePrompt, IsActive,
     TimeoutSeconds, SortOrder, CreatedDate, UpdatedDate, ToolType, IsAllowedByDefault, DisplayName)
SELECT NEWID(), e.ExtensionId, NULL, s.ToolName, s.DisplayName, NULL, NULL, NULL, s.IsOpen,
       30, s.SortOrder, @now, @now, CASE WHEN s.IsWrite = 1 THEN N'WRITE' ELSE N'READ' END, s.IsOpen, s.DisplayName
FROM @Extensions e
JOIN @Tools s ON s.ProviderCode = e.ProviderCode
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.ExtensionFunctionTools x
    WHERE x.ExtensionId = e.ExtensionId AND x.CompanyId IS NULL AND x.ToolName = s.ToolName);

-- 4) Kapalı başlayan yazma aracının "Neler yapabilirim?" özelliği sohbet ekranında görünmez: araç açılana kadar pasif.
--    Yalnız ekrandan hiç değiştirilmemiş özellik pasif yapılır; araç açıldığında özellik Eklenti Özellikleri'nden açılır.
DECLARE @ToolFeatures TABLE (ProviderCode NVARCHAR(50) NOT NULL, ToolName NVARCHAR(200) NOT NULL, FeatureTitle NVARCHAR(200) NOT NULL);
INSERT INTO @ToolFeatures (ProviderCode, ToolName, FeatureTitle) VALUES
    (N'ticimax', N'ticimax_update_order_status', N'Sipariş durumunu ve kargo takip numarasını güncelle'),
    (N'ticimax', N'ticimax_update_stock', N'Stok güncelle'),
    (N'ikas', N'ikas_fulfill_order', N'Siparişi kargoya ver, takip bilgisini yaz'),
    (N'ikas', N'ikas_update_package_status', N'Paketin durumunu değiştir (kargoya hazır, teslim edildi …)'),
    (N'ikas', N'ikas_update_stocks', N'Depo bazında stok güncelle'),
    (N'ikas', N'ikas_update_prices', N'Satış ve indirimli fiyatı güncelle'),
    (N'hepsiburada', N'hepsiburada_update_stock', N'Stok güncelle, sonucunu kontrol et'),
    (N'boyner', N'boyner_update_price_and_inventory', N'Stok ve fiyat güncelle, sonucunu kontrol et'),
    (N'ciceksepeti', N'ciceksepeti_send_invoice', N'Müşteriye fatura gönder');

UPDATE f
SET IsActive = 0,
    UpdatedDate = @now
FROM dbo.ExtensionChatFeatures f
JOIN @Extensions e ON e.ExtensionId = f.ExtensionId
JOIN @ToolFeatures tf ON tf.ProviderCode = e.ProviderCode AND tf.FeatureTitle = f.Title
JOIN dbo.ExtensionFunctionTools t ON t.ExtensionId = f.ExtensionId AND t.CompanyId IS NULL AND t.ToolName = tf.ToolName
WHERE f.IsActive = 1
  AND f.UpdatedDate = f.CreatedDate
  AND t.IsActive = 0;

COMMIT TRANSACTION;
GO

SELECT d.Name,
       COUNT(*) AS ToolCount,
       SUM(CASE WHEN t.ToolType = N'WRITE' THEN 1 ELSE 0 END) AS WriteCount,
       SUM(CASE WHEN t.IsActive = 0 THEN 1 ELSE 0 END) AS ClosedCount
FROM dbo.ExtensionFunctionTools t
JOIN dbo.ExtensionDefinitions d ON d.Id = t.ExtensionId
WHERE t.CompanyId IS NULL
GROUP BY d.Name
ORDER BY d.Name;
GO
