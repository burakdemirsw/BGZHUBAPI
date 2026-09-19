/*
    NebimMissingToolRequests kaldırılır; tool'ların yetersiz kaldığı tüm durumlar (tüm extension'lar) genel yapıda tutulur:
      - AiToolGapReasons: durum türü kataloğu. Code = Domain.Enums.AiToolGapReasonCode; IsActive = 0 olan tür kaydedilmez.
      - AiToolGaps:       kayıtlar (talep metni, tool adı/argümanları, hata, türe özgü ContextJson, çözüm takibi).

    Mevcut NebimMissingToolRequests kayıtları aynı Id ile, nebim extension'ına bağlanarak AiToolGaps'e taşınır;
    taşınamayan kayıt kalırsa eski tablo silinmez ve script geri alınır.

    Script tekrar çalıştırılabilir ve tek transaction içinde çalışır; hata olursa hiçbir değişiklik kalmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();

    -- ══════════════════════════════════════════════════════════════
    -- 1) YENİ TABLOLAR
    -- ══════════════════════════════════════════════════════════════

    IF OBJECT_ID(N'dbo.AiToolGapReasons', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiToolGapReasons
        (
            Id UNIQUEIDENTIFIER NOT NULL,
            Code NVARCHAR(100) NOT NULL,
            Name NVARCHAR(150) NOT NULL,
            Description NVARCHAR(500) NULL,
            IsActive BIT NOT NULL CONSTRAINT DF_AiToolGapReasons_IsActive DEFAULT(1),
            SortOrder INT NOT NULL CONSTRAINT DF_AiToolGapReasons_SortOrder DEFAULT(0),
            CreatedDate DATETIME2 NOT NULL,
            UpdatedDate DATETIME2 NOT NULL,
            CONSTRAINT PK_AiToolGapReasons PRIMARY KEY (Id)
        );

        CREATE UNIQUE INDEX UQ_AiToolGapReasons_Code ON dbo.AiToolGapReasons(Code);
    END;

    IF OBJECT_ID(N'dbo.AiToolGaps', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiToolGaps
        (
            Id UNIQUEIDENTIFIER NOT NULL,
            AiToolGapReasonId UNIQUEIDENTIFIER NOT NULL,
            CompanyId UNIQUEIDENTIFIER NOT NULL,
            ExtensionId UNIQUEIDENTIFIER NULL,
            ConversationId UNIQUEIDENTIFIER NOT NULL,
            UserMessageId UNIQUEIDENTIFIER NOT NULL,
            UserId UNIQUEIDENTIFIER NULL,
            AssistantId UNIQUEIDENTIFIER NULL,
            RequestText NVARCHAR(4000) NOT NULL,
            ToolName NVARCHAR(100) NULL,
            ToolArgumentsJson NVARCHAR(MAX) NULL,
            ErrorMessage NVARCHAR(2000) NULL,
            ContextJson NVARCHAR(MAX) NULL,
            IsResolved BIT NOT NULL CONSTRAINT DF_AiToolGaps_IsResolved DEFAULT(0),
            ResolvedDate DATETIME2 NULL,
            ResolutionNote NVARCHAR(2000) NULL,
            CreatedDate DATETIME2 NOT NULL,
            UpdatedDate DATETIME2 NOT NULL,
            CONSTRAINT PK_AiToolGaps PRIMARY KEY (Id),
            CONSTRAINT FK_AiToolGaps_AiToolGapReasons_AiToolGapReasonId FOREIGN KEY (AiToolGapReasonId)
                REFERENCES dbo.AiToolGapReasons(Id),
            -- Extension tanımı silinse de kayıt denetim izi olarak kalır.
            CONSTRAINT FK_AiToolGaps_ExtensionDefinitions_ExtensionId FOREIGN KEY (ExtensionId)
                REFERENCES dbo.ExtensionDefinitions(Id) ON DELETE SET NULL
        );

        CREATE INDEX IX_AiToolGaps_CompanyId_IsResolved_CreatedDate ON dbo.AiToolGaps(CompanyId, IsResolved, CreatedDate);
        CREATE INDEX IX_AiToolGaps_AiToolGapReasonId ON dbo.AiToolGaps(AiToolGapReasonId);
        CREATE INDEX IX_AiToolGaps_ConversationId ON dbo.AiToolGaps(ConversationId);
        CREATE INDEX IX_AiToolGaps_UserMessageId ON dbo.AiToolGaps(UserMessageId);
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 2) TÜR KATALOĞU
    -- ══════════════════════════════════════════════════════════════

    DECLARE @Reasons TABLE
    (
        Code NVARCHAR(100) COLLATE DATABASE_DEFAULT,
        Name NVARCHAR(150) COLLATE DATABASE_DEFAULT,
        Description NVARCHAR(500) COLLATE DATABASE_DEFAULT,
        IsActive BIT,
        SortOrder INT
    );

    INSERT INTO @Reasons VALUES
        (N'NoMatchingCategory',                N'Eşleşen kategori yok',      N'Nebim: veri talebi hiçbir sorgu kategorisiyle eşleşmedi.',                                        1, 1),
        (N'NoMatchingToolInMatchedCategories', N'Kategoride uygun tool yok', N'Nebim: kategori eşleşti ama kategoride talebi karşılayan tool yok.',                              1, 2),
        (N'ExtensionHasNoTools',               N'Extension''ın tool''u yok', N'Seçilen extension için hiç tool tanımlı değil.',                                                 1, 3),
        (N'ToolExecutionFailed',               N'Tool hata verdi',           N'Model tool çağırdı ama tool hata döndürdü.',                                                     1, 4),
        (N'ToolReturnedNoData',                N'Tool veri döndürmedi',      N'Tool başarılı çalıştı ama kayıt döndürmedi. Gürültülü olabileceği için varsayılan olarak kapalı.', 0, 5),
        (N'ToolRoundLimitReached',             N'Tool döngü limiti aşıldı',  N'Model → tool döngüsü tur limitini aştı; talep tamamlanamadı.',                                   1, 6);

    INSERT INTO dbo.AiToolGapReasons (Id, Code, Name, Description, IsActive, SortOrder, CreatedDate, UpdatedDate)
    SELECT NEWID(), r.Code, r.Name, r.Description, r.IsActive, r.SortOrder, @Now, @Now
    FROM @Reasons r
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiToolGapReasons x WHERE x.Code = r.Code);

    -- ══════════════════════════════════════════════════════════════
    -- 3) VERİ TAŞIMA + ESKİ TABLONUN KALDIRILMASI
    -- ══════════════════════════════════════════════════════════════

    IF OBJECT_ID(N'dbo.NebimMissingToolRequests', N'U') IS NOT NULL
    BEGIN
        DECLARE @NebimExtensionId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');

        -- Eski Nebim'e özgü kolonlar genel ContextJson'a toplanır.
        INSERT INTO dbo.AiToolGaps
            (Id, AiToolGapReasonId, CompanyId, ExtensionId, ConversationId, UserMessageId, UserId, AssistantId,
             RequestText, ToolName, ToolArgumentsJson, ErrorMessage, ContextJson,
             IsResolved, ResolvedDate, ResolutionNote, CreatedDate, UpdatedDate)
        SELECT n.Id, r.Id, n.CompanyId, @NebimExtensionId, n.ConversationId, n.UserMessageId, n.UserId, n.AssistantId,
               n.RequestText, NULL, NULL, NULL,
               N'{"matchedCategories":' + COALESCE(n.MatchedCategoryNamesJson, N'[]')
                   + N',"candidateTools":' + COALESCE(n.CandidateToolNamesJson, N'[]') + N'}',
               n.IsResolved, CASE WHEN n.IsResolved = 1 THEN n.UpdatedDate END, NULL, n.CreatedDate, n.UpdatedDate
        FROM dbo.NebimMissingToolRequests n
        INNER JOIN dbo.AiToolGapReasons r ON r.Code = n.ReasonCode
        WHERE NOT EXISTS (SELECT 1 FROM dbo.AiToolGaps g WHERE g.Id = n.Id);

        IF EXISTS (SELECT 1 FROM dbo.NebimMissingToolRequests n WHERE NOT EXISTS (SELECT 1 FROM dbo.AiToolGaps g WHERE g.Id = n.Id))
            THROW 50002, N'Bazı NebimMissingToolRequests kayıtları taşınamadı (bilinmeyen ReasonCode); eski tablo silinmedi.', 1;

        DROP TABLE dbo.NebimMissingToolRequests;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
