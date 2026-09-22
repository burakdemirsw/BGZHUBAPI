/*
    Zamanlanmış arka plan işlerinin SQL'den yönetimi.

    dbo.BackgroundJobs                   iş başına bir satır: açık/kapalı, aralık, paralellik, kilit, son çalışmanın sonucu
    dbo.BackgroundJobSettingDefinitions  işin parametreleri (ExtensionSettingDefinitions deseni): anahtar, tip, varsayılan,
                                         alt/üst sınır, aktiflik. Her işin kendi parametre seti vardır; anahtar işin
                                         options property adıdır.
    dbo.BackgroundJobSettings            parametre değeri (tanım başına tek satır). Değer yoksa tanımın varsayılanı,
                                         tanım pasifse appsettings değeri geçerlidir.

    Uygulamadaki tek zamanlayıcı (ScheduledJobHostedService) 15 saniyede bir bu tabloları okur; değişiklikler
    yeniden başlatma gerektirmeden yansır. İş satırı yoksa iş ilk çalışmasında appsettings değerleriyle kendini açar;
    aşağıdaki seed aynı değerleri önceden yazar (varsa dokunmaz). Yeni sürümde eklenen parametre tanımları da
    uygulama açılışında eksikse eklenir.

    Şirket bazında açma/kapama (ör. IsCompanySyncEnabled) extension ayarına bağlanarak yapılır:
    Migrations/Extension/AddExtensionSettingCategories.sql (dbo.BackgroundJobExtensionSettings) bu script'ten sonra çalıştırılır.

    AiChatBackgroundService bu tablolara bağlı değildir: zamanlanmış iş değil, reply-async kuyruğunun tüketicisidir.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

-- İlk taslakta BackgroundJobSettings anahtar/değer tablosuydu (SettingKey kolonlu); tanım tablosuna bağlı yapıya geçilir.
IF COL_LENGTH(N'dbo.BackgroundJobSettings', N'SettingKey') IS NOT NULL
    DROP TABLE dbo.BackgroundJobSettings;
GO

IF OBJECT_ID(N'dbo.BackgroundJobs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BackgroundJobs
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_BackgroundJobs PRIMARY KEY DEFAULT NEWID(),
        Code               NVARCHAR(100)    NOT NULL,
        Name               NVARCHAR(150)    NOT NULL,
        Description        NVARCHAR(500)    NULL,
        IsEnabled          BIT              NOT NULL CONSTRAINT DF_BackgroundJobs_IsEnabled DEFAULT 0,
        IntervalSeconds    INT              NOT NULL CONSTRAINT DF_BackgroundJobs_IntervalSeconds DEFAULT 60,
        MaxParallelism     INT              NULL,      -- NULL = işin varsayılanı
        LockTimeoutSeconds INT              NOT NULL CONSTRAINT DF_BackgroundJobs_LockTimeoutSeconds DEFAULT 1800,
        NextRunDate        DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobs_NextRunDate DEFAULT SYSUTCDATETIME(),
        LockedUntil        DATETIME2        NULL,      -- çalışan örneğin kilidi; süresi dolunca düşer
        LockedBy           NVARCHAR(200)    NULL,      -- makine:process
        LastRunStartDate   DATETIME2        NULL,
        LastRunEndDate     DATETIME2        NULL,
        LastRunStatus      TINYINT          NULL,      -- 1 çalışıyor, 2 başarılı, 3 hatalı
        LastErrorMessage   NVARCHAR(2000)   NULL,
        LastDurationMs     BIGINT           NULL,
        LastProcessedCount INT              NULL,
        SortOrder          INT              NOT NULL CONSTRAINT DF_BackgroundJobs_SortOrder DEFAULT 0,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobs_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobs_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_BackgroundJobs_Code UNIQUE (Code),
        -- Zamanlayıcı 15 saniyede bir okur; daha kısa aralık anlamsızdır.
        CONSTRAINT CK_BackgroundJobs_IntervalSeconds CHECK (IntervalSeconds BETWEEN 15 AND 604800),
        CONSTRAINT CK_BackgroundJobs_MaxParallelism CHECK (MaxParallelism IS NULL OR MaxParallelism BETWEEN 1 AND 64),
        CONSTRAINT CK_BackgroundJobs_LockTimeoutSeconds CHECK (LockTimeoutSeconds BETWEEN 60 AND 86400)
    );
END
GO

IF OBJECT_ID(N'dbo.BackgroundJobSettingDefinitions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BackgroundJobSettingDefinitions
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_BackgroundJobSettingDefinitions PRIMARY KEY DEFAULT NEWID(),
        BackgroundJobId UNIQUEIDENTIFIER NOT NULL,
        [Key]           NVARCHAR(100)    NOT NULL,      -- işin options property adı (ör. MaxQuestionsPerRun)
        DisplayName     NVARCHAR(150)    NOT NULL,
        Description     NVARCHAR(500)    NULL,
        DataType        NVARCHAR(20)     NOT NULL CONSTRAINT DF_BackgroundJobSettingDefinitions_DataType DEFAULT N'string',
        InputType       NVARCHAR(40)     NOT NULL CONSTRAINT DF_BackgroundJobSettingDefinitions_InputType DEFAULT N'text',
        IsRequired      BIT              NOT NULL CONSTRAINT DF_BackgroundJobSettingDefinitions_IsRequired DEFAULT 0,
        DefaultValue    NVARCHAR(1000)   NULL,
        MinValue        NVARCHAR(50)     NULL,          -- sayısal tiplerde alt sınır (dahil)
        MaxValue        NVARCHAR(50)     NULL,          -- sayısal tiplerde üst sınır (dahil)
        SortOrder       INT              NOT NULL CONSTRAINT DF_BackgroundJobSettingDefinitions_SortOrder DEFAULT 0,
        IsActive        BIT              NOT NULL CONSTRAINT DF_BackgroundJobSettingDefinitions_IsActive DEFAULT 1,
        CreatedDate     DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobSettingDefinitions_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate     DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobSettingDefinitions_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_BackgroundJobSettingDefinitions_Job_Key UNIQUE (BackgroundJobId, [Key]),
        CONSTRAINT CK_BackgroundJobSettingDefinitions_DataType CHECK (DataType IN (N'int', N'decimal', N'bool', N'string')),
        CONSTRAINT FK_BackgroundJobSettingDefinitions_BackgroundJobs FOREIGN KEY (BackgroundJobId) REFERENCES dbo.BackgroundJobs (Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.BackgroundJobSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BackgroundJobSettings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_BackgroundJobSettings PRIMARY KEY DEFAULT NEWID(),
        SettingDefinitionId UNIQUEIDENTIFIER NOT NULL,
        Value               NVARCHAR(1000)   NULL,      -- boşsa tanımın varsayılanı geçerli
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_BackgroundJobSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_BackgroundJobSettings_SettingDefinitionId UNIQUE (SettingDefinitionId),
        CONSTRAINT FK_BackgroundJobSettings_SettingDefinitions FOREIGN KEY (SettingDefinitionId) REFERENCES dbo.BackgroundJobSettingDefinitions (Id) ON DELETE CASCADE
    );
END
GO

-- İşler (appsettings'teki varsayılanlarla; ikisi de kapalı başlar)
MERGE dbo.BackgroundJobs AS target
USING (VALUES
    (N'MARKETPLACE_QUESTION_SYNC', N'Pazaryeri soru senkronu', N'Trendyol / Hepsiburada müşteri sorularını şirket bazında çeker (takip: dbo.MarketplaceQuestionSyncStates).', 0, 60,  4,    600,  10),
    (N'WMS_ORDER_SYNC',            N'WMS sipariş senkronu',    N'Pazaryeri / website siparişlerini mağaza bazında çekip WMS''e aktarır (takip: dbo.WmsSyncStates).',          0, 600, NULL, 3600, 20)
) AS source (Code, Name, Description, IsEnabled, IntervalSeconds, MaxParallelism, LockTimeoutSeconds, SortOrder)
ON target.Code = source.Code
WHEN NOT MATCHED THEN
    INSERT (Id, Code, Name, Description, IsEnabled, IntervalSeconds, MaxParallelism, LockTimeoutSeconds, NextRunDate, SortOrder, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.Code, source.Name, source.Description, source.IsEnabled, source.IntervalSeconds, source.MaxParallelism,
            source.LockTimeoutSeconds, SYSUTCDATETIME(), source.SortOrder, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- Parametre tanımları (değer satırı açılmaz; değer yoksa DefaultValue geçerlidir)
MERGE dbo.BackgroundJobSettingDefinitions AS target
USING (
    SELECT j.Id AS BackgroundJobId, v.[Key], v.DisplayName, v.Description, v.DataType, v.InputType, v.DefaultValue, v.MinValue, v.MaxValue, v.SortOrder
    FROM (VALUES
        (N'MARKETPLACE_QUESTION_SYNC', N'MaxTargetsPerPoll',      N'Tur başına hedef',               N'Bir çalışmada alınan en fazla şirket + pazaryeri hedefi.',                                    N'int',  N'number', N'50',    N'1', N'1000',   10),
        (N'MARKETPLACE_QUESTION_SYNC', N'DefaultIntervalMinutes', N'Varsayılan şirket aralığı (dk)', N'Yeni şirket takibi açılırken kullanılan tarama aralığı.',                                     N'int',  N'number', N'15',    N'1', N'1440',   20),
        (N'MARKETPLACE_QUESTION_SYNC', N'InitialLookbackDays',    N'Geriye bakma (gün)',             N'İlk taramada ve açık soruların yeniden taranmasında geriye bakılan en uzun süre.',             N'int',  N'number', N'14',    N'1', N'90',     30),
        (N'MARKETPLACE_QUESTION_SYNC', N'OverlapMinutes',         N'Örtüşme (dk)',                   N'Pencere başı kaldığı yerden bu kadar geriden başlar; sınırdaki sorular kaçmaz.',              N'int',  N'number', N'60',    N'0', N'10080',  40),
        (N'MARKETPLACE_QUESTION_SYNC', N'MaxQuestionsPerRun',     N'Tarama başına soru',             N'Tek hedef taramasında işlenen en fazla soru; aşılırsa kaldığı yerden devam eder.',            N'int',  N'number', N'1000',  N'1', N'100000', 50),
        (N'MARKETPLACE_QUESTION_SYNC', N'LockMinutes',            N'Hedef kilit süresi (dk)',        N'Şirket hedefinin kilidi bu süre sonunda düşer.',                                              N'int',  N'number', N'10',    N'1', N'1440',   60),
        (N'MARKETPLACE_QUESTION_SYNC', N'IsCompanySyncEnabled',   N'Şirket sorularını otomatik çek', N'Şirket bazında ezilir: bağlı extension ayarının (Otomasyon → question_sync_enabled) şirket değeri geçerlidir; bu değer, bağı olmayan extension''lar içindir.', N'bool', N'switch', N'false', NULL, NULL, 70),
        (N'WMS_ORDER_SYNC',            N'IntervalMinutes',        N'Mağaza tarama aralığı (dk)',     N'Mağaza bazında iki tarama arasındaki en kısa süre.',                                          N'int',  N'number', N'10',    N'1', N'1440',   10),
        (N'WMS_ORDER_SYNC',            N'InitialLookbackDays',    N'Geriye bakma (gün)',             N'Hiç çekilmemiş mağazada geriye dönük taranan gün.',                                           N'int',  N'number', N'3',     N'1', N'90',     20),
        (N'WMS_ORDER_SYNC',            N'OverlapMinutes',         N'Örtüşme (dk)',                   N'Son senkron tarihinden geriye tekrar bakılan süre; durum değişiklikleri bu pencerede yakalanır.', N'int', N'number', N'4320', N'0', N'43200', 30),
        (N'WMS_ORDER_SYNC',            N'MaxOrdersPerRun',        N'Tarama başına sipariş',          N'Bir taramada mağaza başına aktarılan en fazla sipariş (0 = sınırsız).',                       N'int',  N'number', N'2000',  N'0', N'100000', 40)
    ) AS v (JobCode, [Key], DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
    INNER JOIN dbo.BackgroundJobs j ON j.Code = v.JobCode
) AS source
ON target.BackgroundJobId = source.BackgroundJobId AND target.[Key] = source.[Key]
WHEN NOT MATCHED THEN
    INSERT (Id, BackgroundJobId, [Key], DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, MinValue, MaxValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.BackgroundJobId, source.[Key], source.DisplayName, source.Description, source.DataType, source.InputType, 0,
            source.DefaultValue, source.MinValue, source.MaxValue, source.SortOrder, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

/*
    Yönetim örnekleri (yeniden başlatma gerekmez, en geç 15 saniyede yansır):

    -- İşi aç / kapat
    UPDATE dbo.BackgroundJobs SET IsEnabled = 1, NextRunDate = SYSUTCDATETIME(), UpdatedDate = SYSUTCDATETIME() WHERE Code = N'MARKETPLACE_QUESTION_SYNC';
    UPDATE dbo.BackgroundJobs SET IsEnabled = 0, UpdatedDate = SYSUTCDATETIME() WHERE Code = N'WMS_ORDER_SYNC';

    -- Aralığı ve paralelliği değiştir
    UPDATE dbo.BackgroundJobs SET IntervalSeconds = 120, MaxParallelism = 8, UpdatedDate = SYSUTCDATETIME() WHERE Code = N'MARKETPLACE_QUESTION_SYNC';

    -- Hemen çalıştır
    UPDATE dbo.BackgroundJobs SET NextRunDate = SYSUTCDATETIME() WHERE Code = N'WMS_ORDER_SYNC';

    -- Parametre değeri yaz (SQL'den yazılan değer API'deki tip/sınır doğrulamasından geçmez; tanımdaki aralığa uyun)
    MERGE dbo.BackgroundJobSettings AS t
    USING (SELECT d.Id FROM dbo.BackgroundJobSettingDefinitions d JOIN dbo.BackgroundJobs j ON j.Id = d.BackgroundJobId
           WHERE j.Code = N'MARKETPLACE_QUESTION_SYNC' AND d.[Key] = N'MaxQuestionsPerRun') AS s (SettingDefinitionId)
    ON t.SettingDefinitionId = s.SettingDefinitionId
    WHEN MATCHED THEN UPDATE SET Value = N'500', UpdatedDate = SYSUTCDATETIME()
    WHEN NOT MATCHED THEN INSERT (Id, SettingDefinitionId, Value, CreatedDate, UpdatedDate) VALUES (NEWID(), s.SettingDefinitionId, N'500', SYSUTCDATETIME(), SYSUTCDATETIME());

    -- Parametreler ve geçerli değerleri
    SELECT j.Code, d.[Key], d.DisplayName, d.DataType, d.MinValue, d.MaxValue, d.DefaultValue, s.Value,
           COALESCE(NULLIF(s.Value, N''), d.DefaultValue) AS EffectiveValue, d.IsActive
    FROM dbo.BackgroundJobSettingDefinitions d
    JOIN dbo.BackgroundJobs j ON j.Id = d.BackgroundJobId
    LEFT JOIN dbo.BackgroundJobSettings s ON s.SettingDefinitionId = d.Id
    ORDER BY j.SortOrder, d.SortOrder;

    -- Durum
    SELECT Code, IsEnabled, IntervalSeconds, NextRunDate, LockedBy, LastRunStatus, LastRunEndDate, LastDurationMs, LastProcessedCount, LastErrorMessage
    FROM dbo.BackgroundJobs ORDER BY SortOrder;
*/
