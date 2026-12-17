/*
    İade talebi açılamayan ürünler (Sipariş Takip & İade > Ayarlar > İade Talebi > İade edilemeyen ürünler):

      - dbo.WmsReturnClaimExcludedProducts : şirket başına satır satır. MatchType code: siparişteki ürünün stok kodu ya da
                                             barkodu MatchValue'ya birebir eşitse (büyük / küçük harf fark etmez); name: ürün
                                             adında MatchValue geçiyorsa. Eşleşen ürün için müşteri iade talebi açamaz.
                                             Satır yoksa her ürün iade edilebilir.

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimExcludedProducts.Tables.sql, AppSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.Companies, dbo.Users.
*/
IF OBJECT_ID(N'dbo.WmsReturnClaimExcludedProducts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimExcludedProducts
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimExcludedProducts PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        MatchType         NVARCHAR(10)     NOT NULL,
        MatchValue        NVARCHAR(100)    NOT NULL,
        CreatedUserId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_WmsReturnClaimExcludedProducts_MatchType CHECK (MatchType IN (N'code', N'name')),
        CONSTRAINT FK_WmsReturnClaimExcludedProducts_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimExcludedProducts_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimExcludedProducts_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_WmsReturnClaimExcludedProducts_Company ON dbo.WmsReturnClaimExcludedProducts (CompanyId);
END
