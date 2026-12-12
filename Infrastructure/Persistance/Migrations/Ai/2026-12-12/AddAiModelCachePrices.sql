/*
    AI modellerine önbellek fiyatı eklenir (1M token başına USD). Bu ayarlar yokken önbellekten okunan giriş de tam
    fiyattan sayılıyor, AI Kullanımı ve sohbet maliyeti olduğundan yüksek görünüyordu.

      cached_input_price : önbellekten okunan girişin fiyatı (boşsa giriş fiyatı sayılır)
      cache_write_price  : önbelleğe yazılan girişin fiyatı (ayrıca ücretlendirmeyen modelde boş bırakılır)

    Değerler OpenAI model sayfalarından (12.12.2026):
      gpt-6-luna   : giriş 0.10, önbellekten 0.01, önbelleğe yazma 0.125
      gpt-4.1-mini : giriş 0.40, önbellekten 0.10 (yazma ayrıca ücretlendirilmiyor)

    Geçmiş logların maliyeti (AiRequestLogs.CostUsd / LocalCost) değiştirilmez; yeni istekler doğru hesaplanır.
    Script tekrar çalıştırılabilir, elle değiştirilmiş değerin üzerine yazmaz. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();

    -- 1) Ayar tanımları: bütün modellere, var olan son ayarın arkasına
    DECLARE @Definitions TABLE
    (
        [Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT,
        DisplayName NVARCHAR(150) COLLATE DATABASE_DEFAULT,
        Placeholder NVARCHAR(300) COLLATE DATABASE_DEFAULT,
        SortOffset INT
    );

    INSERT INTO @Definitions VALUES
        (N'cached_input_price', N'Önbellekten Okunan Giriş Fiyatı (USD / 1M token)', N'Ör. 0.01; boşsa giriş fiyatı sayılır',      1),
        (N'cache_write_price',  N'Önbelleğe Yazma Fiyatı (USD / 1M token)',          N'Ayrıca ücretlendirilmiyorsa boş bırakın', 2);

    INSERT INTO dbo.AiModelSettingDefinitions
        (Id, AiModelId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), m.Id, d.[Key], d.DisplayName, N'number', 0, d.Placeholder, NULL, ISNULL(existing.MaxSortOrder, 0) + d.SortOffset, 1, @Now, @Now
    FROM dbo.AiModels m
    CROSS JOIN @Definitions d
    OUTER APPLY (SELECT MAX(x.SortOrder) AS MaxSortOrder FROM dbo.AiModelSettingDefinitions x WHERE x.AiModelId = m.Id) existing
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettingDefinitions x WHERE x.AiModelId = m.Id AND x.[Key] = d.[Key]);

    -- 2) Değerler
    DECLARE @Values TABLE
    (
        ModelCode NVARCHAR(200) COLLATE DATABASE_DEFAULT,
        [Key] NVARCHAR(120) COLLATE DATABASE_DEFAULT,
        Value NVARCHAR(50) COLLATE DATABASE_DEFAULT
    );

    INSERT INTO @Values VALUES
        (N'gpt-6-luna',   N'cached_input_price', N'0.01'),
        (N'gpt-6-luna',   N'cache_write_price',  N'0.125'),
        (N'gpt-4.1-mini', N'cached_input_price', N'0.10');

    INSERT INTO dbo.AiModelSettings (Id, AiModelId, AiModelSettingDefinitionId, Value, CreatedDate, UpdatedDate)
    SELECT NEWID(), m.Id, d.Id, v.Value, @Now, @Now
    FROM @Values v
    INNER JOIN dbo.AiModels m ON m.ModelCode = v.ModelCode
    INNER JOIN dbo.AiModelSettingDefinitions d ON d.AiModelId = m.Id AND d.[Key] = v.[Key]
    WHERE NOT EXISTS (SELECT 1 FROM dbo.AiModelSettings s WHERE s.AiModelId = m.Id AND s.AiModelSettingDefinitionId = d.Id);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
