/*
    Soru & Cevap: ortak listeler (tüm şirketler için; yalnız Sistem Yöneticisi değiştirir).

    dbo.MarketplaceQuestionKnowledgeTypes   bilgi kaynağı tipleri. Usage: knowledge (AI'a mağaza bilgisi olarak verilir) /
                                            instruction (AI talimatının bölümü). Sistem tipleri: "Bilgi", "AI Talimatı"
                                            (silinmez, kullanımı değişmez, pasif yapılamaz).
    dbo.MarketplaceQuestionKnowledgeSources  Type (metin) yerine TypeId (tip tablosuna FK); var olan kayıtlar eski Type
                                            değerine göre sistem tipine bağlanır.
    dbo.MarketplaceQuestionAiModelMappings  pazaryeri (ExtensionDefinitions) başına AI sağlayıcı / model. Eşleştirme yoksa o
                                            pazaryerinde AI ile cevaplama ve otomatik cevaplama çalışmaz. Şirket ve şirket-
                                            pazaryeri ayarındaki AiProviderId / AiModelId kolonları düşer; pazaryerinin en
                                            son güncellenen şirket ayarındaki model eşleştirmeye taşınır.

    Önkoşul: Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql.
    İdempotenttir; tekrar çalıştırılabilir. Kaldırılan kolonlara dinamik SQL ile erişilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionKnowledgeTypes
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionKnowledgeTypes PRIMARY KEY DEFAULT NEWID(),
        Name         NVARCHAR(100)    NOT NULL,
        Usage        NVARCHAR(20)     NOT NULL CONSTRAINT CK_MarketplaceQuestionKnowledgeTypes_Usage CHECK (Usage IN (N'knowledge', N'instruction')),
        Description  NVARCHAR(500)    NULL,
        SortOrder    INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeTypes_SortOrder DEFAULT 0,
        IsActive     BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeTypes_IsActive DEFAULT 1,
        IsSystem     BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeTypes_IsSystem DEFAULT 0,
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeTypes_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeTypes_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionKnowledgeTypes_Name UNIQUE (Name)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.MarketplaceQuestionKnowledgeTypes WHERE IsSystem = 1 AND Usage = N'knowledge')
    INSERT INTO dbo.MarketplaceQuestionKnowledgeTypes (Name, Usage, Description, SortOrder, IsActive, IsSystem)
    VALUES (N'Bilgi', N'knowledge', N'Mağaza bilgisi: kargo, iade, beden kuralı, imza… AI cevap yazarken kullanır.', 10, 1, 1);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.MarketplaceQuestionKnowledgeTypes WHERE IsSystem = 1 AND Usage = N'instruction')
    INSERT INTO dbo.MarketplaceQuestionKnowledgeTypes (Name, Usage, Description, SortOrder, IsActive, IsSystem)
    VALUES (N'AI Talimatı', N'instruction', N'AI''a verilen yönergenin bir bölümü; aktif bölümler sırasıyla birleşir.', 20, 1, 1);
GO

-- Bilgi kaynakları: Type (metin) → TypeId
IF COL_LENGTH(N'dbo.MarketplaceQuestionKnowledgeSources', N'TypeId') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionKnowledgeSources ADD TypeId UNIQUEIDENTIFIER NULL;
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionKnowledgeSources', N'Type') IS NOT NULL
    EXEC sp_executesql N'
        UPDATE k SET TypeId = t.Id
        FROM dbo.MarketplaceQuestionKnowledgeSources k
        JOIN dbo.MarketplaceQuestionKnowledgeTypes t
          ON t.IsSystem = 1 AND t.Usage = CASE WHEN k.Type = N''instruction'' THEN N''instruction'' ELSE N''knowledge'' END
        WHERE k.TypeId IS NULL;';
GO

UPDATE k SET TypeId = t.Id
FROM dbo.MarketplaceQuestionKnowledgeSources k
JOIN dbo.MarketplaceQuestionKnowledgeTypes t ON t.IsSystem = 1 AND t.Usage = N'knowledge'
WHERE k.TypeId IS NULL;
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeSources') AND name = N'TypeId' AND is_nullable = 1)
    ALTER TABLE dbo.MarketplaceQuestionKnowledgeSources ALTER COLUMN TypeId UNIQUEIDENTIFIER NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_MarketplaceQuestionKnowledgeSources_Types')
    ALTER TABLE dbo.MarketplaceQuestionKnowledgeSources ADD CONSTRAINT FK_MarketplaceQuestionKnowledgeSources_Types
        FOREIGN KEY (TypeId) REFERENCES dbo.MarketplaceQuestionKnowledgeTypes (Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MarketplaceQuestionKnowledgeSources_TypeId'
               AND object_id = OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeSources'))
    CREATE INDEX IX_MarketplaceQuestionKnowledgeSources_TypeId ON dbo.MarketplaceQuestionKnowledgeSources (TypeId);
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionKnowledgeSources', N'Type') IS NOT NULL
BEGIN
    ALTER TABLE dbo.MarketplaceQuestionKnowledgeSources DROP CONSTRAINT IF EXISTS DF_MarketplaceQuestionKnowledgeSources_Type;
    ALTER TABLE dbo.MarketplaceQuestionKnowledgeSources DROP COLUMN Type;
END
GO

-- Pazaryeri başına AI modeli
IF OBJECT_ID(N'dbo.MarketplaceQuestionAiModelMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionAiModelMappings
    (
        Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionAiModelMappings PRIMARY KEY DEFAULT NEWID(),
        ExtensionId   UNIQUEIDENTIFIER NOT NULL,
        AiProviderId  UNIQUEIDENTIFIER NOT NULL,
        AiModelId     UNIQUEIDENTIFIER NULL,
        CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiModelMappings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiModelMappings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionAiModelMappings_ExtensionId UNIQUE (ExtensionId),
        CONSTRAINT FK_MarketplaceQuestionAiModelMappings_Extensions FOREIGN KEY (ExtensionId)
            REFERENCES dbo.ExtensionDefinitions (Id) ON DELETE CASCADE
    );
END
GO

-- Şirket-pazaryeri ayarındaki model (pazaryeri başına en son güncellenen) eşleştirmeye taşınır, sonra kolonlar düşer.
IF COL_LENGTH(N'dbo.MarketplaceQuestionAiChannelSettings', N'AiProviderId') IS NOT NULL
BEGIN
    BEGIN TRANSACTION;

    EXEC sp_executesql N'
        INSERT INTO dbo.MarketplaceQuestionAiModelMappings (ExtensionId, AiProviderId, AiModelId)
        SELECT x.ExtensionId, x.AiProviderId, x.AiModelId
        FROM (
            SELECT ce.ExtensionId, c.AiProviderId, c.AiModelId,
                   ROW_NUMBER() OVER (PARTITION BY ce.ExtensionId ORDER BY c.UpdatedDate DESC) AS rn
            FROM dbo.MarketplaceQuestionAiChannelSettings c
            JOIN dbo.CompanyExtensions ce ON ce.Id = c.CompanyExtensionId
            WHERE c.AiProviderId IS NOT NULL
        ) x
        WHERE x.rn = 1
          AND NOT EXISTS (SELECT 1 FROM dbo.MarketplaceQuestionAiModelMappings m WHERE m.ExtensionId = x.ExtensionId);

        ALTER TABLE dbo.MarketplaceQuestionAiChannelSettings DROP COLUMN AiProviderId;
        ALTER TABLE dbo.MarketplaceQuestionAiChannelSettings DROP COLUMN AiModelId;';

    COMMIT TRANSACTION;
END
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'AiProviderId') IS NOT NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP COLUMN AiProviderId;
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'AiModelId') IS NOT NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP COLUMN AiModelId;
GO
