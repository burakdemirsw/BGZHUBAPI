/*
    Şirketin OpenAI projesi ve API anahtarı (dbo.CompanyAiKeys, şirket başına tek satır).

    Şirketin AI istekleri bu anahtarla gider, harcama OpenAI'da proje (şirket) bazında ayrılır. Satır ya da anahtar yoksa,
    IsEnabled = 0 ise ortak anahtar (dbo.AiProviderSettings) kullanılır. EncryptedApiKey şifrelidir (API, Token:SecurityKey
    ile çözer); elle yazılmaz. Anahtar silinince satır kalır, yeniden açılınca aynı OpenAI projesi kullanılır.

    İdempotenttir. API açılırken de çalışır (gömülü: CompanyAiKeys.Tables.sql, AiCostSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur). Önkoşul: dbo.Companies.
*/
IF OBJECT_ID(N'dbo.CompanyAiKeys', N'U') IS NULL
    CREATE TABLE dbo.CompanyAiKeys
    (
        Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanyAiKeys PRIMARY KEY DEFAULT NEWID(),
        CompanyId        UNIQUEIDENTIFIER NOT NULL,
        OpenAiProjectId  NVARCHAR(100)    NOT NULL,
        ProjectName      NVARCHAR(200)    NOT NULL,
        ServiceAccountId NVARCHAR(100)    NULL,
        EncryptedApiKey  NVARCHAR(1000)   NULL,
        ApiKeyHint       NVARCHAR(10)     NULL,
        KeyCreatedDate   DATETIME2        NULL,
        IsEnabled        BIT              NOT NULL CONSTRAINT DF_CompanyAiKeys_IsEnabled DEFAULT 0,
        LastRejectedDate DATETIME2        NULL,
        CreatedDate      DATETIME2        NOT NULL CONSTRAINT DF_CompanyAiKeys_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_CompanyAiKeys_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_CompanyAiKeys_CompanyId UNIQUE (CompanyId),
        CONSTRAINT FK_CompanyAiKeys_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
