/*
    AI Sohbet: Trendyol siparişine fatura linki gönderme (trendyol_send_invoice_link, Trendyol sendInvoiceLink).

      - Araç yazma aracıdır ve onay kapısından geçer: ilk çağrı paketi kontrol edip özet gösterir, link kullanıcı onaylayınca
        gönderilir. Kapalı eklenir (IsActive = 0, IsAllowedByDefault = 0): Sistem Yöneticisi denedikten sonra Araç
        İzinleri'nden açar, ardından her şirket kendi iznini verir. Açıklama, parametre şeması ve sıra API açılışında koddan
        yazılır (ExtensionFunctionToolSyncHostedService).
      - Araç İzinleri'nde aracın müşteri dilindeki adı yazılır; ekrandan ad verilmişse dokunulmaz.
      - "Neler yapabilirim?" özelliği pasif eklenir, araç açılınca Eklenti Özellikleri'nden açılır. Aynı başlık varsa
        tekrar eklenmez.

    İdempotenttir; var olan kayıtların değerleri değiştirilmez. API'den önce ya da sonra çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSDATETIME();
    DECLARE @ToolName NVARCHAR(200) = N'trendyol_send_invoice_link';
    DECLARE @DisplayName NVARCHAR(200) = N'Siparişin faturasını müşteriye gönder (fatura linki) - her biri onayınızla';
    DECLARE @FeatureTitle NVARCHAR(200) = N'Siparişin faturasını müşteriye gönder';

    DECLARE @Extensions TABLE (ExtensionId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY);
    INSERT INTO @Extensions (ExtensionId)
    SELECT d.Id
    FROM dbo.ExtensionDefinitions d
    WHERE LTRIM(RTRIM(d.Code)) = N'trendyol'
       OR REPLACE(LTRIM(RTRIM(ISNULL(d.Mention, N''))), N'@', N'') = N'trendyol';

    IF NOT EXISTS (SELECT 1 FROM @Extensions)
        THROW 50001, N'Trendyol eklenti tanımı bulunamadı.', 1;

    -- 1) Araç kaydı: API scriptten önce açıldıysa kayıt vardır, yalnız görünen adı boştur
    UPDATE t
    SET DisplayName = @DisplayName, UpdatedDate = @Now
    FROM dbo.ExtensionFunctionTools t
    JOIN @Extensions e ON e.ExtensionId = t.ExtensionId
    WHERE t.CompanyId IS NULL
      AND t.ToolName = @ToolName
      AND NULLIF(LTRIM(RTRIM(t.DisplayName)), N'') IS NULL;

    INSERT INTO dbo.ExtensionFunctionTools
        (Id, ExtensionId, CompanyId, ToolName, ToolDescription, ParametersJson, SchemaJson, ExamplePrompt, IsActive,
         TimeoutSeconds, SortOrder, CreatedDate, UpdatedDate, ToolType, IsAllowedByDefault, DisplayName)
    SELECT NEWID(), e.ExtensionId, NULL, @ToolName, @DisplayName, NULL, NULL, NULL, 0,
           30, ISNULL((SELECT MAX(x.SortOrder) FROM dbo.ExtensionFunctionTools x WHERE x.ExtensionId = e.ExtensionId AND x.CompanyId IS NULL), 0) + 1,
           @Now, @Now, N'WRITE', 0, @DisplayName
    FROM @Extensions e
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.ExtensionFunctionTools x
        WHERE x.ExtensionId = e.ExtensionId AND x.CompanyId IS NULL AND x.ToolName = @ToolName);

    -- 2) "Neler yapabilirim?" özelliği (araç kapalıyken pasif)
    INSERT INTO dbo.ExtensionChatFeatures (Id, ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), e.ExtensionId, @FeatureTitle,
           N'123456789 numaralı siparişin faturasını gönder: https://firmaniz.com/faturalar/123456789.pdf', 1, 100, 0, @Now, @Now
    FROM @Extensions e
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.ExtensionChatFeatures x
        WHERE x.ExtensionId = e.ExtensionId AND x.Title = @FeatureTitle);

    COMMIT TRANSACTION;

    SELECT t.ToolName, t.DisplayName, t.ToolType, t.IsActive, t.IsAllowedByDefault
    FROM dbo.ExtensionFunctionTools t
    JOIN @Extensions e ON e.ExtensionId = t.ExtensionId
    WHERE t.CompanyId IS NULL AND t.ToolName = @ToolName;

    SELECT f.Title, f.IsAction, f.SortOrder, f.IsActive
    FROM dbo.ExtensionChatFeatures f
    JOIN @Extensions e ON e.ExtensionId = f.ExtensionId
    WHERE f.Title = @FeatureTitle;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
