/*
    Eklenti bildirimi (webhook) şifresi yenilenince eskisi hemen geçersiz olmasın: değiştirilen her şifre 24 saat daha kabul
    edilir, sitedeki satırlar güncellenene kadar bildirim kesilmez.

      dbo.CompanyExtensionWebhookOldPasswords  değiştirilen şifrelerin SHA-256 özeti (hex), son geçerlilik anı ve sitenin onu
                                               en son ne zaman gönderdiği (UTC). Süresi dolanları API sonraki yenilemede
                                               siler; bildirim kimliği silinince kayıtları da silinir.

    API'den ÖNCE çalıştırılır. Kolon boyları Persistance/Context/AIMessageDbContext.cs ile aynıdır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.CompanyExtensionWebhookOldPasswords', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanyExtensionWebhookOldPasswords
    (
        Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanyExtensionWebhookOldPasswords PRIMARY KEY DEFAULT NEWID(),
        CompanyExtensionWebhookId UNIQUEIDENTIFIER NOT NULL,
        PasswordHash              NVARCHAR(64)     NOT NULL,
        ExpiresAt                 DATETIME2        NOT NULL,
        LastUsedDate              DATETIME2        NULL,
        CreatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CompanyExtensionWebhookOldPasswords_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CompanyExtensionWebhookOldPasswords_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_CompanyExtensionWebhookOldPasswords_Webhooks FOREIGN KEY (CompanyExtensionWebhookId)
            REFERENCES dbo.CompanyExtensionWebhooks (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_CompanyExtensionWebhookOldPasswords_Webhook_Expires
        ON dbo.CompanyExtensionWebhookOldPasswords (CompanyExtensionWebhookId, ExpiresAt);
END
GO
