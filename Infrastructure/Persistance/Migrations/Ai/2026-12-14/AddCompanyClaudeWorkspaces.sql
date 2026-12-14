/*
    Şirketin Claude (Anthropic) çalışma alanı (dbo.CompanyClaudeWorkspaces, şirket başına tek satır).

    Şirketin Claude istekleri kuruluş anahtarıyla (AnthropicAdmin:ApiKey) bu alanın adına gider, harcama Claude'da alan
    (şirket) bazında ayrılır. Satır yoksa ya da IsEnabled = 0 ise ortak anahtar (dbo.AiProviderSettings) kullanılır.

    İdempotenttir. API açılırken de çalışır (gömülü: CompanyClaudeWorkspaces.Tables.sql, AiCostSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur). Önkoşul: dbo.Companies.
*/
IF OBJECT_ID(N'dbo.CompanyClaudeWorkspaces', N'U') IS NULL
    CREATE TABLE dbo.CompanyClaudeWorkspaces
    (
        Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanyClaudeWorkspaces PRIMARY KEY DEFAULT NEWID(),
        CompanyId        UNIQUEIDENTIFIER NOT NULL,
        WorkspaceId      NVARCHAR(100)    NOT NULL,
        WorkspaceName    NVARCHAR(200)    NOT NULL,
        IsEnabled        BIT              NOT NULL CONSTRAINT DF_CompanyClaudeWorkspaces_IsEnabled DEFAULT 0,
        LastRejectedDate DATETIME2        NULL,
        CreatedDate      DATETIME2        NOT NULL CONSTRAINT DF_CompanyClaudeWorkspaces_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_CompanyClaudeWorkspaces_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_CompanyClaudeWorkspaces_CompanyId UNIQUE (CompanyId),
        CONSTRAINT FK_CompanyClaudeWorkspaces_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
