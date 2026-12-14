/*
    Müşterinin sipariş takip sayfasındaki kampanya şeridi ve önerilen ürünler (Sipariş Takip & İade > Ayarlar > Kampanya ve
    Öneriler):

      - dbo.WmsOrderTrackingPromotions : şirket başına tek satır. Satır yoksa ikisi de kapalıdır.
                                         ProductSource: related (siparişteki ürünlerin kategorisinden), discounted (indirimdekiler),
                                         newest (yeni gelenler).
      - dbo.OrderTrackingUsageEvents   : CK_OrderTrackingUsageEvents_EventType'a banner_click ve product_click eklenir (şeride ve
                                         ürüne tıklama, Kullanım Verileri).

    İdempotenttir. API açılırken de çalışır (gömülü: OrderTrackingPromotions.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.Companies, dbo.Users, dbo.OrderTrackingUsageEvents.
*/
IF OBJECT_ID(N'dbo.WmsOrderTrackingPromotions', N'U') IS NULL
    CREATE TABLE dbo.WmsOrderTrackingPromotions
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderTrackingPromotions PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        IsBannerEnabled   BIT              NOT NULL DEFAULT 0,
        BannerTitle       NVARCHAR(80)     NULL,
        BannerText        NVARCHAR(200)    NULL,
        BannerButtonText  NVARCHAR(30)     NULL,
        BannerUrl         NVARCHAR(500)    NULL,
        BannerImageUrl    NVARCHAR(500)    NULL,
        BannerEndDate     DATE             NULL,          -- bu gün dahil (Türkiye günü); boşsa süresiz
        IsProductsEnabled BIT              NOT NULL DEFAULT 0,
        ProductsTitle     NVARCHAR(80)     NULL,
        ProductSource     NVARCHAR(20)     NOT NULL DEFAULT N'related',
        CreatedUserId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderTrackingPromotions_Company UNIQUE (CompanyId),
        CONSTRAINT FK_WmsOrderTrackingPromotions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderTrackingPromotions_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderTrackingPromotions_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );

IF OBJECT_ID(N'dbo.OrderTrackingUsageEvents', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE parent_object_id = OBJECT_ID(N'dbo.OrderTrackingUsageEvents')
                     AND name = N'CK_OrderTrackingUsageEvents_EventType' AND definition LIKE N'%banner[_]click%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.OrderTrackingUsageEvents DROP CONSTRAINT IF EXISTS CK_OrderTrackingUsageEvents_EventType;
    ALTER TABLE dbo.OrderTrackingUsageEvents ADD CONSTRAINT CK_OrderTrackingUsageEvents_EventType
        CHECK (EventType IN (N'page_open', N'order_found', N'code_sent', N'order_view', N'cargo_track', N'invoice_view',
                             N'banner_click', N'product_click', N'return_start', N'return_created', N'powered_by'));
    COMMIT TRANSACTION;
END
