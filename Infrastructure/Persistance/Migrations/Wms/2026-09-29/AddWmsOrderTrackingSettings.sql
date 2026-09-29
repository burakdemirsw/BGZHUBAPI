/*
    WmsOrderTrackingSettingDefinitions + WmsOrderTrackingSettings:
    müşteriye açık sipariş takip / iade ekranının ayarları.

    Ayarın varlığı, tipi, giriş biçimi ve varsayılanı tanım tablosundadır (ExtensionSettingDefinition deseni);
    şirketin verdiği değer ayrı tablodadır. Yeni ayar eklemek satır eklemektir, şema değişmez.
    Çözümleme sırası: şirket değeri → tanımın DefaultValue'su (marka adında ikisi de boşsa dbo.Companies adı).

    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

IF @SystemUserId IS NULL
BEGIN
    RAISERROR(N'dbo.Users bos; once kullanici olusturulmali.', 16, 1);
    SET NOEXEC ON;
END
GO

-- Önceki sürümde ayarlar tek tabloda sabit kolonlardı (BrandName, LogoUrl, SmsExtensionCode);
-- tanım + değer yapısına geçildiği için o tablo kaldırılır.
IF OBJECT_ID(N'dbo.WmsOrderTrackingSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WmsOrderTrackingSettings', N'BrandName') IS NOT NULL
    DROP TABLE dbo.WmsOrderTrackingSettings;
GO

IF OBJECT_ID(N'dbo.WmsOrderTrackingSettingDefinitions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderTrackingSettingDefinitions
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderTrackingSettingDefinitions PRIMARY KEY DEFAULT NEWID(),
        SettingKey                  NVARCHAR(100)    NOT NULL,
        DisplayName                 NVARCHAR(150)    NOT NULL,
        Description                 NVARCHAR(500)    NULL,
        DataType                    NVARCHAR(20)     NOT NULL DEFAULT N'string',
        InputType                   NVARCHAR(40)     NOT NULL DEFAULT N'text',
        IsRequired                  BIT              NOT NULL DEFAULT 0,
        Placeholder                 NVARCHAR(300)    NULL,
        DefaultValue                NVARCHAR(1000)   NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderTrackingSettingDefinitions_SettingKey UNIQUE (SettingKey),
        CONSTRAINT CK_WmsOrderTrackingSettingDefinitions_DataType CHECK (DataType IN (N'string', N'int', N'decimal', N'bool')),
        CONSTRAINT FK_WmsOrderTrackingSettingDefinitions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderTrackingSettingDefinitions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.WmsOrderTrackingSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderTrackingSettings
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderTrackingSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        SettingKey                  NVARCHAR(100)    NOT NULL,
        SettingValue                NVARCHAR(1000)   NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderTrackingSettings_Company UNIQUE (CompanyId, SettingKey),
        CONSTRAINT FK_WmsOrderTrackingSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderTrackingSettings_Definition FOREIGN KEY (SettingKey) REFERENCES dbo.WmsOrderTrackingSettingDefinitions (SettingKey) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOrderTrackingSettings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderTrackingSettings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

DECLARE @SeedUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

MERGE dbo.WmsOrderTrackingSettingDefinitions AS target
USING (VALUES
    (N'brand_name',         N'Marka Adı',          N'Doğrulama ekranında gösterilen ad; boşsa şirketin adı kullanılır.', N'string', N'text',   0, NULL, 10),
    (N'logo_url',           N'Logo Adresi',        N'Doğrulama ekranında gösterilen logonun URL''si.',                    N'string', N'url',    0, NULL, 20),
    (N'sms_extension_code', N'SMS Sağlayıcı Kodu', N'Doğrulama SMS''ini gönderecek extension kodu (netgsm, telsam).',     N'string', N'select', 0, NULL, 30),
    (N'return_shipping_day_limit', N'İade Gönderim Süresi (gün)', N'İade talebinden sonra paketin kargoya verilmesi için tanınan gün sayısı.', N'int', N'number', 0, N'7', 40),
    (N'return_claim_approved_sms', N'İade Onay SMS Metni', N'İade talebi onaylandığında müşteriye gidecek metin. Yer tutucular: {claimNumber}, {orderNumber}, {brandName}, {note}.', N'string', N'text', 0, N'{brandName} - {claimNumber} numarali iade talebiniz onaylandi. Siparis: {orderNumber}', 50),
    (N'return_claim_rejected_sms', N'İade Ret SMS Metni', N'İade talebi reddedildiğinde müşteriye gidecek metin. Yer tutucular: {claimNumber}, {orderNumber}, {brandName}, {note}.', N'string', N'text', 0, N'{brandName} - {claimNumber} numarali iade talebiniz reddedildi. Siparis: {orderNumber}', 60)
) AS source (SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
ON target.SettingKey = source.SettingKey
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
    VALUES (NEWID(), @SeedUserId, @SeedUserId, source.SettingKey, source.DisplayName, source.Description,
            source.DataType, source.InputType, source.IsRequired, source.DefaultValue, source.SortOrder);
GO

SET NOEXEC OFF;
GO
