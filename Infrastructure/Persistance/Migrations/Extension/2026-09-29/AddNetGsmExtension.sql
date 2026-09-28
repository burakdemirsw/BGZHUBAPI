/*
    NetGSM (SMS) extension tanımı ve bağlantı ayar tanımları.
      - Hesap bilgileri şirket bazındadır: CompanyExtensionSettings → user_name, password, message_header.
      - message_header NetGSM'de onaylı gönderici başlığıdır (originator); onaysız başlıkla gönderim reddedilir.
      - base_url yalnızca test/alternatif uç için; boşsa https://api.netgsm.com.tr kullanılır.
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

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'netgsm')
    BEGIN
        INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, PhotoUrl, Mention, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'netgsm', N'NetGSM', N'sms', NULL, N'netgsm', 1, @Now, @Now);
    END;

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'netgsm');

    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ExtensionId, s.[Key], N'connection', s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'user_name',      N'Kullanıcı Adı (abone no)', N'text',     1, NULL,                          NULL,                         1),
        (N'password',       N'Şifre',                    N'password', 1, NULL,                          NULL,                         2),
        (N'message_header', N'Gönderici Başlığı',        N'text',     1, N'NetGSM''de onaylı başlık',   NULL,                         3),
        (N'base_url',       N'API Adresi',               N'text',     0, N'https://api.netgsm.com.tr',  N'https://api.netgsm.com.tr', 4)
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
