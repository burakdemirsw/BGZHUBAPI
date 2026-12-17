/*
    Web Sitesi AI Asistanı — ürün sayfasındaki düğmeye iki araç (Ayarlar > Görünüm > Ürün sayfası).

      dbo.StorefrontWidgets.DeliveryEstimateJson       "Ne Zaman Gelir?": açık mı, ürünlerin gönderildiği il, kargoya verilme ve
                                                       teslim süreleri (iş günü, JSON). NULL: hiç kaydedilmemiş, kapalı.
      dbo.StorefrontWidgets.IsCombinePageToolEnabled   "Kombinini Gör": 1 düğmede gösterilir; 0 (varsayılan).
      dbo.StorefrontClicks   CK_StorefrontClicks_ClickType: product_delivery ve product_combine eklenir.

    İkisi de kapalı eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon / tür varsa dokunmaz). API açılırken de
    çalışır (gömülü: StorefrontPageToolsDeliveryCombine.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan asistan
    ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: AddStorefrontPageToolClicks.sql.
*/
SET XACT_ABORT ON;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'DeliveryEstimateJson') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD DeliveryEstimateJson NVARCHAR(MAX) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsCombinePageToolEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsCombinePageToolEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsCombinePageToolEnabled DEFAULT (0);

IF OBJECT_ID(N'dbo.StorefrontClicks', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_ClickType'
                     AND definition LIKE N'%product[_]combine%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_ClickType;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_ClickType
        CHECK (ClickType IN (N'chat_open', N'order_tracking', N'link', N'message', N'product_details', N'product_cart', N'product_site', N'powered_by', N'product_size', N'product_alert', N'product_try_on', N'product_delivery', N'product_combine'));
    COMMIT TRANSACTION;
END
