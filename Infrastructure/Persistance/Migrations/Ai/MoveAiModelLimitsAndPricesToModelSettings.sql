/*
    AiModels.InputTokenLimit / OutputTokenLimit / InputPrice / OutputPrice kolonları kaldırılır;
    değerler model ayarlarına (AiModelSettingDefinitions + AiModelSettings) taşınır:
      input_token_limit, output_token_limit, input_price, output_price  (fiyatlar 1M token başına USD)

    Her modele bu 4 anahtarın tanımı eklenir. Token limitleri yalnızca > 0 ise, fiyatlar dolu ise
    (0 dahil: ücretsiz model) değer olarak taşınır.

    Önkoşul: ReplaceAiSettingsWithSettingDefinitions.sql çalıştırılmış olmalı.
    Script tekrar çalıştırılabilir ve tek transaction içinde çalışır; hata olursa hiçbir değişiklik kalmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();

    IF OBJECT_ID(N'dbo.AiModelSettingDefinitions', N'U') IS NULL OR OBJECT_ID(N'dbo.AiModelSettings', N'U') IS NULL
        THROW 50003, N'AiModelSettingDefinitions/AiModelSettings tabloları yok; önce ReplaceAiSettingsWithSettingDefinitions.sql çalıştırılmalı.', 1;

    -- ══════════════════════════════════════════════════════════════
    -- 1) HER MODEL İÇİN TANIMLAR
    -- ══════════════════════════════════════════════════════════════

    DECLARE @Definitions TABLE
    (
        [Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT,
        DisplayName NVARCHAR(150) COLLATE DATABASE_DEFAULT,
        Placeholder NVARCHAR(300) COLLATE DATABASE_DEFAULT,
        SortOrder INT
    );

    INSERT INTO @Definitions VALUES
        (N'input_token_limit',  N'Giriş Token Limiti',            N'ör. 128000',                                  3),
        (N'output_token_limit', N'Çıkış Token Limiti',            N'ör. 4096 (LLM isteğine max_tokens olarak gider)', 4),
        (N'input_price',        N'Giriş Fiyatı (USD / 1M token)', N'ör. 0.40',                                    5),
        (N'output_price',       N'Çıkış Fiyatı (USD / 1M token)', N'ör. 1.60',                                    6);

    INSERT INTO dbo.AiModelSettingDefinitions
        (Id, AiModelId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), m.Id, d.[Key], d.DisplayName, N'number', 0, d.Placeholder, NULL, d.SortOrder, 1, @Now, @Now
    FROM dbo.AiModels m
    CROSS JOIN @Definitions d
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettingDefinitions x WHERE x.AiModelId = m.Id AND x.[Key] = d.[Key]);

    -- ══════════════════════════════════════════════════════════════
    -- 2) DEĞERLERİN TAŞINMASI
    -- ══════════════════════════════════════════════════════════════

    -- Kolonlar ikinci çalıştırmada olmayacağı için onlara dokunan ifadeler dinamik SQL ile çalıştırılır.
    IF COL_LENGTH(N'dbo.AiModels', N'InputTokenLimit') IS NOT NULL
       AND COL_LENGTH(N'dbo.AiModels', N'OutputTokenLimit') IS NOT NULL
       AND COL_LENGTH(N'dbo.AiModels', N'InputPrice') IS NOT NULL
       AND COL_LENGTH(N'dbo.AiModels', N'OutputPrice') IS NOT NULL
    BEGIN
        EXEC sp_executesql N'
            INSERT INTO dbo.AiModelSettings (Id, AiModelId, AiModelSettingDefinitionId, Value, CreatedDate, UpdatedDate)
            SELECT NEWID(), v.AiModelId, d.Id, v.Value, @Now, @Now
            FROM
            (
                SELECT m.Id AS AiModelId, x.[Key], x.Value
                FROM dbo.AiModels m
                CROSS APPLY (VALUES
                    (N''input_token_limit'',  CASE WHEN m.InputTokenLimit  > 0 THEN CONVERT(NVARCHAR(50), m.InputTokenLimit)  END),
                    (N''output_token_limit'', CASE WHEN m.OutputTokenLimit > 0 THEN CONVERT(NVARCHAR(50), m.OutputTokenLimit) END),
                    (N''input_price'',        CONVERT(NVARCHAR(50), m.InputPrice)),
                    (N''output_price'',       CONVERT(NVARCHAR(50), m.OutputPrice))
                ) x([Key], Value)
                WHERE x.Value IS NOT NULL
            ) v
            INNER JOIN dbo.AiModelSettingDefinitions d ON d.AiModelId = v.AiModelId AND d.[Key] = v.[Key]
            WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettings s WHERE s.AiModelId = v.AiModelId AND s.AiModelSettingDefinitionId = d.Id);',
            N'@Now DATETIME2',
            @Now = @Now;
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 3) KOLONLARIN KALDIRILMASI
    -- ══════════════════════════════════════════════════════════════

    DECLARE @Columns TABLE (Name SYSNAME);
    INSERT INTO @Columns VALUES (N'InputTokenLimit'), (N'OutputTokenLimit'), (N'InputPrice'), (N'OutputPrice');

    DECLARE @Column SYSNAME, @Sql NVARCHAR(MAX);

    WHILE EXISTS (SELECT 1 FROM @Columns)
    BEGIN
        SELECT TOP 1 @Column = Name FROM @Columns;
        DELETE FROM @Columns WHERE Name = @Column;

        IF COL_LENGTH(N'dbo.AiModels', @Column) IS NULL
            CONTINUE;

        -- Kolonda default constraint varsa kolon silinmeden önce kaldırılır.
        SET @Sql = NULL;
        SELECT @Sql = N'ALTER TABLE dbo.AiModels DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
        FROM sys.default_constraints dc
        INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'dbo.AiModels') AND c.name = @Column;

        IF @Sql IS NOT NULL
            EXEC sp_executesql @Sql;

        SET @Sql = N'ALTER TABLE dbo.AiModels DROP COLUMN ' + QUOTENAME(@Column) + N';';
        EXEC sp_executesql @Sql;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
