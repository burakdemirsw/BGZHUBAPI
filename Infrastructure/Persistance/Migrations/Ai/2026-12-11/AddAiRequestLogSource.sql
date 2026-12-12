/*
    dbo.AiRequestLogs'a isteğin kaynağı eklenir; şirket bazlı AI kullanımı ekrana göre ayrılır.
      - Source         : isteği başlatan ekran / iş (Ai.Application.Services.AiRequestSources)
                           ai-chat         AI Sohbet
                           mq-draft        Soru & Cevap Merkezi, kullanıcının istediği taslak
                           mq-auto-answer  Soru & Cevap Merkezi, otomatik cevaplama
                           mq-test         Soru & Cevap Merkezi, Test Alanı
                           mq-knowledge    Soru & Cevap Merkezi, bilgi kaynağı önerisi
      - SourceRecordId : kaynağın kaydı (mq-draft / mq-auto-answer'da pazaryeri sorusu); AI Sohbet'te boş.

    Eski kayıtlar: konuşması olan loglar 'ai-chat' olarak işaretlenir (yalnız AI Sohbet konuşmayla loglar);
    eski Soru & Cevap logları ayırt edilemediği için Source boş kalır.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiRequestLogSource.Tables.sql, AiCostSchemaInstaller);
    API'nin bu sürümü kolonlar olmadan AiRequestLogs'a yazamaz. Elle çalıştırmak da güvenlidir: tekrar
    çalıştırılabilir ve tek transaction içinde çalışır. Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.AiRequestLogs', N'Source') IS NULL
        ALTER TABLE dbo.AiRequestLogs ADD Source NVARCHAR(50) NULL;

    IF COL_LENGTH(N'dbo.AiRequestLogs', N'SourceRecordId') IS NULL
        ALTER TABLE dbo.AiRequestLogs ADD SourceRecordId UNIQUEIDENTIFIER NULL;

    -- Yeni kolon aynı batch'te derlenemediği için dinamik SQL
    EXEC (N'UPDATE dbo.AiRequestLogs SET Source = N''ai-chat'' WHERE Source IS NULL AND ConversationId IS NOT NULL;');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
