/*
    CompanyNebimConnections kaldırılır; Nebim SQL bağlantısı "nebim" extension ayarına (sql_connection_string) taşınır.
      1) nebim extension'ına sql_connection_string ayar tanımı eklenir (ExtensionSettingDefinitions).
      2) Şirket başına en son güncellenen aktif bağlantı CompanyExtensionSettings'e yazılır (şirkette bu anahtar yoksa).
      3) CompanyNebimConnections tablosu kaldırılır.

    Not: Uygulama bağlantıyı yalnızca nebim extension'ı şirkette aktifse (CompanyExtensions.IsEnabled = 1) okur;
    değilse appsettings ConnectionStrings:NebimDb kullanılır. Script extension'ı kendisi aktifleştirmez.

    Script tekrar çalıştırılabilir ve tek transaction içinde çalışır; hata olursa hiçbir değişiklik kalmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();
    DECLARE @NebimExtensionId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');

    IF @NebimExtensionId IS NULL
        THROW 50001, N'nebim extension tanımı (ExtensionDefinitions.Code = nebim) bulunamadı; bağlantılar taşınamaz.', 1;

    -- ══════════════════════════════════════════════════════════════
    -- 1) AYAR TANIMI
    -- ══════════════════════════════════════════════════════════════

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @NebimExtensionId AND [Key] = N'sql_connection_string')
    BEGIN
        INSERT INTO dbo.ExtensionSettingDefinitions
            (Id, ExtensionId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
        SELECT NEWID(), @NebimExtensionId, N'sql_connection_string', N'SQL Bağlantı Cümlesi', N'text', 0,
               N'Data Source=...;Database=...;User ID=...;Password=...;TrustServerCertificate=True', NULL,
               COALESCE(MAX(d.SortOrder), 0) + 1, 1, @Now, @Now
        FROM dbo.ExtensionSettingDefinitions d
        WHERE d.ExtensionId = @NebimExtensionId;
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 2) VERİ TAŞIMA + 3) TABLONUN KALDIRILMASI
    -- ══════════════════════════════════════════════════════════════

    IF OBJECT_ID(N'dbo.CompanyNebimConnections', N'U') IS NOT NULL
    BEGIN
        -- Şirkette birden fazla aktif kayıt varsa en son güncellenen alınır.
        INSERT INTO dbo.CompanyExtensionSettings (Id, CompanyId, ExtensionId, [Key], Value, CreatedDate, UpdatedDate)
        SELECT NEWID(), x.CompanyId, @NebimExtensionId, N'sql_connection_string', x.ConnectionString, @Now, @Now
        FROM
        (
            SELECT c.CompanyId, LTRIM(RTRIM(c.ConnectionString)) AS ConnectionString,
                   ROW_NUMBER() OVER (PARTITION BY c.CompanyId ORDER BY c.UpdatedDate DESC) AS RowNumber
            FROM dbo.CompanyNebimConnections c
            WHERE c.IsActive = 1
              AND LTRIM(RTRIM(c.ConnectionString)) <> N''
        ) x
        WHERE x.RowNumber = 1
          AND NOT EXISTS
          (
              SELECT 1
              FROM dbo.CompanyExtensionSettings s
              WHERE s.CompanyId = x.CompanyId
                AND s.ExtensionId = @NebimExtensionId
                AND s.[Key] = N'sql_connection_string'
          );

        DROP TABLE dbo.CompanyNebimConnections;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
