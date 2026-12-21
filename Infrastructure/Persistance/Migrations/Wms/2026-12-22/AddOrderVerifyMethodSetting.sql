/*
    dbo.WmsOrderTrackingSettingDefinitions: müşterinin siparişini nasıl doğrulayacağı
    (Sipariş Takip & İade > Ayarlar > Doğrulama ve Erişim > Telefon doğrulaması).

      order_verify_method -> both  : müşteri seçer, SMS kodu ya da siparişteki telefon numarası (varsayılan)
                             sms   : yalnız SMS kodu
                             phone : yalnız sipariş numarası + siparişteki telefon numarası (SMS gönderilmez)

    Şirket değeri dbo.WmsOrderTrackingSettings'tedir; doğrulama uçları da ayarı uygular (kapalı yol ORDERTRACK_021 döner). Script
    çalışmadan da API çalışır: iki yol açık sayılır, yalnız başka değer seçilip kaydedilince hata verir.

    İdempotenttir. API açılırken de çalışır (gömülü: OrderVerifyMethod.Settings.sql, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.WmsOrderTrackingSettingDefinitions, dbo.Users.
*/
INSERT INTO dbo.WmsOrderTrackingSettingDefinitions
    (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
SELECT NEWID(), u.Id, u.Id, N'order_verify_method', N'Doğrulama Yöntemi',
    N'Müşteri siparişini SMS koduyla mı, siparişteki telefon numarasıyla mı açar; ikisi de seçilebilir.',
    N'string', N'select', 0, N'both', 28
FROM (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id) AS u
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsOrderTrackingSettingDefinitions d WHERE d.SettingKey = N'order_verify_method');
