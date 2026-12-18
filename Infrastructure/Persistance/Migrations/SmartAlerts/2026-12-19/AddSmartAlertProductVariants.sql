/*
    Otomasyonlar: ürün varyasyonları (beden / renk). Stok olayları varyasyon başına bakılır; ürün grubunda ve otomasyonda
    ürünün yalnız bazı varyasyonları seçilebilir.

      dbo.SmartAlertProductVariants                 Ürünün sitedeki varyasyonu ve son okunan stoğu; ürün silinince satır da
                                                    silinir. Siteden kalkan varyasyon silinmez, IsRemoved olur.
      dbo.SmartAlertProductGroupItems.VariantId     Gruptaki varyasyon; boşsa ürünün bütün varyasyonları.
      dbo.SmartAlertAutomationProducts.VariantId    Otomasyon için seçilen varyasyon; boşsa ürünün bütün varyasyonları.

    Var olan grup ve otomasyon seçimlerinde VariantId boş kalır (ürünün bütün varyasyonları). Varyasyonlar sitenin ürün
    listesi yeniden okununca dolar; API açılışta varyasyonu hiç okunmamış siteler için okumayı kendisi başlatır.

    Ön koşul: 2026-12-14/AddSmartAlerts.sql, 2026-12-15/AddSmartAlertAutomations.sql, 2026-12-16/AddSmartAlertProductGroups.sql.
    İdempotenttir. API açılırken çalışır (gömülü: SmartAlertProductVariants.Tables.sql, AppSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur). Kolon boyları
    Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile aynıdır.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.SmartAlertProductVariants', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertProductVariants
        (
            Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertProductVariants PRIMARY KEY DEFAULT NEWID(),
            CompanyId          UNIQUEIDENTIFIER NOT NULL,
            ProductId          UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT FK_SmartAlertProductVariants_Products REFERENCES dbo.SmartAlertProducts (Id) ON DELETE CASCADE,
            ExternalVariantId  NVARCHAR(100)    NOT NULL,
            Label              NVARCHAR(200)    NOT NULL,
            StockCode          NVARCHAR(100)    NULL,
            Barcode            NVARCHAR(100)    NULL,
            SortOrder          INT              NOT NULL CONSTRAINT DF_SmartAlertProductVariants_SortOrder DEFAULT 0,
            IsActive           BIT              NOT NULL CONSTRAINT DF_SmartAlertProductVariants_IsActive DEFAULT 0,
            IsRemoved          BIT              NOT NULL CONSTRAINT DF_SmartAlertProductVariants_IsRemoved DEFAULT 0,
            StockQuantity      INT              NOT NULL CONSTRAINT DF_SmartAlertProductVariants_StockQuantity DEFAULT 0,
            SellsWithoutStock  BIT              NOT NULL CONSTRAINT DF_SmartAlertProductVariants_SellsWithoutStock DEFAULT 0,
            CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProductVariants_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProductVariants_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertProductVariants_Product_External ON dbo.SmartAlertProductVariants (ProductId, ExternalVariantId);
    END

    -- Gruptaki varyasyon: ürünle birlikte silinen satır ürünün kaskadıyla gider, varyasyonun kendi FK'sı NO ACTION'dır
    -- (iki kaskad yolu SQL Server'da kurulamaz).
    IF COL_LENGTH(N'dbo.SmartAlertProductGroupItems', N'VariantId') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlertProductGroupItems ADD VariantId UNIQUEIDENTIFIER NULL
                CONSTRAINT FK_SmartAlertProductGroupItems_Variants REFERENCES dbo.SmartAlertProductVariants (Id)');

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SmartAlertProductGroupItems_Group_Product' AND object_id = OBJECT_ID(N'dbo.SmartAlertProductGroupItems'))
        DROP INDEX UX_SmartAlertProductGroupItems_Group_Product ON dbo.SmartAlertProductGroupItems;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SmartAlertProductGroupItems_Group_Product_Variant' AND object_id = OBJECT_ID(N'dbo.SmartAlertProductGroupItems'))
        EXEC (N'CREATE UNIQUE INDEX UX_SmartAlertProductGroupItems_Group_Product_Variant
                ON dbo.SmartAlertProductGroupItems (GroupId, ProductId, VariantId)');

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SmartAlertProductGroupItems_VariantId' AND object_id = OBJECT_ID(N'dbo.SmartAlertProductGroupItems'))
        EXEC (N'CREATE INDEX IX_SmartAlertProductGroupItems_VariantId ON dbo.SmartAlertProductGroupItems (VariantId) WHERE VariantId IS NOT NULL');

    IF COL_LENGTH(N'dbo.SmartAlertAutomationProducts', N'VariantId') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlertAutomationProducts ADD VariantId UNIQUEIDENTIFIER NULL
                CONSTRAINT FK_SmartAlertAutomationProducts_Variants REFERENCES dbo.SmartAlertProductVariants (Id)');

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SmartAlertAutomationProducts_Automation_Product' AND object_id = OBJECT_ID(N'dbo.SmartAlertAutomationProducts'))
        DROP INDEX UX_SmartAlertAutomationProducts_Automation_Product ON dbo.SmartAlertAutomationProducts;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SmartAlertAutomationProducts_Automation_Product_Variant' AND object_id = OBJECT_ID(N'dbo.SmartAlertAutomationProducts'))
        EXEC (N'CREATE UNIQUE INDEX UX_SmartAlertAutomationProducts_Automation_Product_Variant
                ON dbo.SmartAlertAutomationProducts (AutomationId, ProductId, VariantId)');

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SmartAlertAutomationProducts_VariantId' AND object_id = OBJECT_ID(N'dbo.SmartAlertAutomationProducts'))
        EXEC (N'CREATE INDEX IX_SmartAlertAutomationProducts_VariantId ON dbo.SmartAlertAutomationProducts (VariantId) WHERE VariantId IS NOT NULL');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
