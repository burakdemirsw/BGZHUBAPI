/*
    E-Ticaret AI Asistanı — kurala bağlı indirim kuponu (mağazanın kendi sitesinde açtığı kuponu asistan verir).

      dbo.StorefrontWidgets         IsCouponEnabled (varsayılan kapalı), CouponCode, CouponDiscountType (percent / amount; yalnız site
                                    türü yazmıyorsa), CouponMinCartTotal (sepet kuralı), IsCouponForUndecided (kararsız ziyaretçi).
      dbo.StorefrontOrders          CouponCode, DiscountTotal: sohbet siparişinde uygulanan kupon ve indirimi.
      dbo.StorefrontCouponOffers    hangi sohbette hangi kuponun neden verildiği; bir kupon sohbet başına bir kez verilir.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontCoupons.Tables.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan sohbetleri ve siparişleri okuyamaz. GO ve süslü ayraç kullanılmaz
    (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsCouponEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsCouponEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsCouponEnabled DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'CouponCode') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD CouponCode NVARCHAR(50) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'CouponDiscountType') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD CouponDiscountType NVARCHAR(10) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'CouponMinCartTotal') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD CouponMinCartTotal DECIMAL(18, 2) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsCouponForUndecided') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsCouponForUndecided BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsCouponForUndecided DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontOrders', N'CouponCode') IS NULL
    ALTER TABLE dbo.StorefrontOrders ADD CouponCode NVARCHAR(50) NULL;

IF COL_LENGTH(N'dbo.StorefrontOrders', N'DiscountTotal') IS NULL
    ALTER TABLE dbo.StorefrontOrders
        ADD DiscountTotal DECIMAL(18, 2) NOT NULL CONSTRAINT DF_StorefrontOrders_DiscountTotal DEFAULT 0;

IF OBJECT_ID(N'dbo.StorefrontCouponOffers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCouponOffers
    (
        Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCouponOffers PRIMARY KEY DEFAULT NEWID(),
        CompanyId     UNIQUEIDENTIFIER NOT NULL,
        SessionId     UNIQUEIDENTIFIER NOT NULL,
        Code          NVARCHAR(50)     NOT NULL,
        DiscountType  NVARCHAR(10)     NOT NULL,
        DiscountText  NVARCHAR(100)    NOT NULL,
        ReasonCode    NVARCHAR(20)     NOT NULL,
        CartTotal     DECIMAL(18, 2)   NULL,
        CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCouponOffers_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCouponOffers_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontCouponOffers_DiscountType CHECK (DiscountType IN (N'percent', N'amount')),
        CONSTRAINT CK_StorefrontCouponOffers_Reason CHECK (ReasonCode IN (N'cart', N'undecided')),
        CONSTRAINT FK_StorefrontCouponOffers_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UX_StorefrontCouponOffers_Session ON dbo.StorefrontCouponOffers (SessionId, Code);
    CREATE INDEX IX_StorefrontCouponOffers_Company ON dbo.StorefrontCouponOffers (CompanyId, Code, CreatedDate);
END
