/*
    AI Sohbet'ten giden mailler (2026-12-16)

    dbo.AiChatMails   cevabın altındaki "Mail ile gönder" düğmesiyle ya da sohbette AI'ya yazdırılarak (send_mail) giden
                      maillerin kaydı: alıcılar, konu, sonuç. Mailin metni saklanmaz. Şirketin 24 saatlik mail sınırı bu
                      tablo ile dbo.AiReportDeliveries birlikte sayılarak uygulanır.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiChatMails.Tables.sql, AiCostSchemaInstaller). Elle
    çalıştırmak da güvenlidir: tekrar çalıştırılabilir ve tek transaction içinde çalışır. Çalıştırma: sqlcmd -f 65001.
    GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.AiChatMails', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiChatMails
        (
            Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiChatMails PRIMARY KEY DEFAULT NEWID(),
            CompanyId      UNIQUEIDENTIFIER NOT NULL,
            UserId         UNIQUEIDENTIFIER NOT NULL,
            ConversationId UNIQUEIDENTIFIER NOT NULL,
            MessageId      UNIQUEIDENTIFIER NULL,
            Kind           NVARCHAR(20)     NOT NULL,
            Subject        NVARCHAR(200)    NOT NULL,
            Status         NVARCHAR(20)     NOT NULL,
            Recipients     NVARCHAR(3000)   NOT NULL,
            SentCount      INT              NOT NULL CONSTRAINT DF_AiChatMails_SentCount DEFAULT 0,
            HasAttachment  BIT              NOT NULL CONSTRAINT DF_AiChatMails_HasAttachment DEFAULT 0,
            ErrorMessage   NVARCHAR(500)    NULL,
            CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiChatMails_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_AiChatMails_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_AiChatMails_Company ON dbo.AiChatMails (CompanyId, CreatedDate) INCLUDE (SentCount);
        CREATE INDEX IX_AiChatMails_Conversation ON dbo.AiChatMails (ConversationId, CreatedDate);
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
