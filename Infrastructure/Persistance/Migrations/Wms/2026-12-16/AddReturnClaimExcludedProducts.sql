/*
    İade talebi açılamayan ürünler (Sipariş Takip & İade > Ayarlar > İade Talebi > İade edilemeyen ürünler):

      - dbo.ReturnClaimExcludedProducts : şirket başına satır satır. MatchType code: siparişteki ürünün stok kodu ya da
                                             barkodu MatchValue'ya birebir eşitse (büyük / küçük harf fark etmez); name: ürün
                                             adında MatchValue geçiyorsa. Eşleşen ürün için müşteri iade talebi açamaz.
                                             Satır yoksa her ürün iade edilebilir.

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimExcludedProducts.Tables.sql, AppSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.Companies, dbo.Users.
*/
IF OBJECT_ID(N'dbo.ReturnClaimExcludedProducts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ReturnClaimExcludedProducts
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ReturnClaimExcludedProducts PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        MatchType         NVARCHAR(10)     NOT NULL,
        MatchValue        NVARCHAR(100)    NOT NULL,
        CreatedUserId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT CK_ReturnClaimExcludedProducts_MatchType CHECK (MatchType IN (N'code', N'name')),
        CONSTRAINT FK_ReturnClaimExcludedProducts_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_ReturnClaimExcludedProducts_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_ReturnClaimExcludedProducts_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    CREATE INDEX IX_ReturnClaimExcludedProducts_Company ON dbo.ReturnClaimExcludedProducts (CompanyId);
END
