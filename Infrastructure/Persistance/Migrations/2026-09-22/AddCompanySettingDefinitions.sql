/*
    Şirket ayarları: sabit kolonlu tablo → kategori + tanım + değer (ExtensionSettingDefinition deseni).

    dbo.CompanySettingCategories     ayar grupları (security: Güvenlik, messaging: Mesajlaşma, work_hours: Çalışma Saatleri ...)
    dbo.CompanySettingDefinitions    ayarın varlığı, tipi (int/decimal/bool/string/time), varsayılanı, sınırları;
                                     CategoryCode → CompanySettingCategories (Code) FK
    dbo.CompanySettings              şirket + tanım başına tek değer satırı; CompanySettingDefinitionId → tanım (Id) FK,
                                     tanım silinince değer cascade silinir. Değer yoksa tanımın varsayılanı geçerlidir.

    Eski dbo.CompanySettings (IsTwoFactorAuthEnabled, IsAutoReplyEnabled, IsUseWorkHours, WorkHoursStart, WorkHoursEnd)
    dbo.CompanySettingsLegacy adıyla yedeklenir; varsayılandan farklı değerler yeni yapıya taşınır. Doğrulandıktan sonra
    yedek elle silinebilir: DROP TABLE dbo.CompanySettingsLegacy;

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001 -b
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

-- 1) Kategoriler
IF OBJECT_ID(N'dbo.CompanySettingCategories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanySettingCategories
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanySettingCategories PRIMARY KEY DEFAULT NEWID(),
        Code        NVARCHAR(50)     NOT NULL,
        Name        NVARCHAR(150)    NOT NULL,
        Description NVARCHAR(500)    NULL,
        SortOrder   INT              NOT NULL CONSTRAINT DF_CompanySettingCategories_SortOrder DEFAULT 0,
        IsActive    BIT              NOT NULL CONSTRAINT DF_CompanySettingCategories_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_CompanySettingCategories_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_CompanySettingCategories_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_CompanySettingCategories_Code UNIQUE (Code)
    );
END
GO

MERGE dbo.CompanySettingCategories AS target
USING (VALUES
    (N'security',   N'Güvenlik',          N'Oturum açma ve erişim ayarları.',                          10),
    (N'messaging',  N'Mesajlaşma',        N'Müşteri mesajlarına verilen yanıtlarla ilgili ayarlar.',   20),
    (N'work_hours', N'Çalışma Saatleri',  N'AI asistanın yanıt verdiği saat aralığı.',                  30)
) AS source (Code, Name, Description, SortOrder)
ON target.Code = source.Code
WHEN NOT MATCHED THEN
    INSERT (Id, Code, Name, Description, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.Code, source.Name, source.Description, source.SortOrder, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- 2) Tanımlar
IF OBJECT_ID(N'dbo.CompanySettingDefinitions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanySettingDefinitions
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanySettingDefinitions PRIMARY KEY DEFAULT NEWID(),
        [Key]        NVARCHAR(120)    NOT NULL,
        CategoryCode NVARCHAR(50)     NOT NULL,
        DisplayName  NVARCHAR(150)    NOT NULL,
        Description  NVARCHAR(500)    NULL,
        DataType     NVARCHAR(20)     NOT NULL,
        InputType    NVARCHAR(40)     NOT NULL,
        IsRequired   BIT              NOT NULL CONSTRAINT DF_CompanySettingDefinitions_IsRequired DEFAULT 0,
        Placeholder  NVARCHAR(300)    NULL,
        DefaultValue NVARCHAR(2000)   NULL,
        MinValue     NVARCHAR(50)     NULL,
        MaxValue     NVARCHAR(50)     NULL,
        SortOrder    INT              NOT NULL CONSTRAINT DF_CompanySettingDefinitions_SortOrder DEFAULT 0,
        IsActive     BIT              NOT NULL CONSTRAINT DF_CompanySettingDefinitions_IsActive DEFAULT 1,
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_CompanySettingDefinitions_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_CompanySettingDefinitions_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_CompanySettingDefinitions_Key UNIQUE ([Key]),
        CONSTRAINT CK_CompanySettingDefinitions_DataType CHECK (DataType IN (N'int', N'decimal', N'bool', N'string', N'time')),
        CONSTRAINT FK_CompanySettingDefinitions_CompanySettingCategories FOREIGN KEY (CategoryCode)
            REFERENCES dbo.CompanySettingCategories (Code)
    );

    CREATE INDEX IX_CompanySettingDefinitions_CategoryCode ON dbo.CompanySettingDefinitions (CategoryCode);
END
GO

MERGE dbo.CompanySettingDefinitions AS target
USING (VALUES
    (N'two_factor_auth_enabled', N'security',   N'İki adımlı doğrulama',        N'Açıksa şirket kullanıcıları girişte ikinci doğrulama adımından geçer.', N'bool', N'switch', N'false', 10),
    (N'auto_reply_enabled',      N'messaging',  N'Otomatik yanıt',              N'Açıksa AI asistan gelen mesajlara otomatik yanıt verir.',              N'bool', N'switch', N'false', 10),
    (N'work_hours_enabled',      N'work_hours', N'Çalışma saatlerini uygula',   N'Açıksa AI asistan yalnızca çalışma saatleri içinde yanıt verir.',      N'bool', N'switch', N'false', 10),
    (N'work_hours_start',        N'work_hours', N'Başlangıç saati',             N'HH:mm. Bitişten büyükse aralık gece yarısını geçer (22:00 - 06:00).',  N'time', N'time',   NULL,     20),
    (N'work_hours_end',          N'work_hours', N'Bitiş saati',                 N'HH:mm.',                                                               N'time', N'time',   NULL,     30)
) AS source ([Key], CategoryCode, DisplayName, Description, DataType, InputType, DefaultValue, SortOrder)
ON target.[Key] = source.[Key]
WHEN NOT MATCHED THEN
    INSERT (Id, [Key], CategoryCode, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.[Key], source.CategoryCode, source.DisplayName, source.Description, source.DataType, source.InputType, 0,
            source.DefaultValue, source.SortOrder, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- 3) Eski sabit kolonlu tabloyu yedekle ve kaldır
IF COL_LENGTH(N'dbo.CompanySettings', N'IsTwoFactorAuthEnabled') IS NOT NULL
BEGIN
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.CompanySettingsLegacy', N'U') IS NULL
        SELECT * INTO dbo.CompanySettingsLegacy FROM dbo.CompanySettings;

    DROP TABLE dbo.CompanySettings;

    COMMIT TRANSACTION;
END
GO

-- 4) Değer tablosu
IF OBJECT_ID(N'dbo.CompanySettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanySettings
    (
        Id                         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CompanySettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                  UNIQUEIDENTIFIER NOT NULL,
        CompanySettingDefinitionId UNIQUEIDENTIFIER NOT NULL,
        [Value]                    NVARCHAR(2000)   NULL,
        CreatedDate                DATETIME2        NOT NULL CONSTRAINT DF_CompanySettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate                DATETIME2        NOT NULL CONSTRAINT DF_CompanySettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_CompanySettings_Company_Definition UNIQUE (CompanyId, CompanySettingDefinitionId),
        CONSTRAINT FK_CompanySettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_CompanySettings_CompanySettingDefinitions FOREIGN KEY (CompanySettingDefinitionId)
            REFERENCES dbo.CompanySettingDefinitions (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_CompanySettings_CompanySettingDefinitionId ON dbo.CompanySettings (CompanySettingDefinitionId);
END
GO

-- 5) Eski değerleri taşı (yalnızca varsayılandan farklı olanlar; varsayılan tanımdan okunur)
IF OBJECT_ID(N'dbo.CompanySettingsLegacy', N'U') IS NOT NULL
BEGIN
    INSERT INTO dbo.CompanySettings (Id, CompanyId, CompanySettingDefinitionId, [Value], CreatedDate, UpdatedDate)
    SELECT NEWID(), v.CompanyId, d.Id, v.[Value], v.CreatedDate, v.UpdatedDate
    FROM dbo.CompanySettingsLegacy l
    INNER JOIN dbo.Companies c ON c.Id = l.CompanyId
    CROSS APPLY (VALUES
        (l.CompanyId, N'two_factor_auth_enabled', CASE WHEN l.IsTwoFactorAuthEnabled = 1 THEN N'true' END, l.CreatedDate, l.UpdatedDate),
        (l.CompanyId, N'auto_reply_enabled',      CASE WHEN l.IsAutoReplyEnabled = 1 THEN N'true' END,     l.CreatedDate, l.UpdatedDate),
        (l.CompanyId, N'work_hours_enabled',      CASE WHEN l.IsUseWorkHours = 1 THEN N'true' END,         l.CreatedDate, l.UpdatedDate),
        (l.CompanyId, N'work_hours_start',        CONVERT(NVARCHAR(5), l.WorkHoursStart, 108),              l.CreatedDate, l.UpdatedDate),
        (l.CompanyId, N'work_hours_end',          CONVERT(NVARCHAR(5), l.WorkHoursEnd, 108),                l.CreatedDate, l.UpdatedDate)
    ) AS v (CompanyId, [Key], [Value], CreatedDate, UpdatedDate)
    INNER JOIN dbo.CompanySettingDefinitions d ON d.[Key] = v.[Key]
    WHERE v.[Value] IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM dbo.CompanySettings s
          WHERE s.CompanyId = v.CompanyId AND s.CompanySettingDefinitionId = d.Id);
END
GO

/*
    Şirketin geçerli ayarları (şirket değeri → tanımın varsayılanı):

    DECLARE @CompanyId UNIQUEIDENTIFIER = '...';
    SELECT cat.Name AS Category, d.[Key], d.DataType, s.[Value], COALESCE(NULLIF(s.[Value], N''), d.DefaultValue) AS EffectiveValue
    FROM dbo.CompanySettingDefinitions d
    JOIN dbo.CompanySettingCategories cat ON cat.Code = d.CategoryCode
    LEFT JOIN dbo.CompanySettings s ON s.CompanySettingDefinitionId = d.Id AND s.CompanyId = @CompanyId
    WHERE d.IsActive = 1 AND cat.IsActive = 1
    ORDER BY cat.SortOrder, d.SortOrder;
*/
