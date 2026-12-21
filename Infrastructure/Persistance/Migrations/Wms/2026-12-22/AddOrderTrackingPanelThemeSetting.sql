/*
    dbo.WmsOrderTrackingSettingDefinitions: müşteri sayfasının tasarımı
    (Sipariş Takip & İade > Ayarlar > Müşteri Sayfası > Tasarım).

      panel_theme -> classic  : sade kartlar (varsayılan)
                     route    : siparişin aşamaları tek çizgide
                     receipt  : alışveriş fişi, iade kodu barkodlu kupon
                     showcase : üst bant firmanın renginde, ürünler büyük kartlarda

    Şirket değeri dbo.WmsOrderTrackingSettings'tedir. Script çalışmadan da API çalışır: sayfa Klasik açılır, yalnız başka
    tasarım seçilip kaydedilince hata verir.

    İdempotenttir. API açılırken de çalışır (gömülü: OrderTrackingPanelTheme.Settings.sql, AppSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.WmsOrderTrackingSettingDefinitions, dbo.Users.
*/
INSERT INTO dbo.WmsOrderTrackingSettingDefinitions
    (Id, CreatedUserId, LastUpdatedUserId, SettingKey, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder)
SELECT NEWID(), u.Id, u.Id, N'panel_theme', N'Tasarım',
    N'Müşterinin açtığı sipariş sayfasının görünümü: Klasik, Rota, Fiş ya da Vitrin.',
    N'string', N'select', 0, N'classic', 29
FROM (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id) AS u
WHERE NOT EXISTS (SELECT 1 FROM dbo.WmsOrderTrackingSettingDefinitions d WHERE d.SettingKey = N'panel_theme');
