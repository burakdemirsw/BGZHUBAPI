/*
    Akıllı Uyarılar: ürün seçme listesinde stok kodu ve barkodla arama.

      dbo.SmartAlertProducts.StockCode, SearchCodes    Ürünün stok kodu ve bütün stok kodu / barkodları; ürün seçme listesinde
                                                       gösterilir ve aranır. Sonraki ürün okumasında dolar.

    Eski kurallar için elle ürün seçme (dbo.SmartAlertRuleProducts, dbo.SmartAlertRuleSettings.OnlySelectedProducts) artık
    kurulmaz: ürün seçimi otomasyonun (SmartAlertAutomationProducts, 2026-12-15/AddSmartAlertAutomations.sql), eski tablolar
    2026-12-16/RemoveOldSmartAlertRules.sql ile kalktı.

    Ön koşul: 2026-12-14/AddSmartAlerts.sql. İdempotenttir. API açılırken çalışır (gömülü: SmartAlertRuleProducts.Tables.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur). Kolon boyları
    Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile aynıdır.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.SmartAlertProducts', N'StockCode') IS NULL
        ALTER TABLE dbo.SmartAlertProducts ADD StockCode NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.SmartAlertProducts', N'SearchCodes') IS NULL
        ALTER TABLE dbo.SmartAlertProducts ADD SearchCodes NVARCHAR(1000) NULL;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
