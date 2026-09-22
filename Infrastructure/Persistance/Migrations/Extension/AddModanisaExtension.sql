/*
    Modanisa (pazaryeri) extension tanımı ve bağlantı ayar tanımları.
      - Kimlik doğrulama: Basic auth (username:password, Modanisa tarafından verilir).
      - User-Agent: "{username} - {integrator_name}"; integrator_name boşsa "SelfIntegration".
      - base_url: canlı https://marketplace.modanisa.com/api/marketplace,
                  test  https://marketplace-stg.modanisa.com/api/marketplace (sunucu IP'si Modanisa'ya bildirilmeli)
    Kategori, Trendyol tanımının kategorisinden alınır (yoksa 'marketplace').
    Script tekrar çalıştırılabilir; mevcut kayıtlara dokunmaz, yalnızca eksikleri ekler.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();
    DECLARE @CategoryCode NVARCHAR(50) = COALESCE(
        (SELECT CategoryCode FROM dbo.ExtensionDefinitions WHERE Code = N'trendyol'),
        (SELECT Code FROM dbo.ExtensionCategories WHERE Code = N'marketplace'),
        N'other');

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'modanisa')
    BEGIN
        INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, PhotoUrl, Mention, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'modanisa', N'Modanisa', @CategoryCode, NULL, N'modanisa', 1, @Now, @Now);
    END;

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'modanisa');

    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ExtensionId, s.[Key], N'connection', s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'username',        N'Kullanıcı Adı',       N'text',     1, NULL,                                                 NULL,                                                  1),
        (N'password',        N'Şifre',               N'password', 1, NULL,                                                 NULL,                                                  2),
        (N'integrator_name', N'Entegratör Firma',    N'text',     0, N'Boşsa SelfIntegration',                            NULL,                                                  3),
        (N'base_url',        N'API Adresi',          N'text',     0, N'https://marketplace.modanisa.com/api/marketplace', N'https://marketplace.modanisa.com/api/marketplace',    4)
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
