-- ExtensionRequestLogs: AIMessageDbContext eşlemesine uygun güncel tablo.
-- Not: Entity'deki RowCount property'si "ResultCount" kolonuna eşlenir.

IF OBJECT_ID(N'dbo.ExtensionRequestLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExtensionRequestLogs
    (
        Id              UNIQUEIDENTIFIER NOT NULL,
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        UserId          UNIQUEIDENTIFIER NULL,
        ConversationId  UNIQUEIDENTIFIER NULL,
        ProviderCode    NVARCHAR(100)    NOT NULL,
        ToolName        NVARCHAR(150)    NOT NULL,
        RequestJson     NVARCHAR(MAX)    NULL,
        ResponseJson    NVARCHAR(MAX)    NULL,
        IsSuccess       BIT              NOT NULL,
        ErrorMessage    NVARCHAR(1000)   NULL,
        ResultCount     INT              NULL,
        DurationMs      BIGINT           NULL,
        CreatedDate     DATETIME2        NOT NULL,
        UpdatedDate     DATETIME2        NOT NULL,

        CONSTRAINT PK_ExtensionRequestLogs PRIMARY KEY (Id),
        CONSTRAINT FK_ExtensionRequestLogs_Companies
            FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id),
        CONSTRAINT FK_ExtensionRequestLogs_Users
            FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
        CONSTRAINT FK_ExtensionRequestLogs_Conversations
            FOREIGN KEY (ConversationId) REFERENCES dbo.Conversations(Id)
    );

    CREATE INDEX idx_ExtensionRequestLogs_CompanyId      ON dbo.ExtensionRequestLogs(CompanyId);
    CREATE INDEX idx_ExtensionRequestLogs_ConversationId ON dbo.ExtensionRequestLogs(ConversationId);
    CREATE INDEX idx_ExtensionRequestLogs_Provider_Tool  ON dbo.ExtensionRequestLogs(ProviderCode, ToolName);
    CREATE INDEX idx_ExtensionRequestLogs_CreatedDate    ON dbo.ExtensionRequestLogs(CreatedDate DESC);
    CREATE INDEX idx_ExtensionRequestLogs_IsSuccess      ON dbo.ExtensionRequestLogs(IsSuccess);
END
GO

-- Eski şemada kolon "RowCount" olarak oluşturulmuşsa EF eşlemesiyle uyumlu hale getir.
IF COL_LENGTH(N'dbo.ExtensionRequestLogs', N'RowCount') IS NOT NULL
   AND COL_LENGTH(N'dbo.ExtensionRequestLogs', N'ResultCount') IS NULL
BEGIN
    EXEC sp_rename N'dbo.ExtensionRequestLogs.RowCount', N'ResultCount', N'COLUMN';
END
GO
