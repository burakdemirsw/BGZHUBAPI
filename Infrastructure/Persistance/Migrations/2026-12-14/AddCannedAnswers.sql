/*
    Hazır cevaplar: bütün uygulamaların hazır cevapları tek tabloda, uygulama koduyla ayrılır.

      dbo.CannedAnswers   AppCode + CompanyId + ShortCode tekildir. Cevap alanında "/" + ShortCode yazılarak ya da listeden
                          seçilerek cevaba eklenir. Pasif kayıt önerilmez.

    Eski iki tablodaki kayıtlar aynı Id ile kopyalanır:
      dbo.MarketplaceQuestionCannedAnswers  -> AppCode = MARKETPLACE_QUESTIONS
      dbo.StorefrontQuickReplies            -> AppCode = STOREFRONT_ASSISTANT (hepsi aktif)

    Eski tablolar silinmez (yedek); API'nin bu sürümü onları okumaz. Kopyalanan son kaydın tarihi dbo.CannedAnswers'ın
    CopiedUntil genişletilmiş özelliğinde durur; script her çalıştığında yalnız ondan sonra yazılanları alır. Böylece yeni
    tabloda silinen kayıt geri gelmez, eski API sürümünün yayına kadar eski tablolara yazdıkları da kaybolmaz.

    İdempotenttir. API açılırken çalışır (gömülü: CannedAnswers.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.CannedAnswers', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.CannedAnswers
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CannedAnswers PRIMARY KEY DEFAULT NEWID(),
            AppCode      NVARCHAR(50)     NOT NULL,
            CompanyId    UNIQUEIDENTIFIER NOT NULL,
            Title        NVARCHAR(100)    NOT NULL,
            ShortCode    NVARCHAR(30)     NOT NULL,
            Content      NVARCHAR(2000)   NOT NULL,
            IsActive     BIT              NOT NULL CONSTRAINT DF_CannedAnswers_IsActive DEFAULT 1,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_CannedAnswers_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_CannedAnswers_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT FK_CannedAnswers_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
        );
        CREATE UNIQUE INDEX UX_CannedAnswers_Company_App_ShortCode ON dbo.CannedAnswers (CompanyId, AppCode, ShortCode);
    END

    -- ── Eski tablolardaki kayıtlar ──
    DECLARE @old TABLE
    (
        Id           UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        AppCode      NVARCHAR(50)     NOT NULL,
        CompanyId    UNIQUEIDENTIFIER NOT NULL,
        Title        NVARCHAR(100)    NOT NULL,
        ShortCode    NVARCHAR(30)     NOT NULL,
        Content      NVARCHAR(2000)   NOT NULL,
        IsActive     BIT              NOT NULL,
        CreatedDate  DATETIME2        NOT NULL,
        UpdatedDate  DATETIME2        NOT NULL
    );

    IF OBJECT_ID(N'dbo.MarketplaceQuestionCannedAnswers', N'U') IS NOT NULL
        INSERT INTO @old (Id, AppCode, CompanyId, Title, ShortCode, Content, IsActive, CreatedDate, UpdatedDate)
        SELECT Id, N'MARKETPLACE_QUESTIONS', CompanyId, Title, ShortCode, Content, IsActive, CreatedDate, UpdatedDate
        FROM dbo.MarketplaceQuestionCannedAnswers;

    IF OBJECT_ID(N'dbo.StorefrontQuickReplies', N'U') IS NOT NULL
        INSERT INTO @old (Id, AppCode, CompanyId, Title, ShortCode, Content, IsActive, CreatedDate, UpdatedDate)
        SELECT Id, N'STOREFRONT_ASSISTANT', CompanyId, Title, ShortCode, Content, 1, CreatedDate, UpdatedDate
        FROM dbo.StorefrontQuickReplies;

    DECLARE @copiedUntil DATETIME2 =
        (SELECT CONVERT(DATETIME2, CONVERT(NVARCHAR(40), value), 126)
         FROM sys.extended_properties
         WHERE class = 1 AND minor_id = 0 AND name = N'CopiedUntil' AND major_id = OBJECT_ID(N'dbo.CannedAnswers'));

    DELETE FROM @old WHERE UpdatedDate <= @copiedUntil;

    IF EXISTS (SELECT 1 FROM @old)
    BEGIN
        UPDATE c
        SET Title = o.Title, ShortCode = o.ShortCode, Content = o.Content, IsActive = o.IsActive, UpdatedDate = o.UpdatedDate
        FROM dbo.CannedAnswers c
        JOIN @old o ON o.Id = c.Id
        WHERE o.UpdatedDate > c.UpdatedDate
          AND NOT EXISTS (SELECT 1 FROM dbo.CannedAnswers x
                          WHERE x.CompanyId = o.CompanyId AND x.AppCode = o.AppCode AND x.ShortCode = o.ShortCode AND x.Id <> o.Id);

        INSERT INTO dbo.CannedAnswers (Id, AppCode, CompanyId, Title, ShortCode, Content, IsActive, CreatedDate, UpdatedDate)
        SELECT o.Id, o.AppCode, o.CompanyId, o.Title, o.ShortCode, o.Content, o.IsActive, o.CreatedDate, o.UpdatedDate
        FROM @old o
        WHERE NOT EXISTS (SELECT 1 FROM dbo.CannedAnswers c WHERE c.Id = o.Id)
          AND NOT EXISTS (SELECT 1 FROM dbo.CannedAnswers c
                          WHERE c.CompanyId = o.CompanyId AND c.AppCode = o.AppCode AND c.ShortCode = o.ShortCode)
          -- Eski hızlı yanıt tablosunda şirkete yabancı anahtar yoktu
          AND EXISTS (SELECT 1 FROM dbo.Companies company WHERE company.Id = o.CompanyId);

        DECLARE @until NVARCHAR(40) = (SELECT CONVERT(NVARCHAR(40), MAX(UpdatedDate), 126) FROM @old);
        IF @copiedUntil IS NULL
            EXEC sys.sp_addextendedproperty
                @name = N'CopiedUntil', @value = @until,
                @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'CannedAnswers';
        ELSE
            EXEC sys.sp_updateextendedproperty
                @name = N'CopiedUntil', @value = @until,
                @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'CannedAnswers';
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
