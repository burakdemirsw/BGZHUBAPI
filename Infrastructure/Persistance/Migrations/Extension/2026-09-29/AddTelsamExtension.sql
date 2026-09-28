/*
    Telsam (SMS) extension tanımı ve bağlantı ayar tanımları.
      - API: POST {base_url}/sms/create-otp  (doğrulama kodu tek numaraya gider, tekil paket döner)
      - Kimlik doğrulama: Basic auth — base64(user_name:password)
      - sender: Telsam'da tanımlı gönderici adı (originator)
      - encoding: 0 Varsayılan, 1 Türkçe, 2 UTF-8
      - base_url varsayılanı https://sms.telsam.com.tr:9588 (API 9588 portundan yayınlanır)
    Kategori: 'sms' yoksa açılır.
    Script tekrar çalıştırılabilir; mevcut kayıtlara dokunmaz, yalnızca eksikleri ekler.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionCategories WHERE Code = N'sms')
        INSERT INTO dbo.ExtensionCategories (Id, Code, Name, Description, SortOrder, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'sms', N'SMS', N'SMS gönderim sağlayıcıları.', 60, 1, @Now, @Now);

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'telsam')
    BEGIN
        INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, PhotoUrl, Mention, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'telsam', N'Telsam', N'sms', NULL, N'telsam', 1, @Now, @Now);
    END;

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'telsam');

    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ExtensionId, s.[Key], N'connection', s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'user_name', N'Kullanıcı Adı',     N'text',     1, NULL,                              NULL,                              1),
        (N'password',  N'Şifre',             N'password', 1, NULL,                              NULL,                              2),
        (N'sender',    N'Gönderici Adı',     N'text',     1, N'Telsam''da tanımlı gönderici',   NULL,                              3),
        (N'encoding',  N'Kodlama',           N'number',   0, N'0 Varsayılan, 1 Türkçe, 2 UTF-8', N'0',                             4),
        (N'base_url',  N'API Adresi',        N'text',     0, N'https://sms.telsam.com.tr:9588', N'https://sms.telsam.com.tr:9588', 5)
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
