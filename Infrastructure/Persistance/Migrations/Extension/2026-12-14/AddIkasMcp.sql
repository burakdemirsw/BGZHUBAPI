/*
    AI Sohbet'te İkas'ın bütün yönetim işlemleri (İkas MCP).

      - Bağlantı ayarı: mcp_token (İkas panelinden alınan MCP anahtarı; boş bırakılabilir, o zaman yalnız hazır araçlar çalışır).
      - Bağlantı tipi: İkas'a 'mcp' eklenir.
      - Araçlar: üç okuma aracı açık, ikas_run_api_change (değişiklik) kapalı eklenir (IsActive = 0, IsAllowedByDefault = 0):
        Sistem Yöneticisi Araç İzinleri'nden açar, ardından her şirket kendi iznini verir. Açıklama ve parametre şeması API
        açılışında koddan yazılır (ExtensionFunctionToolSyncHostedService).
      - "Neler yapabilirim?" özellikleri; değişiklik özelliği pasif eklenir, araç açılınca Eklenti Özellikleri'nden açılır.
        Bu özelliklerden biri bile varsa dokunulmaz (ekrandan silinen özellik tekrar çalıştırınca geri gelmez).

    İdempotenttir; var olan kayıtların değerleri değiştirilmez. API'den önce ya da sonra çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSDATETIME();

    -- Turkish_CI_AS: 'ikas' ile 'İkas' eşleşir
    DECLARE @ExtensionId UNIQUEIDENTIFIER = (
        SELECT TOP (1) Id
        FROM dbo.ExtensionDefinitions
        WHERE LTRIM(RTRIM(Code)) = N'ikas' OR REPLACE(LTRIM(RTRIM(ISNULL(Mention, N''))), N'@', N'') = N'ikas'
        ORDER BY CASE WHEN LTRIM(RTRIM(Code)) = N'ikas' THEN 0 ELSE 1 END);

    IF @ExtensionId IS NULL
        THROW 50001, N'İkas eklenti tanımı bulunamadı.', 1;

    -- 1) Bağlantı ayarı
    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @ExtensionId AND [Key] = N'mcp_token')
        INSERT INTO dbo.ExtensionSettingDefinitions
            (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
        SELECT NEWID(), @ExtensionId, N'mcp_token', N'connection', N'MCP Anahtarı', N'password', 0,
               N'İsteğe bağlı, mcp_ ile başlar', NULL,
               ISNULL((SELECT MAX(SortOrder) FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @ExtensionId), 0) + 1, 1, @Now, @Now;

    -- 2) Bağlantı tipi
    IF EXISTS (SELECT 1 FROM dbo.ExtensionTypes WHERE Code = N'mcp')
       AND NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitionTypes WHERE ExtensionId = @ExtensionId AND TypeCode = N'mcp')
        INSERT INTO dbo.ExtensionDefinitionTypes (Id, ExtensionId, TypeCode, CreatedDate, UpdatedDate)
        VALUES (NEWID(), @ExtensionId, N'mcp', @Now, @Now);

    -- 3) Araç kayıtları
    DECLARE @Tools TABLE (SortOrder INT NOT NULL, ToolName NVARCHAR(200) NOT NULL, DisplayName NVARCHAR(200) NOT NULL, IsWrite BIT NOT NULL);
    INSERT INTO @Tools (SortOrder, ToolName, DisplayName, IsWrite) VALUES
        (11, N'ikas_get_api_operations', N'Diğer İkas işlemlerini bul', 0),
        (12, N'ikas_get_api_schema', N'İkas işleminin ayrıntısına bak', 0),
        (13, N'ikas_get_api_data', N'Diğer bilgileri oku (terk edilmiş sepetler, sipariş kaynağı, ödeme hareketleri …)', 0),
        (14, N'ikas_run_api_change', N'Diğer değişiklikleri yap (ürün, kampanya, iptal, iade, müşteri …) - her biri onayınızla', 1);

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

    -- 4) "Neler yapabilirim?"
    DECLARE @Features TABLE (SortOrder INT NOT NULL, Title NVARCHAR(200) NOT NULL, ExamplePrompt NVARCHAR(500) NOT NULL, IsAction BIT NOT NULL);
    INSERT INTO @Features (SortOrder, Title, ExamplePrompt, IsAction) VALUES
        (200, N'Terk edilmiş sepetleri gör', N'Bugün terk edilen sepetleri müşterisi ve tutarıyla listele', 0),
        (210, N'Siparişin hangi reklamdan ya da siteden geldiğini gör', N'1001 numaralı sipariş hangi kaynaktan gelmiş?', 0),
        (220, N'Siparişin ödeme hareketlerini gör', N'1001 numaralı siparişin ödeme hareketlerini göster', 0),
        (230, N'Ürün aç ve düzenle, kampanya ve kupon oluştur, sipariş iptali ve iade yap', N'Ayakkabı kategorisine yüzde 10 indirim kampanyası oluştur', 1);

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionChatFeatures x JOIN @Features f ON f.Title = x.Title WHERE x.ExtensionId = @ExtensionId)
        INSERT INTO dbo.ExtensionChatFeatures (Id, ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive, CreatedDate, UpdatedDate)
        SELECT NEWID(), @ExtensionId, f.Title, f.ExamplePrompt, f.IsAction, f.SortOrder, CASE WHEN f.IsAction = 1 THEN 0 ELSE 1 END, @Now, @Now
        FROM @Features f;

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
