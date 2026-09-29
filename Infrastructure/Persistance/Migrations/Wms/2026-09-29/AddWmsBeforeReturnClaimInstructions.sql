/*
    WmsBeforeReturnClaimInstructions: iade talebi açılmadan önce müşteriye gösterilen maddeler.

    Şirket kendi maddelerini sırasıyla girer (kargo koşulları, paketleme kuralları, süre sınırı ...);
    metin kodda tutulmaz.

    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsBeforeReturnClaimInstructions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBeforeReturnClaimInstructions
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBeforeReturnClaimInstructions PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        SortOrder               INT              NOT NULL,
        Content                 NVARCHAR(1000)   NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBeforeReturnClaimInstructions_SortOrder UNIQUE (CompanyId, SortOrder),
        CONSTRAINT FK_WmsBeforeReturnClaimInstructions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsBeforeReturnClaimInstructions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsBeforeReturnClaimInstructions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO
