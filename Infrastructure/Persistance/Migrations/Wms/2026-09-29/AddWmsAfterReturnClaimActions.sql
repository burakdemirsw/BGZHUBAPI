/*
    WmsAfterReturnActions: iade paketi teslim alındığında yapılacak işlem (müşterinin iade talebinde seçtiği).

    Şirket kendi seçeneklerini kodu ve açıklamasıyla tanımlar; ayrı açıklama tablosu yoktur.
    WmsReturnClaims.AfterReturnActionCode bu tabloya (CompanyId, ActionCode) ikilisiyle FK verir.

    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

DECLARE @CheckUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

IF @CheckUserId IS NULL
BEGIN
    RAISERROR(N'dbo.Users bos; once kullanici olusturulmali.', 16, 1);
    SET NOEXEC ON;
END
GO

-- İade paketi teslim alınınca yapılacak işlem (müşterinin iade talebinde seçtiği).
IF OBJECT_ID(N'dbo.WmsAfterReturnActions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsAfterReturnActions
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsAfterReturnActions PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ActionCode                  NVARCHAR(10)     NOT NULL,
        ActionDescription           NVARCHAR(200)    NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsAfterReturnActions_ActionCode UNIQUE (CompanyId, ActionCode),
        CONSTRAINT FK_WmsAfterReturnActions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsAfterReturnActions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsAfterReturnActions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Önceki sürümde ayrı açıklama tablosu vardı; kaldırıldı.
IF OBJECT_ID(N'dbo.WmsAfterReturnActionDesc', N'U') IS NOT NULL
    DROP TABLE dbo.WmsAfterReturnActionDesc;
GO

DECLARE @ActionUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

MERGE dbo.WmsAfterReturnActions AS target
USING (
    SELECT c.Id AS CompanyId, a.ActionCode, a.ActionDescription, a.SortOrder
    FROM dbo.Companies AS c
    CROSS JOIN (VALUES
        (N'REFUND',   N'Kredi kartıma para iadesi yapılmasını istiyorum.',  10),
        (N'GIFTCARD', N'Hediye çeki / mağaza puanı olarak iade edilsin.',   20),
        (N'EXCHANGE', N'Ürünü farklı bir beden ile değiştirmek istiyorum.', 30)
    ) AS a(ActionCode, ActionDescription, SortOrder)
) AS source
ON target.CompanyId = source.CompanyId AND target.ActionCode = source.ActionCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CompanyId, ActionCode, ActionDescription, SortOrder)
    VALUES (NEWID(), @ActionUserId, @ActionUserId, source.CompanyId, source.ActionCode,
            source.ActionDescription, source.SortOrder);
GO

SET NOEXEC OFF;
GO
