/*
    Trendyol E-Faturam (InvoiceIntegrator kategorisi) extension tanımı ve ayar tanımları.
      - Kimlik doğrulama: email + password ile POST /api/auth/signin → x-access-token (servis önbellekler).
      - company_id / user_id boşsa token claim'lerinden okunur; token'da yoksa elle girilmelidir.
      - base_url: canlı https://apigateway.trendyolecozum.com, test https://stage-apigateway.trendyolefaturam.com
    Script tekrar çalıştırılabilir; mevcut kayıtlara dokunmaz, yalnızca eksikleri ekler.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'trendyolefaturam')
    BEGIN
        INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, Category, PhotoUrl, Mention, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'trendyolefaturam', N'Trendyol E-Faturam', N'InvoiceIntegrator', NULL, N'efaturam', 1, @Now, @Now);
    END;

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'trendyolefaturam');

    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ExtensionId, s.[Key], s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'email',      N'E-posta',             N'text',     1, N'kullanici@firma.com',                             NULL,                                       1),
        (N'password',   N'Şifre',               N'password', 1, NULL,                                               NULL,                                       2),
        (N'base_url',   N'API Adresi',          N'text',     0, N'https://apigateway.trendyolecozum.com',           N'https://apigateway.trendyolecozum.com',   3),
        (N'source',     N'Kaynak (source)',     N'text',     0, N'PORTAL | WEB | MOBILE | PARTNER',                 N'WEB',                                     4),
        (N'company_id', N'E-Faturam Firma Id',  N'text',     0, N'Boşsa token''dan okunur',                         NULL,                                       5),
        (N'user_id',    N'E-Faturam Kullanıcı Id', N'text',  0, N'Boşsa token''dan okunur',                         NULL,                                       6)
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
