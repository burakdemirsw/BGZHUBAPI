/*
    WmsOrderTrackingSettingDefinitions: iade talebi olusturma SMS metni.

      return_claim_created_sms -> iade talebi acildiginda musteriye giden metin.
      Yer tutucular: {claimNumber}, {orderNumber}, {brandName}, {note} (musteri notu).
      Sirket degeri WmsOrderTrackingSettings'tedir; bossa tanimin varsayilani, tanim yoksa koddaki metin kullanilir.

    Kurulu veritabani icin calistirilir. Script tekrar calistirilabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsOrderTrackingSettingDefinitions', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsOrderTrackingSettingDefinitions yok; once Wms/2026-09-29/AddWmsOrderTrackingSettings.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @SeedUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

IF @SeedUserId IS NULL
BEGIN
    RAISERROR(N'dbo.Users bos; once kullanici olusturulmali.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @UserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

MERGE dbo.WmsOrderTrackingSettingDefinitions AS target
USING (VALUES
    (N'return_claim_created_sms', N'İade Talebi Alındı SMS Metni',
     N'İade talebi oluşturulduğunda müşteriye gidecek metin. Yer tutucular: {claimNumber}, {orderNumber}, {brandName}, {note}.',
     N'string', N'text', 0,
     N'{brandName} - {orderNumber} numarali siparisiniz icin {claimNumber} numarali iade talebiniz alindi.', 48)
) AS source (SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
ON target.SettingKey = source.SettingKey
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
    VALUES (NEWID(), @UserId, @UserId, source.SettingKey, source.DisplayName, source.Description,
            source.DataType, source.InputType, source.IsRequired, source.DefaultValue, source.SortOrder);
GO

SET NOEXEC OFF;
GO
