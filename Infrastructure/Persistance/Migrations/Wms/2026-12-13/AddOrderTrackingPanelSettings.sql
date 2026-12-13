/*
    Müşteri paneli ayarları (/otp/customer-panel):

      WmsOrderTrackingSettingDefinitions -> müşteri sayfasının rengi, karşılama yazıları, destek bilgileri ve KVKK metni.
        Hepsi isteğe bağlıdır; boşsa sayfa kendi rengini / metnini kullanır, destek bilgisi gösterilmez.
      CompanySettingDefinitions.return_claim_request_enabled -> müşteri sayfadan iade talebi açabilir mi (varsayılan true).
        Extension katmanından (OrderTrackingService) okunduğu için return_claim_request_day_limit ile aynı yerdedir.

    Script çalışmadan da API çalışır: yeni ayarlar boş / açık sayılır, yalnız bu alanlara değer girilince kayıt hata verir.
    Kurulu veritabanı içindir, tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.WmsOrderTrackingSettingDefinitions', N'U') IS NULL
    THROW 50001, N'dbo.WmsOrderTrackingSettingDefinitions yok; önce Wms/2026-09-29/AddWmsOrderTrackingSettings.sql çalıştırılmalı.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.CompanySettingCategories WHERE Code = N'order_tracking')
    THROW 50002, N'order_tracking ayar kategorisi yok; önce 2026-10-10/AddReturnClaimRequestDayLimitSetting.sql çalıştırılmalı.', 1;

DECLARE @userId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);
IF @userId IS NULL
    THROW 50003, N'dbo.Users boş; önce kullanıcı oluşturulmalı.', 1;

BEGIN TRANSACTION;

INSERT INTO dbo.WmsOrderTrackingSettingDefinitions
    (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, Placeholder, DefaultValue, SortOrder)
SELECT NEWID(), @userId, @userId, s.SettingKey, s.DisplayName, s.Description, N'string', s.InputType, 0, s.Placeholder, NULL, s.SortOrder
FROM (VALUES
    (N'accent_color',       N'Renk',                 N'Müşteri sayfasındaki düğme ve bağlantıların rengi (#RRGGBB).',            N'text',     N'#0b6bcb', 21),
    (N'search_title',       N'Karşılama Başlığı',    N'Müşterinin siparişini sorguladığı ekranın başlığı.',                       N'text',     N'Sipariş Durumunu Sorgula', 22),
    (N'search_description', N'Karşılama Açıklaması', N'Sorgulama ekranında başlığın altındaki yazı.',                             N'textarea', NULL, 23),
    (N'support_phone',      N'Destek Telefonu',      N'Müşteri sayfasının altında gösterilen telefon.',                           N'text',     N'0850 000 00 00', 24),
    (N'support_whatsapp',   N'WhatsApp Numarası',    N'Müşteri sayfasının altındaki WhatsApp bağlantısının numarası, ülke koduyla.', N'text',  N'905321234567', 25),
    (N'support_email',      N'Destek E-postası',     N'Müşteri sayfasının altında gösterilen e-posta.',                           N'text',     N'destek@ornekmagaza.com', 26),
    (N'privacy_notice_url', N'KVKK Metni Adresi',    N'Müşteri sayfasının altındaki KVKK aydınlatma metni bağlantısı.',           N'url',      N'https://www.ornekmagaza.com/kvkk', 27)
) AS s (SettingKey, DisplayName, Description, InputType, Placeholder, SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsOrderTrackingSettingDefinitions d WHERE d.SettingKey = s.SettingKey);

IF NOT EXISTS (SELECT 1 FROM dbo.CompanySettingDefinitions WHERE [Key] = N'return_claim_request_enabled')
    INSERT INTO dbo.CompanySettingDefinitions
        (Id, [Key], CategoryCode, DisplayName, Description, DataType, InputType, IsRequired,
         DefaultValue, MinValue, MaxValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'return_claim_request_enabled', N'order_tracking', N'İade Talebi Alınsın',
         N'Müşteri sipariş takip sayfasından iade talebi açabilir. Kapatılınca yeni talep alınmaz, açılmış talepler etkilenmez.',
         N'bool', N'switch', 0, N'true', NULL, NULL, 5, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

COMMIT TRANSACTION;
GO
