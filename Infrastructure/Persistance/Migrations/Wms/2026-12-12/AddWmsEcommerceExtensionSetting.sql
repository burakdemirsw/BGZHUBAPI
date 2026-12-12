/*
    WmsOrderTrackingSettingDefinitions: Sipariş Takip & İade'nin kullandığı e-ticaret siteleri.

      ecommerce_extension_codes -> uygulamada açık sitelerin eklenti kodları, virgülle (örn. ticimax,ikas).
      Şirket değeri WmsOrderTrackingSettings'tedir; E-Ticaret Siteleri ekranı (/otp/ecommerce-sites) ve Kurulum
      Sihirbazı (/otp/setup) yazar. Kayıt yoksa şirkette açık bütün siteler kullanılır; boşsa hiçbiri kullanılmaz.

    WmsOrderTrackingSettings.SettingKey bu tabloya FK'dir: tanım olmadan seçim kaydedilemez.
    İlk hâlinde anahtar tekildi (ecommerce_extension_code); o kayıt varsa yenisine taşınır.

    Kurulu veritabanı içindir, tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.WmsOrderTrackingSettingDefinitions', N'U') IS NULL
    THROW 50001, N'dbo.WmsOrderTrackingSettingDefinitions yok; önce Wms/2026-09-29/AddWmsOrderTrackingSettings.sql çalıştırılmalı.', 1;

DECLARE @userId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);
IF @userId IS NULL
    THROW 50002, N'dbo.Users boş; önce kullanıcı oluşturulmalı.', 1;

BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.WmsOrderTrackingSettingDefinitions WHERE SettingKey = N'ecommerce_extension_codes')
    INSERT INTO dbo.WmsOrderTrackingSettingDefinitions
        (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
    VALUES
        (NEWID(), @userId, @userId, N'ecommerce_extension_codes', N'E-Ticaret Siteleri',
         N'Siparişlerin okunacağı siteler; E-Ticaret Siteleri ekranından açılıp kapatılır.', N'string', N'text', 0, NULL, 5);

UPDATE s
SET SettingKey = N'ecommerce_extension_codes', UpdatedDate = GETUTCDATE()
FROM dbo.WmsOrderTrackingSettings s
WHERE s.SettingKey = N'ecommerce_extension_code'
  AND NOT EXISTS (SELECT 1 FROM dbo.WmsOrderTrackingSettings x
                  WHERE x.CompanyId = s.CompanyId AND x.SettingKey = N'ecommerce_extension_codes');

DELETE FROM dbo.WmsOrderTrackingSettingDefinitions WHERE SettingKey = N'ecommerce_extension_code';

COMMIT TRANSACTION;
GO
