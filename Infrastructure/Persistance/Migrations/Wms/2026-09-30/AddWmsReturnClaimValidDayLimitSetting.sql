/*
    WmsOrderTrackingSettingDefinitions: talep gecerlilik suresi (gun) ayari.

      return_claim_valid_day_limit -> iade talebinin gecerli kalacagi gun sayisi (varsayilan 15).
      Musteriye donen ValidUntil = talep tarihi + bu ayar; sirket degeri WmsOrderTrackingSettings'tedir.

    Onceki surumde ValidUntil return_shipping_day_limit (7 gun) ayarindan hesaplaniyordu;
    o ayar panelde kalir ama artik ValidUntil'i belirlemez.

    Kurulu veritabani icin calistirilir (yeni kurulumda CreateWmsDatabase.sql zaten icerir).
    Script tekrar calistirilabilir.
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
    (N'return_claim_valid_day_limit', N'Talep Geçerlilik Süresi (gün)',
     N'İade talebinin geçerli kalacağı gün sayısı; müşteriye gösterilen son tarih bundan hesaplanır.',
     N'int', N'number', 0, N'15', 45)
) AS source (SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
ON target.SettingKey = source.SettingKey
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
    VALUES (NEWID(), @UserId, @UserId, source.SettingKey, source.DisplayName, source.Description,
            source.DataType, source.InputType, source.IsRequired, source.DefaultValue, source.SortOrder);
GO

SET NOEXEC OFF;
GO
