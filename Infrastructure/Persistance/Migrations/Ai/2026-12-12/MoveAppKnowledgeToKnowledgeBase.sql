/*
    Soru & Cevap ve E-Ticaret AI Asistanı'nın bilgi kayıtlarını ortak bilgi bankasına taşır (bir kerelik).

    dbo.MarketplaceQuestionKnowledgeTypes    -> dbo.KnowledgeBaseTypes: sistem tipleri (Bilgi, AI Talimatı) ortak sistem
                                                tiplerine (Bilgi, Talimat) eşlenir; diğer tipler aynı Id ile
                                                AppCode = MARKETPLACE_QUESTIONS olarak eklenir.
    dbo.MarketplaceQuestionKnowledgeSources  -> dbo.KnowledgeBaseEntries (AppCode = MARKETPLACE_QUESTIONS, aynı Id;
                                                konu, ürün kodu, AI önerisi korunur).
    dbo.StorefrontKnowledgeEntries           -> dbo.KnowledgeBaseEntries (AppCode = STOREFRONT_ASSISTANT, tip Bilgi).

    Eski tablolar silinmez (yedek); API onları artık okumaz. Taşınan tabloya MovedToKnowledgeBase genişletilmiş özelliği
    yazılır ve tablo bir daha taşınmaz: taşındıktan sonra yeni tabloda silinen kayıt geri gelmez. Eski API sürümü hâlâ
    çalışıyorsa (yayın öncesi) onun eski tabloya yazdığı kayıt taşınmaz.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: KnowledgeBase.AppMove.sql, AiCostSchemaInstaller;
    KnowledgeBase.Tables.sql'den sonra). Elle çalıştırmak da güvenlidir: tekrar çalıştırılabilir ve tek transaction
    içinde çalışır. Eski tablolar yoksa (yeni kurulum) hiçbir şey yapmaz. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @knowledgeTypeId UNIQUEIDENTIFIER =
        (SELECT TOP 1 Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'knowledge' ORDER BY SortOrder);
    DECLARE @instructionTypeId UNIQUEIDENTIFIER =
        (SELECT TOP 1 Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'instruction' ORDER BY SortOrder);

    -- ── Soru & Cevap ──
    IF @knowledgeTypeId IS NOT NULL AND @instructionTypeId IS NOT NULL
       AND OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeSources', N'U') IS NOT NULL
       AND OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeTypes', N'U') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM sys.extended_properties
                       WHERE class = 1 AND minor_id = 0 AND name = N'MovedToKnowledgeBase'
                         AND major_id = OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeSources'))
    BEGIN
        INSERT INTO dbo.KnowledgeBaseTypes (Id, AppCode, Name, Usage, Description, SortOrder, IsActive, IsSystem, CreatedDate, UpdatedDate)
        SELECT t.Id, N'MARKETPLACE_QUESTIONS', t.Name, t.Usage, t.Description, t.SortOrder, t.IsActive, 0, t.CreatedDate, t.UpdatedDate
        FROM dbo.MarketplaceQuestionKnowledgeTypes t
        WHERE t.IsSystem = 0
          AND NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseTypes k WHERE k.Id = t.Id)
          AND NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseTypes k
                          WHERE k.Name = t.Name AND (k.AppCode IS NULL OR k.AppCode = N'MARKETPLACE_QUESTIONS'));

        INSERT INTO dbo.KnowledgeBaseEntries
            (Id, AppCode, CompanyId, TypeId, ExtensionId, Title, Content, Condition, Category, ProductCode, IsAiSuggested,
             SortOrder, IsActive, CreatedDate, UpdatedDate)
        SELECT s.Id, N'MARKETPLACE_QUESTIONS', s.CompanyId,
               CASE
                   WHEN t.IsSystem = 1 AND t.Usage = N'instruction' THEN @instructionTypeId
                   WHEN t.IsSystem = 1 THEN @knowledgeTypeId
                   -- Adı ortak listedeki bir tiple çakıştığı için eklenmeyen tip: aynı ada sahip tipe bağlanır
                   ELSE ISNULL((SELECT TOP 1 k.Id FROM dbo.KnowledgeBaseTypes k WHERE k.Id = t.Id),
                               ISNULL((SELECT TOP 1 k.Id FROM dbo.KnowledgeBaseTypes k
                                       WHERE k.Name = t.Name AND (k.AppCode IS NULL OR k.AppCode = N'MARKETPLACE_QUESTIONS')),
                                      CASE WHEN t.Usage = N'instruction' THEN @instructionTypeId ELSE @knowledgeTypeId END))
               END,
               NULL, LEFT(s.Title, 200), LEFT(s.Content, 4000), NULL,
               NULLIF(s.Category, N''), s.ProductCode, s.IsAiSuggested, s.SortOrder, s.IsActive, s.CreatedDate, s.UpdatedDate
        FROM dbo.MarketplaceQuestionKnowledgeSources s
        JOIN dbo.MarketplaceQuestionKnowledgeTypes t ON t.Id = s.TypeId
        WHERE NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries e WHERE e.Id = s.Id);

        EXEC sys.sp_addextendedproperty
            @name = N'MovedToKnowledgeBase', @value = N'2026-12-12',
            @level0type = N'SCHEMA', @level0name = N'dbo',
            @level1type = N'TABLE', @level1name = N'MarketplaceQuestionKnowledgeSources';
    END

    -- ── E-Ticaret AI Asistanı ──
    IF @knowledgeTypeId IS NOT NULL
       AND OBJECT_ID(N'dbo.StorefrontKnowledgeEntries', N'U') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM sys.extended_properties
                       WHERE class = 1 AND minor_id = 0 AND name = N'MovedToKnowledgeBase'
                         AND major_id = OBJECT_ID(N'dbo.StorefrontKnowledgeEntries'))
    BEGIN
        INSERT INTO dbo.KnowledgeBaseEntries
            (Id, AppCode, CompanyId, TypeId, ExtensionId, Title, Content, Condition, Category, ProductCode, IsAiSuggested,
             SortOrder, IsActive, CreatedDate, UpdatedDate)
        SELECT s.Id, N'STOREFRONT_ASSISTANT', s.CompanyId, @knowledgeTypeId, NULL, LEFT(s.Title, 200), LEFT(s.Content, 4000),
               NULL, NULL, NULL, 0, s.SortOrder, s.IsActive, s.CreatedDate, s.UpdatedDate
        FROM dbo.StorefrontKnowledgeEntries s
        WHERE NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries e WHERE e.Id = s.Id);

        EXEC sys.sp_addextendedproperty
            @name = N'MovedToKnowledgeBase', @value = N'2026-12-12',
            @level0type = N'SCHEMA', @level0name = N'dbo',
            @level1type = N'TABLE', @level1name = N'StorefrontKnowledgeEntries';
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
