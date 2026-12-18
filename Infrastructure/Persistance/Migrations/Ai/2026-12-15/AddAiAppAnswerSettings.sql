/*
    AI uygulamalarının cevap kuralları (AI Ayarları ekranı): internette arama, düşünme düzeyi ve bir sorunun sınırları.
    Şimdilik yalnız AI Sohbet okur.

    dbo.AiAppAnswerSettings  uygulama + şirket başına tek satır. CompanyId boşsa bütün şirketlerin ayarı; arama orada
                             kapalıysa hiçbir şirkette çalışmaz. Şirketin satırında boş sınır, genel ayarın değeridir. Hiç
                             satır yoksa arama kapalıdır ve davranış eskisi gibidir. Düşünme düzeyleri: low, medium, high,
                             xhigh, max (API: AiAnswerEfforts); arama ve sayfa sınırı en yüksek düzey içindir.
                             IsThinkingEnabled boşsa düşünme açıktır; kapalıyken düzey en fazla high olur.

    Ayrıca OpenAI ve Claude sağlayıcılarına "web_search_price" ayar tanımı eklenir: 1.000 aramanın USD ücreti (14.12.2026'da
    ikisinde de 10). Soru maliyetine ve AI kredisine girer; fiyat değişirse sağlayıcının ayarlarından düzeltilir.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiAppAnswerSettings.Tables.sql, AiCostSchemaInstaller);
    API'nin bu sürümü tablo olmadan AI Sohbet cevabı üretemez. Elle çalıştırmak da güvenlidir: tekrar çalıştırılabilir,
    elle değiştirilmiş değerin üzerine yazmaz, tek transaction içinde çalışır. Önkoşul: dbo.Companies, dbo.AiProviders.
    Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.AiAppAnswerSettings', N'U') IS NULL
        CREATE TABLE dbo.AiAppAnswerSettings
        (
            Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiAppAnswerSettings PRIMARY KEY DEFAULT NEWID(),
            AppCode               NVARCHAR(50)     NOT NULL,
            CompanyId             UNIQUEIDENTIFIER NULL,
            IsWebSearchEnabled    BIT              NOT NULL CONSTRAINT DF_AiAppAnswerSettings_IsWebSearchEnabled DEFAULT 0,
            MaxWebSearches        INT              NULL,
            MaxWebPages           INT              NULL,
            MaxCreditsPerQuestion DECIMAL(9, 2)    NULL,
            CreatedDate           DATETIME2        NOT NULL CONSTRAINT DF_AiAppAnswerSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate           DATETIME2        NOT NULL CONSTRAINT DF_AiAppAnswerSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT UQ_AiAppAnswerSettings_App_Company UNIQUE (AppCode, CompanyId),
            CONSTRAINT FK_AiAppAnswerSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
        );

    IF COL_LENGTH(N'dbo.AiAppAnswerSettings', N'DefaultEffort') IS NULL
        ALTER TABLE dbo.AiAppAnswerSettings ADD DefaultEffort VARCHAR(10) NULL;
    IF COL_LENGTH(N'dbo.AiAppAnswerSettings', N'MaxEffort') IS NULL
        ALTER TABLE dbo.AiAppAnswerSettings ADD MaxEffort VARCHAR(10) NULL;
    -- Düşünme aç / kapa (2026-12-18): boşsa şirkette genel ayarın değeri, genelde açık
    IF COL_LENGTH(N'dbo.AiAppAnswerSettings', N'IsThinkingEnabled') IS NULL
        ALTER TABLE dbo.AiAppAnswerSettings ADD IsThinkingEnabled BIT NULL;

    -- Sağlayıcının adı serbest yazılır ("Open AI", "Claude"); API de adı aynı şekilde tanır (AiProviderKind).
    INSERT INTO dbo.AiProviderSettingDefinitions
        (Id, AiProviderId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), p.Id, N'web_search_price', N'İnternette Arama Fiyatı (USD / 1.000 arama)', N'number', 0, N'Ör. 10', N'10', 50, 1,
           SYSUTCDATETIME(), SYSUTCDATETIME()
    FROM dbo.AiProviders p
    CROSS APPLY (SELECT LOWER(REPLACE(REPLACE(REPLACE(p.FirmDescription, N' ', N''), N'-', N''), N'_', N'')) AS Name) n
    WHERE (n.Name LIKE N'%openai%' OR n.Name LIKE N'%anthropic%' OR n.Name LIKE N'%claude%')
      AND NOT EXISTS (SELECT 1 FROM dbo.AiProviderSettingDefinitions d WHERE d.AiProviderId = p.Id AND d.[Key] = N'web_search_price');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
