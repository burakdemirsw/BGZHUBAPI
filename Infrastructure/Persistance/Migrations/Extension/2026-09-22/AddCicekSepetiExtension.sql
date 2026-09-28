/*
    Çiçeksepeti pazaryeri extension tanımı ve bağlantı ayarları.

      - Tüm istekler x-api-key header'ı ile; User-Agent "SatıcıId" veya entegratörle "SatıcıId-EntegratörAdı"
        (satıcı panelinde Hesap Yönetimi > Entegrasyon Bilgilerim).
      - base_url: canlı https://apis.ciceksepeti.com/api/v1/, test https://sandbox-apis.ciceksepeti.com/api/v1/
        (test ve canlı için farklı API key verilir).

    Kategori: trendyol extension'ının kategorisi (pazaryeri) kullanılır; yoksa "marketplace" açılır.
    Önkoşul: Migrations/Extension/AddExtensionCategories.sql ve AddExtensionSettingCategories.sql.
    İdempotenttir; mevcut kayıtlara dokunmaz, yalnızca eksikleri ekler. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();
    DECLARE @CategoryCode NVARCHAR(50) =
        COALESCE((SELECT CategoryCode FROM dbo.ExtensionDefinitions WHERE Code = N'trendyol'), N'marketplace');

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionCategories WHERE Code = @CategoryCode)
        INSERT INTO dbo.ExtensionCategories (Id, Code, Name, SortOrder, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), @CategoryCode, N'Pazaryeri', 0, 1, @Now, @Now);

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'ciceksepeti')
        INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, PhotoUrl, Mention, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'ciceksepeti', N'Çiçeksepeti', @CategoryCode, NULL, N'ciceksepeti', 1, @Now, @Now);

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'ciceksepeti');

    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ExtensionId, s.[Key], N'connection', s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'api_key',         N'API Key (x-api-key)', N'password', 1, NULL,                                       NULL,                                     1),
        (N'seller_id',       N'Satıcı Id',           N'text',     0, N'User-Agent için satıcı id',               NULL,                                     2),
        (N'integrator_name', N'Entegratör Adı',      N'text',     0, N'Entegratörle çalışılıyorsa (User-Agent)', NULL,                                     3),
        (N'base_url',        N'API Adresi',          N'text',     0, N'https://apis.ciceksepeti.com/api/v1/',    N'https://apis.ciceksepeti.com/api/v1/',  4)
    ) AS s([Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.ExtensionSettingDefinitions d
        WHERE d.ExtensionId = @ExtensionId AND d.[Key] = s.[Key] COLLATE DATABASE_DEFAULT
    );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
