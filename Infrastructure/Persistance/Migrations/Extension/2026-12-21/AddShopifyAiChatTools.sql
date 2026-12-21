/*
    AI Sohbet'te Shopify, İkas'la aynı düzeyde: satış özeti, depolar, stok / fiyat değiştirme, siparişi kargoya verme, gönderiyi
    güncelleme ve Shopify'ın bütün yönetim işlemleri (Admin GraphQL: işlem listesi, şema, okuma, değişiklik).

      - Araçlar: okuma araçları açık; yazma araçları (stok, fiyat, kargoya verme, gönderi, shopify_run_api_change) kapalı eklenir
        (IsActive = 0, IsAllowedByDefault = 0): Sistem Yöneticisi Araç İzinleri'nden açar, ardından her şirket kendi iznini verir.
        Açıklama ve parametre şeması API açılışında koddan yazılır (ExtensionFunctionToolSyncHostedService); kodda olmayan araç
        sohbete çıkmaz, script API'den önce de çalıştırılabilir.
      - "Neler yapabilirim?" özellikleri; değişiklik özellikleri pasif eklenir, araç açılınca Eklenti Özellikleri'nden açılır.
        Bu özelliklerden biri bile varsa dokunulmaz (ekrandan silinen özellik tekrar çalıştırınca geri gelmez).
      - Shopify'ın sohbet özeti (ChatSummary) eski metniyle duruyorsa İkas'takiyle aynı kapsama getirilir.

    Yazma araçları için Shopify uygulamasında şu izinler gerekir: write_inventory (stok), write_products (fiyat),
    read_locations (depolar), read_merchant_managed_fulfillment_orders + write_merchant_managed_fulfillment_orders (kargoya
    verme), write_fulfillments (gönderinin kargo durumu).

    İdempotenttir; var olan kayıtların değerleri değiştirilmez. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSDATETIME();

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (
        SELECT TOP (1) Id
        FROM dbo.ExtensionDefinitions
        WHERE LTRIM(RTRIM(Code)) = N'shopify' OR REPLACE(LTRIM(RTRIM(ISNULL(Mention, N''))), N'@', N'') = N'shopify'
        ORDER BY CASE WHEN LTRIM(RTRIM(Code)) = N'shopify' THEN 0 ELSE 1 END);

    IF @ExtensionId IS NULL
        THROW 50001, N'Shopify eklenti tanımı bulunamadı.', 1;

    -- 1) Araç kayıtları
    DECLARE @Tools TABLE (SortOrder INT NOT NULL, ToolName NVARCHAR(200) NOT NULL, DisplayName NVARCHAR(200) NOT NULL, IsWrite BIT NOT NULL);
    INSERT INTO @Tools (SortOrder, ToolName, DisplayName, IsWrite) VALUES
        (6, N'shopify_get_sales_summary', N'Satış özeti (ciro, sipariş adedi, en çok satanlar)', 0),
        (7, N'shopify_get_stock_locations', N'Depo ve mağazaları listele', 0),
        (8, N'shopify_update_stocks', N'Stok güncelle', 1),
        (9, N'shopify_update_prices', N'Satış ve üstü çizili fiyatı güncelle', 1),
        (10, N'shopify_fulfill_order', N'Siparişi kargoya ver', 1),
        (11, N'shopify_update_fulfillment', N'Gönderinin kargo takip bilgisini ve durumunu güncelle', 1),
        (12, N'shopify_get_api_operations', N'Diğer Shopify işlemlerini bul', 0),
        (13, N'shopify_get_api_schema', N'Shopify işleminin ayrıntısına bak', 0),
        (14, N'shopify_get_api_data', N'Diğer bilgileri oku (koleksiyonlar, indirimler, taslak siparişler …)', 0),
        (15, N'shopify_run_api_change', N'Diğer değişiklikleri yap (ürün, indirim, iptal, iade, müşteri …) - her biri onayınızla', 1);

    -- API script'ten önce açıldıysa kayıt vardır, yalnız görünen adı boştur
    UPDATE t
    SET DisplayName = s.DisplayName, UpdatedDate = @Now
    FROM dbo.ExtensionFunctionTools t
    JOIN @Tools s ON s.ToolName = t.ToolName
    WHERE t.ExtensionId = @ExtensionId AND t.CompanyId IS NULL AND NULLIF(LTRIM(RTRIM(t.DisplayName)), N'') IS NULL;

    INSERT INTO dbo.ExtensionFunctionTools
        (Id, ExtensionId, CompanyId, ToolName, ToolDescription, ParametersJson, SchemaJson, ExamplePrompt, IsActive,
         TimeoutSeconds, SortOrder, CreatedDate, UpdatedDate, ToolType, IsAllowedByDefault, DisplayName)
    SELECT NEWID(), @ExtensionId, NULL, s.ToolName, s.DisplayName, NULL, NULL, NULL, CASE WHEN s.IsWrite = 1 THEN 0 ELSE 1 END,
           30, s.SortOrder, @Now, @Now, CASE WHEN s.IsWrite = 1 THEN N'WRITE' ELSE N'READ' END,
           CASE WHEN s.IsWrite = 1 THEN 0 ELSE 1 END, s.DisplayName
    FROM @Tools s
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.ExtensionFunctionTools x
        WHERE x.ExtensionId = @ExtensionId AND x.CompanyId IS NULL AND x.ToolName = s.ToolName);

    -- 2) "Neler yapabilirim?"
    DECLARE @Features TABLE (SortOrder INT NOT NULL, Title NVARCHAR(200) NOT NULL, ExamplePrompt NVARCHAR(500) NOT NULL, IsAction BIT NOT NULL);
    INSERT INTO @Features (SortOrder, Title, ExamplePrompt, IsAction) VALUES
        (160, N'Satış özeti: ciro, sipariş adedi, en çok satanlar', N'Bu ay ne kadar sattık, en çok satan ürünler neler?', 0),
        (170, N'Depo ve mağazaları listele', N'Hangi depolarımız var?', 0),
        (180, N'Siparişi kargoya ver, takip bilgisini yaz', N'1001 numaralı siparişi kargoya ver, takip numarası 1234567890', 1),
        (190, N'Gönderinin takip bilgisini ve kargodaki durumunu değiştir', N'1001 numaralı siparişin gönderisini teslim edildi yap', 1),
        (200, N'Depo bazında stok güncelle', N'8690000000000 barkodlu ürünün stoğunu 20 yap', 1),
        (210, N'Satış ve üstü çizili fiyatı güncelle', N'ABC123 kodlu ürünün fiyatını 499 TL yap, eski fiyatı üstü çizili görünsün', 1),
        (220, N'Koleksiyonları, indirim kodlarını ve taslak siparişleri gör', N'Aktif indirim kodlarını listele', 0),
        (230, N'Ürün aç ve düzenle, indirim oluştur, sipariş iptali ve iade yap', N'Yaz koleksiyonuna yüzde 10 indirim kodu oluştur', 1);

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionChatFeatures x JOIN @Features f ON f.Title = x.Title WHERE x.ExtensionId = @ExtensionId)
        INSERT INTO dbo.ExtensionChatFeatures (Id, ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive, CreatedDate, UpdatedDate)
        SELECT NEWID(), @ExtensionId, f.Title, f.ExamplePrompt, f.IsAction, f.SortOrder, CASE WHEN f.IsAction = 1 THEN 0 ELSE 1 END, @Now, @Now
        FROM @Features f;

    -- 3) Sohbet özeti (ekrandan değiştirildiyse dokunulmaz)
    UPDATE dbo.ExtensionDefinitions
    SET ChatSummary = N'Siparişler, satış özeti, müşteriler, ürünler; kargoya verme, stok ve fiyat güncelleme', UpdatedDate = @Now
    WHERE Id = @ExtensionId AND ChatSummary = N'Siparişler, ürünler, stok ve müşteriler';

    COMMIT TRANSACTION;

    SELECT t.ToolName, t.DisplayName, t.ToolType, t.IsActive, t.IsAllowedByDefault
    FROM dbo.ExtensionFunctionTools t
    WHERE t.ExtensionId = @ExtensionId AND t.CompanyId IS NULL
    ORDER BY t.SortOrder;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
