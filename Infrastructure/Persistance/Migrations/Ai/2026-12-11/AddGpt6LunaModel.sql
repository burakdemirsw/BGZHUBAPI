/*
    Open AI'a gpt-6-luna modeli eklenir (gpt-4.1-mini 14.01.2027'de kapanıyor; OpenAI'ın önerdiği yerine geçen model).

    gpt-6-luna bir "düşünme" (reasoning) modelidir:
      - reasoning_effort ayarı eklenir (none | low | medium | high | xhigh | max); değer low.
        OpenAiClientService bunu Responses API isteğine reasoning.effort olarak koyar.
      - temperature / top_p için değer yazılmaz: düşünme modellerinde desteklenmeyebilir, boşsa istekte gönderilmez.
      - Fiyat (1M token başına USD): giriş 0.10, çıkış 0.50. Bağlam 1.05M, en fazla 128K çıkış.

    Model PriorityOrder 2 ile eklenir: gpt-4.1-mini varsayılan kalır; model seçimi AI Ayarları'ndan yapılır.
    Önkoşul: dbo.AiProviders'ta 'Open AI' sağlayıcısı (FirmDescription).
    Script tekrar çalıştırılabilir ve tek transaction içinde çalışır. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();
    DECLARE @ProviderId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.AiProviders WHERE FirmDescription = N'Open AI');
    IF @ProviderId IS NULL
        THROW 50010, N'Open AI sağlayıcısı (AiProviders.FirmDescription = ''Open AI'') bulunamadı.', 1;

    -- 1) Model
    IF NOT EXISTS (SELECT 1 FROM dbo.AiModels WHERE AiProviderId = @ProviderId AND ModelCode = N'gpt-6-luna')
        INSERT INTO dbo.AiModels (Id, AiProviderId, Name, ModelCode, ContextWindow, IsBlocked, CreatedDate, UpdatedDate, PriorityOrder)
        VALUES (NEWID(), @ProviderId, N'gpt-6-luna', N'gpt-6-luna', 1050000, 0, GETDATE(), GETDATE(), 2);

    DECLARE @ModelId UNIQUEIDENTIFIER =
        (SELECT TOP (1) Id FROM dbo.AiModels WHERE AiProviderId = @ProviderId AND ModelCode = N'gpt-6-luna');

    -- 2) Ayar tanımları (diğer modellerle aynı anahtarlar + reasoning_effort)
    DECLARE @Definitions TABLE
    (
        [Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT,
        DisplayName NVARCHAR(150) COLLATE DATABASE_DEFAULT,
        InputType NVARCHAR(30) COLLATE DATABASE_DEFAULT,
        Placeholder NVARCHAR(300) COLLATE DATABASE_DEFAULT,
        SortOrder INT
    );

    INSERT INTO @Definitions VALUES
        (N'temperature',        N'Temperature',                   N'number', N'Düşünme modelinde boş bırakın',                          1),
        (N'top_p',              N'Top P',                         N'number', N'Düşünme modelinde boş bırakın',                          2),
        (N'input_token_limit',  N'Giriş Token Limiti',            N'number', N'Ör. 128000',                                             3),
        (N'output_token_limit', N'Çıkış Token Limiti',            N'number', N'Ör. 4096 (LLM isteğine max_tokens olarak gider)',        4),
        (N'input_price',        N'Giriş Fiyatı (USD / 1M token)', N'number', N'Ör. 0.40',                                               5),
        (N'output_price',       N'Çıkış Fiyatı (USD / 1M token)', N'number', N'Ör. 1.60',                                               6),
        (N'reasoning_effort',   N'Düşünme Seviyesi',              N'text',   N'none | low | medium | high (yalnız düşünme modelleri)', 7);

    INSERT INTO dbo.AiModelSettingDefinitions
        (Id, AiModelId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ModelId, d.[Key], d.DisplayName, d.InputType, 0, d.Placeholder, NULL, d.SortOrder, 1, @Now, @Now
    FROM @Definitions d
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettingDefinitions x WHERE x.AiModelId = @ModelId AND x.[Key] = d.[Key]);

    -- 3) Değerler (temperature / top_p yazılmaz). Elle değiştirilmiş değerin üzerine yazılmaz.
    DECLARE @Values TABLE ([Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT, Value NVARCHAR(50) COLLATE DATABASE_DEFAULT);
    INSERT INTO @Values VALUES
        (N'input_token_limit',  N'922000'),
        (N'output_token_limit', N'128000'),
        (N'input_price',        N'0.10'),
        (N'output_price',       N'0.50'),
        (N'reasoning_effort',   N'low');

    INSERT INTO dbo.AiModelSettings (Id, AiModelId, AiModelSettingDefinitionId, Value, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ModelId, d.Id, v.Value, @Now, @Now
    FROM @Values v
    INNER JOIN dbo.AiModelSettingDefinitions d ON d.AiModelId = @ModelId AND d.[Key] = v.[Key]
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettings s WHERE s.AiModelId = @ModelId AND s.AiModelSettingDefinitionId = d.Id);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
