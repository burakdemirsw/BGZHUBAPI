/*
    AI Sohbet: Ticimax'ta bir dönemin siparişlerindeki ürünleri toplama (ticimax_get_order_product_summary).

      - Okuma aracıdır: her ürün kaç siparişte, kaç adet geçiyor, hangi siparişlerde ("iptal edilen siparişlerde ortak
        ürün var mı", "en çok iade edilen ürün"). Açık eklenir (IsActive = 1, IsAllowedByDefault = 1), açılıştaki eşitleme
        de okuma araçlarını böyle ekler. Açıklama, parametre şeması ve sıra API açılışında koddan yazılır
        (ExtensionFunctionToolSyncHostedService).
      - Araç İzinleri'nde aracın müşteri dilindeki adı yazılır; ekrandan ad verilmişse dokunulmaz.
      - "Neler yapabilirim?" özelliği aktif eklenir (satış özetinin hemen arkasına). Aynı başlık varsa tekrar eklenmez.

    İdempotenttir; var olan kayıtların değerleri değiştirilmez. API'den önce ya da sonra çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSDATETIME();
    DECLARE @ToolName NVARCHAR(200) = N'ticimax_get_order_product_summary';
    DECLARE @DisplayName NVARCHAR(200) = N'Siparişlerdeki ürünleri topla (ortak ürün, en çok iptal / iade edilen)';
    DECLARE @FeatureTitle NVARCHAR(200) = N'Siparişlerdeki ürünler: ortak ürün, en çok iptal / iade edilen';

    DECLARE @Extensions TABLE (ExtensionId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY);
    INSERT INTO @Extensions (ExtensionId)
    SELECT d.Id
    FROM dbo.ExtensionDefinitions d
    WHERE LTRIM(RTRIM(d.Code)) = N'ticimax'
       OR REPLACE(LTRIM(RTRIM(ISNULL(d.Mention, N''))), N'@', N'') = N'ticimax';

    IF NOT EXISTS (SELECT 1 FROM @Extensions)
        THROW 50001, N'Ticimax eklenti tanımı bulunamadı.', 1;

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
    SELECT NEWID(), e.ExtensionId, NULL, @ToolName, @DisplayName, NULL, NULL, NULL, 1,
           30, ISNULL((SELECT MAX(x.SortOrder) FROM dbo.ExtensionFunctionTools x WHERE x.ExtensionId = e.ExtensionId AND x.CompanyId IS NULL), 0) + 1,
           @Now, @Now, N'READ', 1, @DisplayName
    FROM @Extensions e
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.ExtensionFunctionTools x
        WHERE x.ExtensionId = e.ExtensionId AND x.CompanyId IS NULL AND x.ToolName = @ToolName);

    -- 2) "Neler yapabilirim?" özelliği
    INSERT INTO dbo.ExtensionChatFeatures (Id, ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), e.ExtensionId, @FeatureTitle,
           N'Son 7 günde iptal edilen siparişlerde ortak ürün var mı?', 0, 125, 1, @Now, @Now
    FROM @Extensions e
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.ExtensionChatFeatures x
        WHERE x.ExtensionId = e.ExtensionId AND x.Title = @FeatureTitle);

    COMMIT TRANSACTION;

    SELECT t.ToolName, t.DisplayName, t.ToolType, t.IsActive, t.IsAllowedByDefault
    FROM dbo.ExtensionFunctionTools t
    JOIN @Extensions e ON e.ExtensionId = t.ExtensionId
    WHERE t.CompanyId IS NULL AND t.ToolName = @ToolName;

    SELECT f.Title, f.ExamplePrompt, f.IsAction, f.SortOrder, f.IsActive
    FROM dbo.ExtensionChatFeatures f
    JOIN @Extensions e ON e.ExtensionId = f.ExtensionId
    WHERE f.Title = @FeatureTitle;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
