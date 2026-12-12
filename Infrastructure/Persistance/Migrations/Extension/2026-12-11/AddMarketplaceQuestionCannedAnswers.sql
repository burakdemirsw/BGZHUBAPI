/*
    Soru & Cevap Merkezi: hazır cevaplar (şirketin ortak listesi).

    dbo.MarketplaceQuestionCannedAnswers  Cevap alanında "/" + ShortCode yazılarak ya da listeden seçilerek cevaba eklenir.
                                          ShortCode şirket içinde tekildir (küçük harf, rakam, tire). Pasif kayıt önerilmez.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.MarketplaceQuestionCannedAnswers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionCannedAnswers
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionCannedAnswers PRIMARY KEY DEFAULT NEWID(),
        CompanyId    UNIQUEIDENTIFIER NOT NULL,
        Title        NVARCHAR(100)    NOT NULL,
        ShortCode    NVARCHAR(30)     NOT NULL,
        Content      NVARCHAR(2000)   NOT NULL,
        IsActive     BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionCannedAnswers_IsActive DEFAULT 1,
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionCannedAnswers_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionCannedAnswers_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_MarketplaceQuestionCannedAnswers_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_MarketplaceQuestionCannedAnswers_Company_ShortCode'
                 AND object_id = OBJECT_ID(N'dbo.MarketplaceQuestionCannedAnswers'))
    CREATE UNIQUE INDEX UQ_MarketplaceQuestionCannedAnswers_Company_ShortCode
        ON dbo.MarketplaceQuestionCannedAnswers (CompanyId, ShortCode);
GO
