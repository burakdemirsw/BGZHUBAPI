/*
    Eklenti bildirimleri (webhook): adres api/integrations/{provider}/webhook/{resource}/{token}
    (ör. ticimax/webhook/order/…, ticimax/webhook/product/…).

      dbo.CompanyExtensionWebhooks  şirket bağlantısının (ör. Ticimax sitesi) bildirim kimliği; bağlantı başına tek kayıt.
                                    Token (adresteki gizli anahtar) ve UserName bütün şirketlerde tekil; şifrenin yalnız
                                    SHA-256 özeti (hex) tutulur. Bağlantı silinince kaydı da silinir.
      dbo.ExtensionWebhookEvents    gelen bildirimlerin kaydı (şifre ve kişisel bilgiler çıkarılmış veri). StatusCode:
                                    1 bir uygulama aldı, 2 alan uygulama yok (yalnız kaydedildi), 3 uygulamaya iletilemedi.
                                    30 günden eskileri API siler.

    Kolon boyları Persistance/Context/AIMessageDbContext.cs ile aynıdır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.CompanyExtensionWebhooks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanyExtensionWebhooks
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanyExtensionWebhooks PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        Token              NVARCHAR(64)     NOT NULL,
        UserName           NVARCHAR(50)     NOT NULL,
        PasswordHash       NVARCHAR(64)     NOT NULL,
        LastUpdatedUserId  UNIQUEIDENTIFIER NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_CompanyExtensionWebhooks_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_CompanyExtensionWebhooks_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_CompanyExtensionWebhooks_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_CompanyExtensionWebhooks_CompanyExtensions FOREIGN KEY (CompanyExtensionId)
            REFERENCES dbo.CompanyExtensions (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UQ_CompanyExtensionWebhooks_CompanyExtensionId ON dbo.CompanyExtensionWebhooks (CompanyExtensionId);
    CREATE UNIQUE INDEX UQ_CompanyExtensionWebhooks_Token ON dbo.CompanyExtensionWebhooks (Token);
    CREATE UNIQUE INDEX UQ_CompanyExtensionWebhooks_UserName ON dbo.CompanyExtensionWebhooks (UserName);
END
GO

IF OBJECT_ID(N'dbo.ExtensionWebhookEvents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExtensionWebhookEvents
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExtensionWebhookEvents PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ProviderCode       NVARCHAR(50)     NOT NULL,
        Resource           NVARCHAR(30)     NOT NULL,
        ExternalId         NVARCHAR(100)    NULL,
        Payload            NVARCHAR(4000)   NULL,
        StatusCode         TINYINT          NOT NULL,
        ResultMessage      NVARCHAR(1000)   NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_ExtensionWebhookEvents_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_ExtensionWebhookEvents_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_ExtensionWebhookEvents_Status CHECK (StatusCode IN (1, 2, 3)),
        CONSTRAINT FK_ExtensionWebhookEvents_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
    CREATE INDEX IX_ExtensionWebhookEvents_CompanyExtension_Created ON dbo.ExtensionWebhookEvents (CompanyExtensionId, CreatedDate);
    CREATE INDEX IX_ExtensionWebhookEvents_Created ON dbo.ExtensionWebhookEvents (CreatedDate);
END
GO
