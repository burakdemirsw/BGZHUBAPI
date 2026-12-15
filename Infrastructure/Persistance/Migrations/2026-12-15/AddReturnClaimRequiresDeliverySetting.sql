/*
    AddReturnClaimRequiresDeliverySetting.sql

    Sipariş Takip & İade → Ayarlar → Müşteri paneli: "Yalnız teslim edilen siparişe iade talebi açılsın".
      return_claim_requires_delivery -> açıkken havale ve kartla ödenen siparişte de iade talebi ancak sipariş teslim
                                        edildikten sonra açılır (varsayılan false: teslimat şartı yalnız kapıda ödemede).

    Ayar Extension katmanından (OrderTrackingService) ve E-Ticaret AI Asistanı'nın sipariş kartından okunur;
    return_claim_request_enabled ile aynı yerde, dbo.CompanySettingDefinitions'ta tutulur.

    Script çalışmadan da API çalışır (ayar kapalı sayılır), yalnız ekrandan açılınca kayıt hata verir.
    İdempotenttir, tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.CompanySettingCategories WHERE Code = N'order_tracking')
    THROW 50001, N'order_tracking ayar kategorisi yok; önce 2026-10-10/AddReturnClaimRequestDayLimitSetting.sql çalıştırılmalı.', 1;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.CompanySettingDefinitions WHERE [Key] = N'return_claim_requires_delivery')
    INSERT INTO dbo.CompanySettingDefinitions
        (Id, [Key], CategoryCode, DisplayName, Description, DataType, InputType, IsRequired,
         DefaultValue, MinValue, MaxValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'return_claim_requires_delivery', N'order_tracking', N'Yalnız Teslim Edilen Siparişe İade Talebi',
         N'Açıkken müşteri ödeme tipinden bağımsız olarak siparişi teslim aldıktan sonra iade talebi açabilir. Kapalıyken bu şart yalnız kapıda ödemeli siparişlerdedir.',
         N'bool', N'switch', 0, N'false', NULL, NULL, 6, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO
