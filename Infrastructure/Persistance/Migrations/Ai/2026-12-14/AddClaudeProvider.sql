/*
    Claude (Anthropic) sağlayıcısı ve modelleri eklenir.

      Sağlayıcı ayarları : api_key (bu script'e yazılmaz; panelden girilir, boşsa AiChatLlm:Anthropic:ApiKey kullanılır),
                           timeout_seconds
      Modeller           : claude-haiku-5-5 (ilk sırada), claude-sonnet-5-5, claude-opus-5-5, claude-fable-5-2

    Fiyatlar 1M token başına USD (14.12.2026); önbelleğe yazma = giriş fiyatının 1,25 katı (5 dakikalık önbellek).
    Haiku 5.5'te istem 100.000 token'ı aşarsa bütün fiyatlar 5 katıdır (long_prompt_threshold / long_prompt_multiplier).
    temperature / top_p tanımlanmaz: bu modeller kabul etmez.

    Var olan uygulamaların modelini DEĞİŞTİRMEZ; model AI Ayarları'ndan seçilir.
    Önce Claude'u tanıyan API yayınlanmalıdır: eski API'de Claude seçilirse istek OpenAI'a gider.
    Script tekrar çalıştırılabilir, elle değiştirilmiş değerin üzerine yazmaz. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();

    -- 1) Sağlayıcı
    IF NOT EXISTS (SELECT 1 FROM dbo.AiProviders WHERE FirmDescription = N'Claude')
        INSERT INTO dbo.AiProviders (Id, FirmDescription, PhotoUrl, IsBlocked, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'Claude', NULL, 0, @Now, @Now);

    DECLARE @ProviderId UNIQUEIDENTIFIER =
        (SELECT TOP (1) Id FROM dbo.AiProviders WHERE FirmDescription = N'Claude' ORDER BY CreatedDate);

    INSERT INTO dbo.AiProviderSettingDefinitions
        (Id, AiProviderId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ProviderId, d.[Key], d.DisplayName, d.InputType, d.IsRequired, d.Placeholder, d.DefaultValue, d.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'api_key',         N'API Anahtarı',     N'password', 1, N'sk-ant-...', NULL,   1),
        (N'timeout_seconds', N'Zaman Aşımı (sn)', N'number',   0, NULL,          N'120', 2)
    ) d ([Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiProviderSettingDefinitions x
                      WHERE x.AiProviderId = @ProviderId AND x.[Key] = d.[Key] COLLATE DATABASE_DEFAULT);

    -- 2) Modeller
    DECLARE @Models TABLE
    (
        ModelCode NVARCHAR(64) COLLATE DATABASE_DEFAULT PRIMARY KEY,
        Name NVARCHAR(100) COLLATE DATABASE_DEFAULT,
        PriorityOrder INT,
        InputPrice NVARCHAR(50) COLLATE DATABASE_DEFAULT,
        OutputPrice NVARCHAR(50) COLLATE DATABASE_DEFAULT,
        CachedInputPrice NVARCHAR(50) COLLATE DATABASE_DEFAULT,
        CacheWritePrice NVARCHAR(50) COLLATE DATABASE_DEFAULT,
        LongPromptThreshold NVARCHAR(50) COLLATE DATABASE_DEFAULT NULL,
        LongPromptMultiplier NVARCHAR(50) COLLATE DATABASE_DEFAULT NULL
    );

    INSERT INTO @Models VALUES
        (N'claude-haiku-5-5',  N'Claude Haiku 5.5',  1, N'0.10', N'0.50', N'0.01', N'0.125', N'100000', N'5'),
        (N'claude-sonnet-5-5', N'Claude Sonnet 5.5', 2, N'2',    N'10',   N'0.10', N'2.5',   NULL,      NULL),
        (N'claude-opus-5-5',   N'Claude Opus 5.5',   3, N'4',    N'20',   N'0.20', N'5',     NULL,      NULL),
        (N'claude-fable-5-2',  N'Claude Fable 5.2',  4, N'8',    N'40',   N'0.20', N'10',    NULL,      NULL);

    INSERT INTO dbo.AiModels (Id, AiProviderId, Name, ModelCode, ContextWindow, IsBlocked, CreatedDate, UpdatedDate, PriorityOrder)
    SELECT NEWID(), @ProviderId, m.Name, m.ModelCode, 1000000, 0, @Now, @Now, m.PriorityOrder
    FROM @Models m
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModels x WHERE x.ModelCode = m.ModelCode);

    -- 3) Model ayar tanımları
    INSERT INTO dbo.AiModelSettingDefinitions
        (Id, AiModelId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), x.Id, d.[Key], d.DisplayName, d.InputType, 0, d.Placeholder, NULL, d.SortOrder, 1, @Now, @Now
    FROM @Models m
    INNER JOIN dbo.AiModels x ON x.ModelCode = m.ModelCode AND x.AiProviderId = @ProviderId
    CROSS JOIN (VALUES
        (N'output_token_limit',     N'Çıkış Token Limiti',                               N'number', N'İstekte en fazla 16000 kullanılır',          1),
        (N'reasoning_effort',       N'Düşünme Seviyesi',                                 N'text',   N'low | medium | high | xhigh | max',          2),
        (N'input_price',            N'Giriş Fiyatı (USD / 1M token)',                    N'number', N'Ör. 0.10',                                   3),
        (N'output_price',           N'Çıkış Fiyatı (USD / 1M token)',                    N'number', N'Ör. 0.50',                                   4),
        (N'cached_input_price',     N'Önbellekten Okunan Giriş Fiyatı (USD / 1M token)', N'number', N'Ör. 0.01; boşsa giriş fiyatı sayılır',       5),
        (N'cache_write_price',      N'Önbelleğe Yazma Fiyatı (USD / 1M token)',          N'number', N'Ör. 0.125; boşsa giriş fiyatı sayılır',      6),
        (N'long_prompt_threshold',  N'Uzun İstem Sınırı (token)',                        N'number', N'Ör. 100000; tek tarifeli modelde boş',       7),
        (N'long_prompt_multiplier', N'Uzun İstemde Fiyat Katı',                          N'number', N'Ör. 5; tek tarifeli modelde boş',            8)
    ) d ([Key], DisplayName, InputType, Placeholder, SortOrder)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettingDefinitions e
                      WHERE e.AiModelId = x.Id AND e.[Key] = d.[Key] COLLATE DATABASE_DEFAULT);

    -- 4) Değerler
    INSERT INTO dbo.AiModelSettings (Id, AiModelId, AiModelSettingDefinitionId, Value, CreatedDate, UpdatedDate)
    SELECT NEWID(), x.Id, d.Id, v.Value, @Now, @Now
    FROM @Models m
    INNER JOIN dbo.AiModels x ON x.ModelCode = m.ModelCode AND x.AiProviderId = @ProviderId
    CROSS APPLY (VALUES
        (N'output_token_limit',     N'16000'),
        (N'reasoning_effort',       N'medium'),
        (N'input_price',            m.InputPrice),
        (N'output_price',           m.OutputPrice),
        (N'cached_input_price',     m.CachedInputPrice),
        (N'cache_write_price',      m.CacheWritePrice),
        (N'long_prompt_threshold',  m.LongPromptThreshold),
        (N'long_prompt_multiplier', m.LongPromptMultiplier)
    ) v ([Key], Value)
    INNER JOIN dbo.AiModelSettingDefinitions d ON d.AiModelId = x.Id AND d.[Key] = v.[Key] COLLATE DATABASE_DEFAULT
    WHERE v.Value IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.AiModelSettings s WHERE s.AiModelId = x.Id AND s.AiModelSettingDefinitionId = d.Id);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
