/*
    AI uygulamalarının modeli: her uygulamanın (AI Sohbet, Soru & Cevap Merkezi, E-Ticaret AI Asistanı) AI Ayarları'nda
    seçilen sağlayıcı / model. Ayrı asistan kaydı (dbo.AiAssistants) artık kullanılmaz.

    dbo.AiAppModelSettings   uygulama + şirket başına tek satır. CompanyId boşsa uygulamanın bütün şirketler için
                             varsayılanı; AiModelId boşsa sağlayıcının modelleri öncelik sırasıyla denenir. Çözüm sırası:
                             şirketin satırı → genel satır → ilk aktif sağlayıcının modelleri. Sağlayıcı / model için FK
                             yoktur: pasife alınan ya da silinen seçimi servis atlar.

    Ayrıca:
    - dbo.AiMessages.AssistantId boş olabilir hâle gelir (yeni mesajlarda asistan yok; eski kayıtlarda dolu kalır).
    - Bir kerelik veri taşıma (tabloya MigratedFromAssistants özelliği yazılır, tekrar çalışmaz):
        AI_CHAT               şirketin AI Sohbet Ayarları'ndaki modeli (dbo.AiChatSettings), yoksa şirketin en eski
                              aktif asistanının sağlayıcı / modeli.
        STOREFRONT_ASSISTANT  widget'ta seçilen sağlayıcı / model (dbo.StorefrontWidgets), yoksa şirketin en eski aktif
                              asistanınınki.
      Soru & Cevap'ın pazaryeri eşleştirmeleri (dbo.MarketplaceQuestionAiModelMappings) olduğu gibi kalır.
    - Eski tablolar / kolonlar (AiChatSettings, AiAssistants, StorefrontWidgets.AiProviderId / AiModelId) yedek olarak
      durur; API onları okumaz.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiAppModelSettings.Tables.sql, AiCostSchemaInstaller);
    API'nin bu sürümü tablo olmadan AI cevabı üretemez. Elle çalıştırmak da güvenlidir: tekrar çalıştırılabilir ve tek
    transaction içinde çalışır. Önkoşul: dbo.Companies, dbo.AiModels. Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez
    kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.AiAppModelSettings', N'U') IS NULL
        CREATE TABLE dbo.AiAppModelSettings
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiAppModelSettings PRIMARY KEY DEFAULT NEWID(),
            AppCode      NVARCHAR(50)     NOT NULL,
            CompanyId    UNIQUEIDENTIFIER NULL,
            AiProviderId UNIQUEIDENTIFIER NOT NULL,
            AiModelId    UNIQUEIDENTIFIER NULL,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_AiAppModelSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_AiAppModelSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT UQ_AiAppModelSettings_App_Company UNIQUE (AppCode, CompanyId),
            CONSTRAINT FK_AiAppModelSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
        );

    -- Yeni AI mesajları asistansız yazılır.
    IF EXISTS (SELECT 1 FROM sys.columns
               WHERE object_id = OBJECT_ID(N'dbo.AiMessages') AND name = N'AssistantId' AND is_nullable = 0)
        ALTER TABLE dbo.AiMessages ALTER COLUMN AssistantId UNIQUEIDENTIFIER NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.extended_properties
                   WHERE class = 1 AND minor_id = 0 AND name = N'MigratedFromAssistants'
                     AND major_id = OBJECT_ID(N'dbo.AiAppModelSettings'))
    BEGIN
        -- Şirketin en eski aktif asistanı (eski varsayılan).
        DECLARE @assistants TABLE (CompanyId UNIQUEIDENTIFIER PRIMARY KEY, AiProviderId UNIQUEIDENTIFIER, AiModelId UNIQUEIDENTIFIER);
        IF OBJECT_ID(N'dbo.AiAssistants', N'U') IS NOT NULL
            INSERT INTO @assistants (CompanyId, AiProviderId, AiModelId)
            SELECT a.CompanyId, a.AiProviderId, a.AiModelId
            FROM (SELECT CompanyId, AiProviderId, AiModelId,
                         ROW_NUMBER() OVER (PARTITION BY CompanyId ORDER BY CreatedDate) AS rn
                  FROM dbo.AiAssistants
                  WHERE IsBlocked = 0) a
            WHERE a.rn = 1;

        -- AI Sohbet: AI Sohbet Ayarları'ndaki model.
        IF OBJECT_ID(N'dbo.AiChatSettings', N'U') IS NOT NULL
            INSERT INTO dbo.AiAppModelSettings (AppCode, CompanyId, AiProviderId, AiModelId)
            SELECT N'AI_CHAT', s.CompanyId, m.AiProviderId, s.AiModelId
            FROM dbo.AiChatSettings s
            JOIN dbo.AiModels m ON m.Id = s.AiModelId
            WHERE NOT EXISTS (SELECT 1 FROM dbo.AiAppModelSettings x WHERE x.AppCode = N'AI_CHAT' AND x.CompanyId = s.CompanyId);

        -- AI Sohbet: ayarı olmayan şirkette asistanın modeli.
        INSERT INTO dbo.AiAppModelSettings (AppCode, CompanyId, AiProviderId, AiModelId)
        SELECT N'AI_CHAT', a.CompanyId, a.AiProviderId, a.AiModelId
        FROM @assistants a
        WHERE EXISTS (SELECT 1 FROM dbo.Companies c WHERE c.Id = a.CompanyId)
          AND NOT EXISTS (SELECT 1 FROM dbo.AiAppModelSettings x WHERE x.AppCode = N'AI_CHAT' AND x.CompanyId = a.CompanyId);

        -- E-Ticaret AI Asistanı: widget'ın modeli, yoksa asistanınki (kolonlar eski kurulumlarda olmayabilir).
        IF COL_LENGTH(N'dbo.StorefrontWidgets', N'AiProviderId') IS NOT NULL
           AND COL_LENGTH(N'dbo.StorefrontWidgets', N'AiModelId') IS NOT NULL
        BEGIN
            DECLARE @storefront TABLE (CompanyId UNIQUEIDENTIFIER PRIMARY KEY, AiProviderId UNIQUEIDENTIFIER, AiModelId UNIQUEIDENTIFIER);
            INSERT INTO @storefront (CompanyId, AiProviderId, AiModelId)
            EXEC sys.sp_executesql N'
                SELECT w.CompanyId, w.AiProviderId, w.AiModelId
                FROM (SELECT CompanyId, AiProviderId, AiModelId,
                             ROW_NUMBER() OVER (PARTITION BY CompanyId ORDER BY CreatedDate) AS rn
                      FROM dbo.StorefrontWidgets
                      WHERE AiProviderId IS NOT NULL) w
                WHERE w.rn = 1;';

            INSERT INTO dbo.AiAppModelSettings (AppCode, CompanyId, AiProviderId, AiModelId)
            SELECT N'STOREFRONT_ASSISTANT', s.CompanyId, s.AiProviderId, s.AiModelId
            FROM @storefront s
            WHERE EXISTS (SELECT 1 FROM dbo.Companies c WHERE c.Id = s.CompanyId)
              AND NOT EXISTS (SELECT 1 FROM dbo.AiAppModelSettings x WHERE x.AppCode = N'STOREFRONT_ASSISTANT' AND x.CompanyId = s.CompanyId);
        END

        IF OBJECT_ID(N'dbo.StorefrontWidgets', N'U') IS NOT NULL
            INSERT INTO dbo.AiAppModelSettings (AppCode, CompanyId, AiProviderId, AiModelId)
            SELECT DISTINCT N'STOREFRONT_ASSISTANT', a.CompanyId, a.AiProviderId, a.AiModelId
            FROM @assistants a
            WHERE EXISTS (SELECT 1 FROM dbo.StorefrontWidgets w WHERE w.CompanyId = a.CompanyId)
              AND EXISTS (SELECT 1 FROM dbo.Companies c WHERE c.Id = a.CompanyId)
              AND NOT EXISTS (SELECT 1 FROM dbo.AiAppModelSettings x WHERE x.AppCode = N'STOREFRONT_ASSISTANT' AND x.CompanyId = a.CompanyId);

        EXEC sys.sp_addextendedproperty
            @name = N'MigratedFromAssistants', @value = N'2026-12-12',
            @level0type = N'SCHEMA', @level0name = N'dbo',
            @level1type = N'TABLE', @level1name = N'AiAppModelSettings';
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
