/*
    dbo.WmsOrderTrackingSettingDefinitions: iade talebi SMS'lerinin açık / kapalı anahtarları
    (Sipariş Takip & İade > Ayarlar > SMS Metinleri).

      return_claim_created_sms_enabled   -> talep açılınca giden SMS
      return_claim_approved_sms_enabled  -> talep onaylanınca giden SMS
      return_claim_rejected_sms_enabled  -> talep reddedilince giden SMS

    Varsayılan açıktır (true); şirket değeri dbo.WmsOrderTrackingSettings'tedir. Script çalışmadan da API çalışır: SMS'ler açık
    sayılır, yalnız kapatılıp kaydedilince hata verir.

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimSmsSwitches.Settings.sql, AppSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.WmsOrderTrackingSettingDefinitions, dbo.Users.
*/
INSERT INTO dbo.WmsOrderTrackingSettingDefinitions
    (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
SELECT NEWID(), u.Id, u.Id, s.SettingKey, s.DisplayName, s.Description, N'bool', N'switch', 0, N'true', s.SortOrder
FROM (VALUES
    (N'return_claim_created_sms_enabled',  N'İade Talebi Alındı SMS''i Gönderilsin',     N'Kapalıyken müşteri talep açınca SMS gitmez.', 51),
    (N'return_claim_approved_sms_enabled', N'İade Talebi Onaylandı SMS''i Gönderilsin',  N'Kapalıyken talep onaylanınca SMS gitmez.',    52),
    (N'return_claim_rejected_sms_enabled', N'İade Talebi Reddedildi SMS''i Gönderilsin', N'Kapalıyken talep reddedilince SMS gitmez.',   53)
) AS s (SettingKey, DisplayName, Description, SortOrder)
CROSS JOIN (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id) AS u
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsOrderTrackingSettingDefinitions d WHERE d.SettingKey = s.SettingKey);
