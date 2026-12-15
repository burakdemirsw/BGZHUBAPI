/*
    AI Sohbet'te soruya eklenen dosyalar ve resimler.

    dbo.AiChatAttachments  dosya başına tek satır. Dosya soru gönderilmeden yüklenir; gönderilene kadar ConversationId ve
                           MessageId boştur. Gönderilmeyen ekler bir gün sonra yeni yüklemede temizlenir. Dosyanın kendisi
                           dosya saklama klasöründedir (FileId), metni veritabanına yazılmaz.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiChatAttachments.Tables.sql, AiCostSchemaInstaller); API'nin
    bu sürümü tablo olmadan sohbet mesajlarını okuyamaz. Elle çalıştırmak da güvenlidir: tekrar çalıştırılabilir. Önkoşul
    yoktur. Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.AiChatAttachments', N'U') IS NULL
        CREATE TABLE dbo.AiChatAttachments
        (
            Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiChatAttachments PRIMARY KEY DEFAULT NEWID(),
            CompanyId      UNIQUEIDENTIFIER NOT NULL,
            UserId         UNIQUEIDENTIFIER NOT NULL,
            ConversationId UNIQUEIDENTIFIER NULL,
            MessageId      UNIQUEIDENTIFIER NULL,
            FileName       NVARCHAR(200)    NOT NULL,
            ContentType    VARCHAR(100)     NOT NULL,
            Kind           VARCHAR(20)      NOT NULL,
            FileSize       BIGINT           NOT NULL,
            FileId         NVARCHAR(500)    NOT NULL,
            Url            NVARCHAR(1000)   NOT NULL,
            PageCount      INT              NULL,
            LineCount      INT              NOT NULL CONSTRAINT DF_AiChatAttachments_LineCount DEFAULT 0,
            CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiChatAttachments_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiChatAttachments_UpdatedDate DEFAULT SYSUTCDATETIME()
        );

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AiChatAttachments') AND name = N'IX_AiChatAttachments_Conversation')
        CREATE INDEX IX_AiChatAttachments_Conversation ON dbo.AiChatAttachments (ConversationId, CreatedDate);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AiChatAttachments') AND name = N'IX_AiChatAttachments_User_Message')
        CREATE INDEX IX_AiChatAttachments_User_Message ON dbo.AiChatAttachments (UserId, MessageId);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
