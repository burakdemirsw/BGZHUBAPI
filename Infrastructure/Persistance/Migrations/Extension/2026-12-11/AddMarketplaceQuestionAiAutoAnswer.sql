/*
    Soru & Cevap Merkezi: AI ayarı ve otomatik cevaplama.

    dbo.MarketplaceQuestionAiSettings          şirket başına tek satır: varsayılan AI sağlayıcı / model, varsayılan ton ve
                                               cevap uzunluğu
    dbo.MarketplaceQuestionAiChannelSettings   pazaryeri (CompanyExtension) başına: model (boşsa varsayılan), otomatik
                                               cevaplama açık/kapalı ve otomatik gönderilebilecek konular
    dbo.MarketplaceQuestionAiDrafts     soru başına son AI taslağı: kontrol bekliyor / gönderildi / hata
    dbo.MarketplaceQuestionKnowledgeSources  bilgi kaynakları; Type ile iki tür:
                                               knowledge   mağaza bilgisi (kargo, iade, beden kuralı…); AI önerileri
                                                           pasif gelir
                                               instruction AI talimatının bir bölümü; aktif bölümler SortOrder sırasıyla
                                                           birleşir, hiç kayıt yoksa servis koddaki varsayılan
                                                           bölümleri ekler (yalnız Sistem Yöneticisi değiştirir)

    AiProviderId / AiModelId için FK yoktur: model silinir ya da pasife alınırsa servis bunu görür ve hatayı
    taslağa / ekrana yazar (AiModels → AiProviders zinciriyle birden çok cascade yolu da oluşmaz).

    Önkoşul: dbo.Companies, dbo.CompanyExtensions, dbo.MarketplaceQuestions.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionAiSettings
    (
        Id                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionAiSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId            UNIQUEIDENTIFIER NOT NULL,
        AiProviderId         UNIQUEIDENTIFIER NULL,
        AiModelId            UNIQUEIDENTIFIER NULL,
        DefaultTone          NVARCHAR(20)     NOT NULL CONSTRAINT DF_MarketplaceQuestionAiSettings_DefaultTone DEFAULT N'friendly',
        DefaultLength        NVARCHAR(20)     NOT NULL CONSTRAINT DF_MarketplaceQuestionAiSettings_DefaultLength DEFAULT N'medium',
        CreatedDate          DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate          DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionAiSettings_CompanyId UNIQUE (CompanyId),
        CONSTRAINT FK_MarketplaceQuestionAiSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

-- İlk sürümde otomatik cevaplama şirket ayarındaydı; pazaryeri ayarına taşındı (kolonlar varsa düşer).
IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'IsAutoAnswerEnabled') IS NOT NULL
BEGIN
    ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP CONSTRAINT IF EXISTS DF_MarketplaceQuestionAiSettings_IsAutoAnswerEnabled;
    ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP COLUMN IsAutoAnswerEnabled;
END
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'AutoAnswerCategories') IS NOT NULL
BEGIN
    ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP CONSTRAINT IF EXISTS DF_MarketplaceQuestionAiSettings_AutoAnswerCategories;
    ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP COLUMN AutoAnswerCategories;
END
GO

-- Cevap uzunluğu (short / medium / long) tondan ayrıldı; eski "short" tonu samimi ton + kısa cevap olur.
IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'DefaultLength') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings ADD DefaultLength NVARCHAR(20) NOT NULL
        CONSTRAINT DF_MarketplaceQuestionAiSettings_DefaultLength DEFAULT N'medium';
GO

UPDATE dbo.MarketplaceQuestionAiSettings
SET DefaultTone = N'friendly', DefaultLength = N'short', UpdatedDate = SYSUTCDATETIME()
WHERE DefaultTone = N'short';
GO

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiChannelSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionAiChannelSettings
    (
        Id                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionAiChannelSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId            UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId   UNIQUEIDENTIFIER NOT NULL,
        AiProviderId         UNIQUEIDENTIFIER NULL,      -- boşsa şirket varsayılanı
        AiModelId            UNIQUEIDENTIFIER NULL,
        IsAutoAnswerEnabled  BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiChannelSettings_IsAutoAnswerEnabled DEFAULT 0,
        AutoAnswerCategories NVARCHAR(500)    NOT NULL CONSTRAINT DF_MarketplaceQuestionAiChannelSettings_AutoAnswerCategories DEFAULT N'',
        CreatedDate          DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiChannelSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate          DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiChannelSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionAiChannelSettings_CompanyExtensionId UNIQUE (CompanyExtensionId),
        CONSTRAINT FK_MarketplaceQuestionAiChannelSettings_CompanyExtensions FOREIGN KEY (CompanyExtensionId)
            REFERENCES dbo.CompanyExtensions (Id) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MarketplaceQuestionAiChannelSettings_Company_Auto'
               AND object_id = OBJECT_ID(N'dbo.MarketplaceQuestionAiChannelSettings'))
    CREATE INDEX IX_MarketplaceQuestionAiChannelSettings_Company_Auto ON dbo.MarketplaceQuestionAiChannelSettings (CompanyId, IsAutoAnswerEnabled);
GO

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiDrafts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionAiDrafts
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionAiDrafts PRIMARY KEY DEFAULT NEWID(),
        QuestionId     UNIQUEIDENTIFIER NOT NULL,
        CompanyId      UNIQUEIDENTIFIER NOT NULL,
        Status         NVARCHAR(20)     NOT NULL,      -- PENDING_REVIEW, SENT, FAILED
        AnswerText     NVARCHAR(MAX)    NOT NULL,
        Category       NVARCHAR(50)     NOT NULL,
        NeedsReview    BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiDrafts_NeedsReview DEFAULT 0,
        ReviewReason   NVARCHAR(1000)   NULL,
        HasProductInfo BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiDrafts_HasProductInfo DEFAULT 0,
        Model          NVARCHAR(200)    NULL,
        IsAutoSent     BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiDrafts_IsAutoSent DEFAULT 0,
        SentDate       DATETIME2        NULL,
        ErrorMessage   NVARCHAR(2000)   NULL,
        CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiDrafts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiDrafts_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionAiDrafts_QuestionId UNIQUE (QuestionId),
        CONSTRAINT FK_MarketplaceQuestionAiDrafts_MarketplaceQuestions FOREIGN KEY (QuestionId)
            REFERENCES dbo.MarketplaceQuestions (Id) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MarketplaceQuestionAiDrafts_Company_Status'
               AND object_id = OBJECT_ID(N'dbo.MarketplaceQuestionAiDrafts'))
    CREATE INDEX IX_MarketplaceQuestionAiDrafts_Company_Status ON dbo.MarketplaceQuestionAiDrafts (CompanyId, Status);
GO

-- Bilgi kaynakları: aktif olanlar cevap taslağına mağaza bilgisi olarak girer; AI önerileri pasif gelir.
IF OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeSources', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionKnowledgeSources
    (
        Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionKnowledgeSources PRIMARY KEY DEFAULT NEWID(),
        CompanyId     UNIQUEIDENTIFIER NOT NULL,
        Title         NVARCHAR(200)    NOT NULL,
        Content       NVARCHAR(2000)   NOT NULL,
        Category      NVARCHAR(50)     NOT NULL,      -- shipping, return, size, product, campaign, general
        ProductCode   NVARCHAR(100)    NULL,          -- doluysa yalnız bu ürünün sorularında
        IsActive      BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_IsActive DEFAULT 1,
        IsAiSuggested BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_IsAiSuggested DEFAULT 0,
        Type          NVARCHAR(20)     NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_Type DEFAULT N'knowledge',
        SortOrder     INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_SortOrder DEFAULT 0,
        CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_MarketplaceQuestionKnowledgeSources_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MarketplaceQuestionKnowledgeSources_Company_Active'
               AND object_id = OBJECT_ID(N'dbo.MarketplaceQuestionKnowledgeSources'))
    CREATE INDEX IX_MarketplaceQuestionKnowledgeSources_Company_Active ON dbo.MarketplaceQuestionKnowledgeSources (CompanyId, IsActive);
GO

-- Bilgi kaynağı tipi (knowledge / instruction) ve sırası sonradan eklendi; var olan kayıtlar "knowledge" olur.
IF COL_LENGTH(N'dbo.MarketplaceQuestionKnowledgeSources', N'Type') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionKnowledgeSources ADD Type NVARCHAR(20) NOT NULL
        CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_Type DEFAULT N'knowledge';
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionKnowledgeSources', N'SortOrder') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionKnowledgeSources ADD SortOrder INT NOT NULL
        CONSTRAINT DF_MarketplaceQuestionKnowledgeSources_SortOrder DEFAULT 0;
GO

-- Mağaza bilgileri (StorePolicy) ve AI talimatı (Instructions) ayar satırından bilgi kaynaklarına taşındı: doluysa
-- 2000 karakterlik parçalar halinde kayda dönüşür (mağaza bilgisi "knowledge", talimat "instruction"), sonra kolonlar
-- düşer. Kolon yoksa (taşınmışsa) hiçbir şey yapılmaz; kolon adları bu yüzden dinamik SQL'dedir.
IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'StorePolicy') IS NOT NULL
   OR COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'Instructions') IS NOT NULL
BEGIN
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'StorePolicy') IS NOT NULL
    BEGIN
        EXEC sp_executesql N'
            INSERT INTO dbo.MarketplaceQuestionKnowledgeSources
                (CompanyId, Title, Content, Category, ProductCode, IsActive, IsAiSuggested, Type, SortOrder)
            SELECT s.CompanyId,
                   CONCAT(N''Mağaza bilgileri'', CASE WHEN n.i > 0 THEN CONCAT(N'' ('', n.i + 1, N'')'') END),
                   SUBSTRING(s.StorePolicy, n.i * 2000 + 1, 2000),
                   N''general'', NULL, 1, 0, N''knowledge'', 0
            FROM dbo.MarketplaceQuestionAiSettings s
            CROSS JOIN (VALUES (0), (1)) n (i)
            WHERE LEN(LTRIM(RTRIM(s.StorePolicy))) > 0
              AND LEN(s.StorePolicy) > n.i * 2000;

            ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP COLUMN StorePolicy;';
    END

    IF COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'Instructions') IS NOT NULL
    BEGIN
        -- Şirketin talimat kaydı zaten varsa (servis varsayılan bölümleri eklemişse) özel metin eklenmez.
        EXEC sp_executesql N'
            INSERT INTO dbo.MarketplaceQuestionKnowledgeSources
                (CompanyId, Title, Content, Category, ProductCode, IsActive, IsAiSuggested, Type, SortOrder)
            SELECT s.CompanyId,
                   CONCAT(N''AI talimatı'', CASE WHEN n.i > 0 THEN CONCAT(N'' ('', n.i + 1, N'')'') END),
                   SUBSTRING(s.Instructions, n.i * 2000 + 1, 2000),
                   N''general'', NULL, 1, 0, N''instruction'', (n.i + 1) * 10
            FROM dbo.MarketplaceQuestionAiSettings s
            CROSS JOIN (VALUES (0), (1), (2), (3), (4), (5)) n (i)
            WHERE LEN(LTRIM(RTRIM(s.Instructions))) > 0
              AND LEN(s.Instructions) > n.i * 2000
              AND NOT EXISTS (SELECT 1 FROM dbo.MarketplaceQuestionKnowledgeSources k
                              WHERE k.CompanyId = s.CompanyId AND k.Type = N''instruction'');

            ALTER TABLE dbo.MarketplaceQuestionAiSettings DROP COLUMN Instructions;';
    END

    COMMIT TRANSACTION;
END
GO
