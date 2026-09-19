/*
    AI ayarları tanım tabanlı yapıya taşınır (ExtensionSettingDefinitions / CompanyExtensionSettings deseni, CompanyId yok):
      - Sağlayıcı bazlı (api_key, api_url, timeout_seconds): AiProviderSettingDefinitions + AiProviderSettings
      - Model bazlı     (temperature, top_p):                AiModelSettingDefinitions    + AiModelSettings

    Kaldırılanlar: AiSettings ve eski AiProviderSettings (AiProviderId + SettingId köprü tablosu).
    Eski değerler yeni tablolara taşınır; sağlayıcı türü FirmDescription'dan (AiProviderKind ile aynı kural) çözülür.

    Silme davranışı: tanımlar sahiplerinden (sağlayıcı/model) cascade silinir, değerler tanımdan cascade silinir.
    Değerlerin sahip FK'sı NO ACTION'dır; SQL Server aynı tabloya ikinci cascade yolunu kabul etmez.

    Collation: veritabanı ile tempdb farklı olabilir (NebimAI: DB SQL_Latin1_General_CP1_CI_AS, tempdb Turkish_CI_AS).
    Geçici tablo/tablo değişkeni metin kolonları COLLATE DATABASE_DEFAULT ile tanımlanır; ad eşleştirmeleri Turkish_CI_AS'de
    "I" → "ı" dönüşümüne takılmamak için Latin1_General_CI_AS ile yapılır.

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

    IF OBJECT_ID(N'dbo.AiProviderSettingDefinitions', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiProviderSettingDefinitions
        (
            Id UNIQUEIDENTIFIER NOT NULL,
            AiProviderId UNIQUEIDENTIFIER NOT NULL,
            [Key] NVARCHAR(120) NOT NULL,
            DisplayName NVARCHAR(150) NOT NULL,
            InputType NVARCHAR(40) NOT NULL,
            IsRequired BIT NOT NULL CONSTRAINT DF_AiProviderSettingDefinitions_IsRequired DEFAULT(0),
            Placeholder NVARCHAR(300) NULL,
            DefaultValue NVARCHAR(1000) NULL,
            SortOrder INT NOT NULL CONSTRAINT DF_AiProviderSettingDefinitions_SortOrder DEFAULT(0),
            IsActive BIT NOT NULL CONSTRAINT DF_AiProviderSettingDefinitions_IsActive DEFAULT(1),
            CreatedDate DATETIME2 NOT NULL,
            UpdatedDate DATETIME2 NOT NULL,
            CONSTRAINT PK_AiProviderSettingDefinitions PRIMARY KEY (Id),
            CONSTRAINT FK_AiProviderSettingDefinitions_AiProviders_AiProviderId FOREIGN KEY (AiProviderId)
                REFERENCES dbo.AiProviders(Id) ON DELETE CASCADE
        );

        CREATE UNIQUE INDEX UQ_AiProviderSettingDefinitions_AiProviderId_Key
            ON dbo.AiProviderSettingDefinitions(AiProviderId, [Key]);
    END;

    IF OBJECT_ID(N'dbo.AiModelSettingDefinitions', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiModelSettingDefinitions
        (
            Id UNIQUEIDENTIFIER NOT NULL,
            AiModelId UNIQUEIDENTIFIER NOT NULL,
            [Key] NVARCHAR(120) NOT NULL,
            DisplayName NVARCHAR(150) NOT NULL,
            InputType NVARCHAR(40) NOT NULL,
            IsRequired BIT NOT NULL CONSTRAINT DF_AiModelSettingDefinitions_IsRequired DEFAULT(0),
            Placeholder NVARCHAR(300) NULL,
            DefaultValue NVARCHAR(1000) NULL,
            SortOrder INT NOT NULL CONSTRAINT DF_AiModelSettingDefinitions_SortOrder DEFAULT(0),
            IsActive BIT NOT NULL CONSTRAINT DF_AiModelSettingDefinitions_IsActive DEFAULT(1),
            CreatedDate DATETIME2 NOT NULL,
            UpdatedDate DATETIME2 NOT NULL,
            CONSTRAINT PK_AiModelSettingDefinitions PRIMARY KEY (Id),
            CONSTRAINT FK_AiModelSettingDefinitions_AiModels_AiModelId FOREIGN KEY (AiModelId)
                REFERENCES dbo.AiModels(Id) ON DELETE CASCADE
        );

        CREATE UNIQUE INDEX UQ_AiModelSettingDefinitions_AiModelId_Key
            ON dbo.AiModelSettingDefinitions(AiModelId, [Key]);
    END;

    IF OBJECT_ID(N'dbo.AiModelSettings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AiModelSettings
        (
            Id UNIQUEIDENTIFIER NOT NULL,
            AiModelId UNIQUEIDENTIFIER NOT NULL,
            AiModelSettingDefinitionId UNIQUEIDENTIFIER NOT NULL,
            Value NVARCHAR(4000) NOT NULL,
            CreatedDate DATETIME2 NOT NULL,
            UpdatedDate DATETIME2 NOT NULL,
            CONSTRAINT PK_AiModelSettings PRIMARY KEY (Id),
            CONSTRAINT FK_AiModelSettings_AiModels_AiModelId FOREIGN KEY (AiModelId)
                REFERENCES dbo.AiModels(Id),
            CONSTRAINT FK_AiModelSettings_AiModelSettingDefinitions_DefinitionId FOREIGN KEY (AiModelSettingDefinitionId)
                REFERENCES dbo.AiModelSettingDefinitions(Id) ON DELETE CASCADE
        );

        CREATE UNIQUE INDEX UQ_AiModelSettings_AiModelId_DefinitionId
            ON dbo.AiModelSettings(AiModelId, AiModelSettingDefinitionId);
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 2) MEVCUT SAĞLAYICI VE MODELLER İÇİN TANIM SEED'İ
    -- ══════════════════════════════════════════════════════════════

    DECLARE @ProviderKinds TABLE (AiProviderId UNIQUEIDENTIFIER PRIMARY KEY, Kind NVARCHAR(20) COLLATE DATABASE_DEFAULT NOT NULL);

    INSERT INTO @ProviderKinds (AiProviderId, Kind)
    SELECT p.Id, k.Kind
    FROM dbo.AiProviders p
    CROSS APPLY (SELECT REPLACE(REPLACE(REPLACE(p.FirmDescription, N' ', N''), N'-', N''), N'_', N'') COLLATE Latin1_General_CI_AS AS Name) n
    CROSS APPLY (SELECT CASE
                            WHEN n.Name LIKE N'%nvidia%' THEN N'nvidia'
                            WHEN n.Name LIKE N'%ollama%' THEN N'ollama'
                            WHEN n.Name LIKE N'%openai%' THEN N'openai'
                        END AS Kind) k
    WHERE k.Kind IS NOT NULL;

    DECLARE @ProviderDefinitionSeeds TABLE
    (
        Kind NVARCHAR(20) COLLATE DATABASE_DEFAULT, [Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT,
        DisplayName NVARCHAR(150) COLLATE DATABASE_DEFAULT, InputType NVARCHAR(40) COLLATE DATABASE_DEFAULT,
        IsRequired BIT, Placeholder NVARCHAR(300) COLLATE DATABASE_DEFAULT, DefaultValue NVARCHAR(1000) COLLATE DATABASE_DEFAULT, SortOrder INT
    );

    INSERT INTO @ProviderDefinitionSeeds VALUES
        (N'openai', N'api_key',         N'API Anahtarı',     N'password', 1, N'sk-...',    NULL,                                     1),
        (N'openai', N'api_url',         N'API Adresi',       N'text',     0, NULL,         N'https://api.openai.com/v1/responses',   2),
        (N'ollama', N'api_url',         N'Endpoint',         N'text',     1, NULL,         N'http://localhost:11434/api/chat',       1),
        (N'ollama', N'timeout_seconds', N'Zaman Aşımı (sn)', N'number',   0, NULL,         N'120',                                   2),
        (N'nvidia', N'api_key',         N'API Anahtarı',     N'password', 1, N'nvapi-...', NULL,                                     1),
        (N'nvidia', N'api_url',         N'API Adresi',       N'text',     0, NULL,         N'https://integrate.api.nvidia.com/v1',   2),
        (N'nvidia', N'timeout_seconds', N'Zaman Aşımı (sn)', N'number',   0, NULL,         N'120',                                   3);

    INSERT INTO dbo.AiProviderSettingDefinitions
        (Id, AiProviderId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), pk.AiProviderId, s.[Key], s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM @ProviderKinds pk
    INNER JOIN @ProviderDefinitionSeeds s ON s.Kind = pk.Kind
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiProviderSettingDefinitions d WHERE d.AiProviderId = pk.AiProviderId AND d.[Key] = s.[Key]);

    DECLARE @ModelDefinitionSeeds TABLE
    (
        Kind NVARCHAR(20) COLLATE DATABASE_DEFAULT, [Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT,
        DisplayName NVARCHAR(150) COLLATE DATABASE_DEFAULT, InputType NVARCHAR(40) COLLATE DATABASE_DEFAULT,
        IsRequired BIT, Placeholder NVARCHAR(300) COLLATE DATABASE_DEFAULT, DefaultValue NVARCHAR(1000) COLLATE DATABASE_DEFAULT, SortOrder INT
    );

    INSERT INTO @ModelDefinitionSeeds VALUES
        (N'openai', N'temperature', N'Temperature', N'number', 0, N'0 - 2', NULL, 1),
        (N'openai', N'top_p',       N'Top P',       N'number', 0, N'0 - 1', NULL, 2),
        (N'ollama', N'temperature', N'Temperature', N'number', 0, N'0 - 2', NULL, 1),
        (N'ollama', N'top_p',       N'Top P',       N'number', 0, N'0 - 1', NULL, 2),
        (N'nvidia', N'temperature', N'Temperature', N'number', 0, N'0 - 1', NULL, 1),
        (N'nvidia', N'top_p',       N'Top P',       N'number', 0, N'0 - 1', NULL, 2);

    INSERT INTO dbo.AiModelSettingDefinitions
        (Id, AiModelId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), m.Id, s.[Key], s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM dbo.AiModels m
    INNER JOIN @ProviderKinds pk ON pk.AiProviderId = m.AiProviderId
    INNER JOIN @ModelDefinitionSeeds s ON s.Kind = pk.Kind
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettingDefinitions d WHERE d.AiModelId = m.Id AND d.[Key] = s.[Key]);

    -- ══════════════════════════════════════════════════════════════
    -- 3) ESKİ DEĞERLERİN OKUNMASI (AiSettings + eski köprü tablo)
    -- ══════════════════════════════════════════════════════════════

    IF OBJECT_ID(N'dbo.AiSettings', N'U') IS NOT NULL
    BEGIN
        CREATE TABLE #LegacyProviderLinks (SettingId UNIQUEIDENTIFIER NOT NULL, AiProviderId UNIQUEIDENTIFIER NOT NULL);

        -- Eski köprü tablo yeni AiProviderSettings ile aynı adı taşıdığından kolonlarına dinamik SQL ile erişilir.
        IF COL_LENGTH(N'dbo.AiProviderSettings', N'SettingId') IS NOT NULL
            EXEC sp_executesql N'INSERT INTO #LegacyProviderLinks (SettingId, AiProviderId) SELECT SettingId, AiProviderId FROM dbo.AiProviderSettings;';

        CREATE TABLE #LegacyAiSettings
        (
            AiProviderId UNIQUEIDENTIFIER NULL,
            AiModelId UNIQUEIDENTIFIER NULL,
            [Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT NOT NULL,
            Value NVARCHAR(4000) COLLATE DATABASE_DEFAULT NOT NULL,
            UpdatedDate DATETIME2 NOT NULL
        );

        -- Ayar adı eski serbest metinden sabit anahtara çevrilir ("Api-Key" → api_key, "OllamaEndpoint" → api_url, "Temparature" → temperature).
        -- Sağlayıcı: köprü tablodaki bağlantı, yoksa ayarın bağlı olduğu modelin sağlayıcısı.
        INSERT INTO #LegacyAiSettings (AiProviderId, AiModelId, [Key], Value, UpdatedDate)
        SELECT COALESCE(link.AiProviderId, m.AiProviderId), s.AiModelId, k.[Key], LTRIM(RTRIM(s.Value)), s.UpdatedDate
        FROM dbo.AiSettings s
        LEFT JOIN dbo.AiModels m ON m.Id = s.AiModelId
        OUTER APPLY (SELECT TOP 1 l.AiProviderId FROM #LegacyProviderLinks l WHERE l.SettingId = s.Id) link
        CROSS APPLY (SELECT REPLACE(REPLACE(REPLACE(s.SettingDescription, N' ', N''), N'-', N''), N'_', N'') COLLATE Latin1_General_CI_AS AS Name) n
        CROSS APPLY (SELECT CASE
                                WHEN n.Name LIKE N'%key%' THEN N'api_key'
                                WHEN n.Name LIKE N'%url%' OR n.Name LIKE N'%endpoint%' THEN N'api_url'
                                WHEN n.Name LIKE N'%timeout%' THEN N'timeout_seconds'
                                WHEN n.Name LIKE N'%temperature%' OR n.Name LIKE N'%temparature%' THEN N'temperature'
                                WHEN n.Name LIKE N'%topp%' THEN N'top_p'
                            END AS [Key]) k
        WHERE s.IsBlocked = 0
          AND k.[Key] IS NOT NULL
          AND s.Value IS NOT NULL
          AND LTRIM(RTRIM(s.Value)) <> N'';
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 4) ESKİ AiProviderSettings (köprü tablo) → YENİ AiProviderSettings
    -- ══════════════════════════════════════════════════════════════

    IF COL_LENGTH(N'dbo.AiProviderSettings', N'SettingId') IS NOT NULL
        DROP TABLE dbo.AiProviderSettings;

    -- Batch derlenirken eski tablo hâlâ var olduğundan yeni kolonlara dokunan ifadeler dinamik SQL ile çalıştırılır.
    IF OBJECT_ID(N'dbo.AiProviderSettings', N'U') IS NULL
        EXEC sp_executesql N'
            CREATE TABLE dbo.AiProviderSettings
            (
                Id UNIQUEIDENTIFIER NOT NULL,
                AiProviderId UNIQUEIDENTIFIER NOT NULL,
                AiProviderSettingDefinitionId UNIQUEIDENTIFIER NOT NULL,
                Value NVARCHAR(4000) NOT NULL,
                CreatedDate DATETIME2 NOT NULL,
                UpdatedDate DATETIME2 NOT NULL,
                CONSTRAINT PK_AiProviderSettings PRIMARY KEY (Id),
                CONSTRAINT FK_AiProviderSettings_AiProviders_AiProviderId FOREIGN KEY (AiProviderId)
                    REFERENCES dbo.AiProviders(Id),
                CONSTRAINT FK_AiProviderSettings_AiProviderSettingDefinitions_DefinitionId FOREIGN KEY (AiProviderSettingDefinitionId)
                    REFERENCES dbo.AiProviderSettingDefinitions(Id) ON DELETE CASCADE
            );

            CREATE UNIQUE INDEX UQ_AiProviderSettings_AiProviderId_DefinitionId
                ON dbo.AiProviderSettings(AiProviderId, AiProviderSettingDefinitionId);';

    -- ══════════════════════════════════════════════════════════════
    -- 5) ESKİ DEĞERLERİN YENİ TABLOLARA YAZILMASI
    -- ══════════════════════════════════════════════════════════════

    IF OBJECT_ID(N'tempdb..#LegacyAiSettings') IS NOT NULL
    BEGIN
        -- Aynı anahtar birden fazla girilmişse en son güncellenen kazanır.
        EXEC sp_executesql N'
            INSERT INTO dbo.AiProviderSettings (Id, AiProviderId, AiProviderSettingDefinitionId, Value, CreatedDate, UpdatedDate)
            SELECT NEWID(), x.AiProviderId, d.Id, x.Value, @Now, @Now
            FROM
            (
                SELECT l.AiProviderId, l.[Key], l.Value,
                       ROW_NUMBER() OVER (PARTITION BY l.AiProviderId, l.[Key] ORDER BY l.UpdatedDate DESC) AS RowNumber
                FROM #LegacyAiSettings l
                WHERE l.AiProviderId IS NOT NULL
                  AND l.[Key] IN (N''api_key'', N''api_url'', N''timeout_seconds'')
            ) x
            INNER JOIN dbo.AiProviderSettingDefinitions d ON d.AiProviderId = x.AiProviderId AND d.[Key] = x.[Key]
            WHERE x.RowNumber = 1
              AND NOT EXISTS (SELECT 1 FROM dbo.AiProviderSettings ps WHERE ps.AiProviderId = x.AiProviderId AND ps.AiProviderSettingDefinitionId = d.Id);',
            N'@Now DATETIME2',
            @Now = @Now;

        -- Modele bağlı olmayan eski model ayarı, sağlayıcının tüm modellerine uygulanır.
        INSERT INTO dbo.AiModelSettings (Id, AiModelId, AiModelSettingDefinitionId, Value, CreatedDate, UpdatedDate)
        SELECT NEWID(), x.AiModelId, d.Id, x.Value, @Now, @Now
        FROM
        (
            SELECT m.Id AS AiModelId, l.[Key], l.Value,
                   ROW_NUMBER() OVER (PARTITION BY m.Id, l.[Key] ORDER BY CASE WHEN l.AiModelId IS NULL THEN 1 ELSE 0 END, l.UpdatedDate DESC) AS RowNumber
            FROM #LegacyAiSettings l
            INNER JOIN dbo.AiModels m ON m.Id = l.AiModelId OR (l.AiModelId IS NULL AND m.AiProviderId = l.AiProviderId)
            WHERE l.[Key] IN (N'temperature', N'top_p')
        ) x
        INNER JOIN dbo.AiModelSettingDefinitions d ON d.AiModelId = x.AiModelId AND d.[Key] = x.[Key]
        WHERE x.RowNumber = 1
          AND NOT EXISTS (SELECT 1 FROM dbo.AiModelSettings ms WHERE ms.AiModelId = x.AiModelId AND ms.AiModelSettingDefinitionId = d.Id);
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 6) KALDIRILAN TABLO
    -- ══════════════════════════════════════════════════════════════

    IF OBJECT_ID(N'dbo.AiSettings', N'U') IS NOT NULL
        DROP TABLE dbo.AiSettings;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
