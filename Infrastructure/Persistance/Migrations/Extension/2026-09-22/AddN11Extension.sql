/*
    n11 pazaryeri extension tanımı ve bağlantı ayarları.

      - Sipariş / ürün / fiyat-stok / kategori: REST (https://api.n11.com), appKey + appSecret header'ı.
      - Müşteri soruları, iadeler, fatura linki: SOAP (ws/productService, ws/returnService, ws/sellerInvoiceService),
        appKey + appSecret gövdedeki auth elemanında (ExtensionRequestLogs'a appSecret maskeli yazılır).
      - integrator: fiyat/stok güncelleme isteğindeki payload.integrator değeri; boşsa "AIMessage".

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

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'n11')
        INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, PhotoUrl, Mention, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'n11', N'n11', @CategoryCode, NULL, N'n11', 1, @Now, @Now);

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'n11');

    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ExtensionId, s.[Key], N'connection', s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'api_key',    N'API Key (appKey)',       N'text',     1, N'n11 mağaza API anahtarı',    NULL,                      1),
        (N'api_secret', N'API Secret (appSecret)', N'password', 1, NULL,                           NULL,                      2),
        (N'base_url',   N'API Adresi',             N'text',     0, N'https://api.n11.com/',        N'https://api.n11.com/',   3),
        (N'integrator', N'Entegratör Adı',         N'text',     0, N'Fiyat/stok isteğindeki integrator', N'AIMessage',     4)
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
