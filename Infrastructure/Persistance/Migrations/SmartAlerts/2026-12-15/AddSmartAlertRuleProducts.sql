/*
    Akıllı Uyarılar: ürün bazlı uyarılarda (çok satan ürün bitti / bitmek üzere, fiyat düşüşü, iade artışı) ürünleri elle seçme.

      dbo.SmartAlertRuleProducts                       Uyarı için elle seçilen ürün. Ürün (ya da sitesi) silinince satır da silinir.
      dbo.SmartAlertRuleSettings.OnlySelectedProducts  Uyarı yalnız elle seçilen ürünlere mi baksın. 0: kendi ölçüsüne de bakar.
      dbo.SmartAlertProducts.StockCode, SearchCodes    Ürünün stok kodu ve bütün stok kodu / barkodları; ürün seçme listesinde
                                                       gösterilir ve aranır. Sonraki ürün okumasında dolar.

    Ön koşul: 2026-12-14/AddSmartAlerts.sql. İdempotenttir. API açılırken çalışır (gömülü: SmartAlertRuleProducts.Tables.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur). Kolon boyları
    Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile aynıdır.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.SmartAlertRuleSettings', N'OnlySelectedProducts') IS NULL
        ALTER TABLE dbo.SmartAlertRuleSettings
            ADD OnlySelectedProducts BIT NOT NULL CONSTRAINT DF_SmartAlertRuleSettings_OnlySelectedProducts DEFAULT 0;

    IF COL_LENGTH(N'dbo.SmartAlertProducts', N'StockCode') IS NULL
        ALTER TABLE dbo.SmartAlertProducts ADD StockCode NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.SmartAlertProducts', N'SearchCodes') IS NULL
        ALTER TABLE dbo.SmartAlertProducts ADD SearchCodes NVARCHAR(1000) NULL;

    IF OBJECT_ID(N'dbo.SmartAlertRuleProducts', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertRuleProducts
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertRuleProducts PRIMARY KEY DEFAULT NEWID(),
            CompanyId    UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertRuleProducts_Companies REFERENCES dbo.Companies (Id),
            RuleCode     NVARCHAR(50)     NOT NULL,
            ProductId    UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertRuleProducts_Products REFERENCES dbo.SmartAlertProducts (Id) ON DELETE CASCADE,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertRuleProducts_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertRuleProducts_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertRuleProducts_Company_Rule_Product ON dbo.SmartAlertRuleProducts (CompanyId, RuleCode, ProductId);
        CREATE INDEX IX_SmartAlertRuleProducts_ProductId ON dbo.SmartAlertRuleProducts (ProductId);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
