/*
    İdefix (pazaryeri kategorisi) extension tanımı ve bağlantı ayarları.
      - Kimlik doğrulama: X-API-KEY header'ı = base64(api_key:api_secret). Bilgiler satıcı panelinde
        Hesap Bilgilerim → Entegrasyon Bilgileri → Yeni API Oluştur ile alınır; prod ve stage için farklıdır.
      - pim_base_url: canlı https://merchantapi.idefix.com/pim, test https://ide-pimapi.idefiks.net/api/connector
      - oms_base_url: canlı https://merchantapi.idefix.com/oms, test https://ide-omsapi.idefiks.net/api/shipment/connect
        (test ortamı IP yetkilendirmesi ister).
    Script tekrar çalıştırılabilir; mevcut kayıtlara dokunmaz, yalnızca eksikleri ekler.
    AI tool tanımları koddan gelir: ExtensionFunctionTools senkronu (SyncFromCodeAsync) ile tabloya yazılır.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Now DATETIME2 = SYSUTCDATETIME();

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionCategories WHERE Code = N'pazaryeri')
        THROW 50001, N'dbo.ExtensionCategories içinde ''pazaryeri'' kategorisi yok; önce kategori açılmalıdır.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'idefix')
    BEGIN
        INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, PhotoUrl, Mention, IsActive, CreatedDate, UpdatedDate)
        VALUES (NEWID(), N'idefix', N'İdefix', N'pazaryeri', NULL, N'@idefix', 1, @Now, @Now);
    END;

    DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'idefix');

    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], CategoryCode, DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), @ExtensionId, s.[Key], N'connection', s.DisplayName, s.InputType, s.IsRequired, s.Placeholder, s.DefaultValue, s.SortOrder, 1, @Now, @Now
    FROM (VALUES
        (N'vendor_id',    N'Satıcı Id (Vendor Id)', N'text',     1, N'Satıcı panelindeki satıcı id',             NULL,                                    1),
        (N'api_key',      N'API Key',               N'text',     1, NULL,                                        NULL,                                    2),
        (N'api_secret',   N'API Secret Key',        N'password', 1, NULL,                                        NULL,                                    3),
        (N'pim_base_url', N'PIM API Adresi',        N'text',     0, N'https://merchantapi.idefix.com/pim',       N'https://merchantapi.idefix.com/pim',   4),
        (N'oms_base_url', N'OMS API Adresi',        N'text',     0, N'https://merchantapi.idefix.com/oms',       N'https://merchantapi.idefix.com/oms',   5)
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
