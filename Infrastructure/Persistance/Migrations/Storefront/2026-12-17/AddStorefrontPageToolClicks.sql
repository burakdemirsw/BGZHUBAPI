/*
    E-Ticaret AI Asistanı — ürün sayfasındaki düğmede sırayla dönen araçların tıklamaları.

      dbo.StorefrontClicks   CK_StorefrontClicks_ClickType: product_alert ("Gelince Haber Ver") ve product_try_on ("Üzerimde Gör")
                             eklenir.

    Önkoşul: AddStorefrontSizeFinder.sql. API açılırken AppSchemaInstaller çalıştırır; eski API'yi etkilemez.
    GO ve süslü ayraç kullanılmaz (EF, script'i tek parça ve biçim metni olarak okur).
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.StorefrontClicks', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_ClickType'
                     AND definition LIKE N'%product[_]try[_]on%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_ClickType;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_ClickType
        CHECK (ClickType IN (N'chat_open', N'order_tracking', N'link', N'message', N'product_details', N'product_cart', N'product_site', N'powered_by', N'product_size', N'product_alert', N'product_try_on'));
    COMMIT TRANSACTION;
END
