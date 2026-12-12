/*
    Yerine yeni yapı gelen eski tabloları kaldırır. Önkoşul: API'nin 1.0.0.25 ya da sonraki sürümü yayında olmalı
    (önceki sürümler Soru & Cevap bilgi kaynaklarını ve AI Sohbet asistanını bu tablolardan okur).

    Bilgi Bankası'na taşınan : MarketplaceQuestionKnowledgeSources, MarketplaceQuestionKnowledgeTypes,
                               StorefrontKnowledgeEntries (yerine KnowledgeBaseEntries, KnowledgeBaseTypes)
    AI Ayarları'na taşınan   : AiAssistants (yerine AiAppModelSettings)
    Ekranı kaldırılan        : AiKnowledge, AiKnowledgeTypes, Prompts, PromptAiAssistants, PromptTypes

    UserCompanies ve AiChatSettings burada silinmez: 1.0.0.25 ilkini kullanıcı silerken okur, ikincisini açılışta yeniden
    oluşturur. Onları DropUserCompaniesAndAiChatSettings.sql kaldırır.

    AiMessages / AiRequestLogs / AiToolGaps'taki AssistantId kolonları geçmiş kayıt olarak kalır; yalnız
    AiMessages'ın AiAssistants'a olan bağlantısı (FK) kaldırılır.

    Ortak bilgi bankası yoksa ya da eski bilgi kaynağı tablolarında yeni tabloya taşınmamış kayıt varsa hiçbir şeyi
    silmeden hata verir. Tekrar çalıştırılabilir, tek transaction içinde çalışır. Çalıştırma: sqlcmd -f 65001.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.KnowledgeBaseEntries', N'U') IS NULL OR OBJECT_ID(N'dbo.AiAppModelSettings', N'U') IS NULL
        THROW 51000, N'Yeni tablolar (KnowledgeBaseEntries, AiAppModelSettings) yok: önce API''nin yeni sürümü açılmalı.', 1;

    IF OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeSources', N'U') IS NOT NULL
    BEGIN
        -- Kayıt tarihleri UTC, tablonun oluşturma tarihi sunucu saatidir
        DECLARE @movedAt DATETIME2 =
        (
            SELECT DATEADD(MINUTE, DATEDIFF(MINUTE, GETDATE(), GETUTCDATE()), create_date)
            FROM sys.tables WHERE object_id = OBJECT_ID(N'dbo.KnowledgeBaseEntries')
        );

        IF EXISTS (SELECT 1 FROM dbo.MarketplaceQuestionKnowledgeSources WHERE CreatedDate > @movedAt OR UpdatedDate > @movedAt)
            THROW 51001, N'MarketplaceQuestionKnowledgeSources tablosuna taşımadan sonra yazılmış; kayıtlar önce KnowledgeBaseEntries''e alınmalı.', 1;
    END;

    -- Tablo yokken hata vermesin diye varlık kontrolü ayrı IF'tedir
    IF OBJECT_ID(N'dbo.StorefrontKnowledgeEntries', N'U') IS NOT NULL
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.StorefrontKnowledgeEntries s
                   WHERE NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries k WHERE k.Id = s.Id))
            THROW 51002, N'StorefrontKnowledgeEntries tablosunda taşınmamış kayıt var; kayıtlar önce KnowledgeBaseEntries''e alınmalı.', 1;
    END;

    DROP TABLE IF EXISTS dbo.MarketplaceQuestionKnowledgeSources;
    DROP TABLE IF EXISTS dbo.MarketplaceQuestionKnowledgeTypes;
    DROP TABLE IF EXISTS dbo.StorefrontKnowledgeEntries;

    DROP TABLE IF EXISTS dbo.PromptAiAssistants;
    DROP TABLE IF EXISTS dbo.Prompts;
    DROP TABLE IF EXISTS dbo.PromptTypes;
    DROP TABLE IF EXISTS dbo.AiKnowledge;
    DROP TABLE IF EXISTS dbo.AiKnowledgeTypes;

    IF OBJECT_ID(N'dbo.FK_AiMessages_AiAssistants', N'F') IS NOT NULL
        ALTER TABLE dbo.AiMessages DROP CONSTRAINT FK_AiMessages_AiAssistants;
    DROP TABLE IF EXISTS dbo.AiAssistants;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
