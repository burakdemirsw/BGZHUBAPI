/*
    AddReturnClaimRequestDayLimitSetting.sql

    Siparis takip ekraninda iade talebinin acilabilecegi sureyi sirket ayarina tasir:
      return_claim_request_day_limit -> siparis tarihinden itibaren kac gun icinde iade talebi acilabilir
                                        (varsayilan 30, 0 = sinirsiz).

    Talep acildiktan SONRAKI gecerlilik suresi ayri ayardir (WmsOrderTrackingSettings.return_claim_valid_day_limit).
    Ayar Extension katmanindan (OrderTrackingService) okundugu icin dogrulama kodu ayarlariyla ayni yerde,
    dbo.CompanySettingDefinitions'ta tutulur.

    Idempotenttir, tekrar calistirilabilir.
*/

SET NOCOUNT ON;
GO

-- Siparis takip / iade ayarlarinin kategorisi.
MERGE dbo.CompanySettingCategories AS target
USING (VALUES
    (N'order_tracking', N'Sipariş Takip ve İade', N'Müşteriye açık sipariş takip ekranı ve iade talebi kuralları.', 40)
) AS source (Code, Name, Description, SortOrder)
ON target.Code = source.Code
WHEN NOT MATCHED THEN
    INSERT (Id, Code, Name, Description, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.Code, source.Name, source.Description, source.SortOrder, 1,
            SYSUTCDATETIME(), SYSUTCDATETIME());
GO

MERGE dbo.CompanySettingDefinitions AS target
USING (VALUES
    (N'return_claim_request_day_limit', N'order_tracking', N'İade Talebi Süresi (gün)',
     N'Sipariş tarihinden itibaren müşterinin iade talebi oluşturabileceği gün sayısı. 0 = sınırsız.',
     N'int', N'number', N'30', N'0', N'365', 10)
) AS source ([Key], CategoryCode, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
ON target.[Key] = source.[Key]
WHEN NOT MATCHED THEN
    INSERT (Id, [Key], CategoryCode, DisplayName, Description, DataType, InputType, IsRequired,
            DefaultValue, MinValue, MaxValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.[Key], source.CategoryCode, source.DisplayName, source.Description,
            source.DataType, source.InputType, 0,
            source.DefaultValue, source.MinValue, source.MaxValue, source.SortOrder, 1,
            SYSUTCDATETIME(), SYSUTCDATETIME());
GO
