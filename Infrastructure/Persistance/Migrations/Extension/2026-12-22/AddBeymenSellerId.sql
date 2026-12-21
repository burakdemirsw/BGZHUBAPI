/*
    Beymen bağlantısına Satıcı Id (seller_id) alanı.

      - Beymen'in mağazaya verdiği satıcı numarası (rakam). Beymen Partner API'si istekte satıcı numarası istemez
        (yalnız Basic auth: api_key:api_secret); alan bilgi olarak tutulur, zorunlu değildir.

    İdempotenttir; alan varsa dokunmaz. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'beymen');

IF @ExtensionId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @ExtensionId AND [Key] = N'seller_id')
    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), @ExtensionId, N'seller_id', N'connection', N'Satıcı Id', N'text', 0, N'Beymen satıcı numarası', NULL, 3, 1, @Now, @Now);
