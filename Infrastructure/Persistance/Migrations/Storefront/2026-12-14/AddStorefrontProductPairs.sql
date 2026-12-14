/*
    E-Ticaret AI Asistanı — birlikte alınan ürünler (sepete eklenen ürünün yanında önerilir).

      dbo.StorefrontWidgets         IsProductPairingEnabled (varsayılan kapalı), ProductPairsDate (son hesaplama, UTC),
                                    ProductPairsOrderCount (hesaplanan sipariş sayısı).
      dbo.StorefrontProductPairs    sitenin son siparişlerinde birlikte geçen ürünler. Çift iki yönlü yazılır; OrderCount kaç
                                    siparişte birlikte alındıklarıdır. Sipariş ve müşteri bilgisi saklanmaz.
      dbo.StorefrontClicks          CK_StorefrontClicks_Placement: cart_added ("Sepetinize eklendi" kartındaki öneri) eklenir.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontProductPairs.Tables.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan sohbetleri okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i
    biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql, AddStorefrontSizeFinder.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsProductPairingEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsProductPairingEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsProductPairingEnabled DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'ProductPairsDate') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD ProductPairsDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'ProductPairsOrderCount') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD ProductPairsOrderCount INT NOT NULL CONSTRAINT DF_StorefrontWidgets_ProductPairsOrderCount DEFAULT 0;

IF OBJECT_ID(N'dbo.StorefrontProductPairs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontProductPairs
    (
        Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontProductPairs PRIMARY KEY DEFAULT NEWID(),
        CompanyId                 UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId        UNIQUEIDENTIFIER NOT NULL,
        ExternalProductId         NVARCHAR(50)     NOT NULL,
        RelatedExternalProductId  NVARCHAR(50)     NOT NULL,
        OrderCount                INT              NOT NULL,
        CreatedDate               DATETIME2        NOT NULL CONSTRAINT DF_StorefrontProductPairs_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate               DATETIME2        NOT NULL CONSTRAINT DF_StorefrontProductPairs_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontProductPairs_OrderCount CHECK (OrderCount > 0)
    );
    CREATE UNIQUE INDEX UX_StorefrontProductPairs_Pair
        ON dbo.StorefrontProductPairs (CompanyExtensionId, ExternalProductId, RelatedExternalProductId) INCLUDE (OrderCount);
END

IF OBJECT_ID(N'dbo.StorefrontClicks', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_Placement' AND definition LIKE N'%cart[_]added%')
BEGIN
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_Placement;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_Placement
        CHECK (Placement IN (N'launcher', N'teaser', N'chat', N'assistant', N'product_card', N'product_sheet', N'footer', N'product_page', N'cart_added'));
END
