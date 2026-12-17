/*
    Nebim eklentisine SQL Server bağlantısının ayar tanımları (Nebim Integrator'ı olmayan müşteri için).
      - use_sql_connection: "SQL bağlantısını kullan" (açık / kapalı, varsayılan kapalı). Açıkken API Nebim veritabanına doğrudan
        bağlanır, kapalıyken ya da kaydı yokken Integrator kullanılır.
      - sql_server, sql_username, sql_password: yalnız ayar açıkken kullanılır. Veritabanı adı Integrator ile ortaktır (databaseName).
      - Alanlar burada zorunlu işaretlenmez: ayar kapalıyken istenmezler. Açıkken zorunlu oldukları client'tadır
        (utils/extension-connection-switch), API eksik bilgiyi bağlanırken söyler.
    Çalışma sırası: API ve client yayınlandıktan sonra. Daha önce çalışırsa ayar ekranda görünür ama işe yaramaz.
    Script tekrar çalıştırılabilir; mevcut kayıtlara dokunmaz, yalnızca eksikleri ekler.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');

IF @ExtensionId IS NULL
    THROW 50000, N'nebim eklentisi bulunamadı.', 1;

INSERT INTO dbo.ExtensionSettingDefinitions
    (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), @ExtensionId, s.[Key], N'connection', s.DisplayName, s.InputType, 0, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
FROM (VALUES
    (N'use_sql_connection', N'SQL bağlantısını kullan', N'checkbox', NULL,                  N'false', 0),
    (N'sql_server',         N'SQL Sunucu Adresi',       N'text',     N'85.10.20.30,1433',   NULL,     1),
    (N'sql_username',       N'SQL Kullanıcı Adı',       N'text',     NULL,                  NULL,     3),
    (N'sql_password',       N'SQL Şifresi',             N'password', NULL,                  NULL,     4)
) AS s([Key], DisplayName, InputType, Placeholder, DefaultValue, SortOrder)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.ExtensionSettingDefinitions d
    WHERE d.ExtensionId = @ExtensionId AND d.[Key] = s.[Key] COLLATE DATABASE_DEFAULT
);
