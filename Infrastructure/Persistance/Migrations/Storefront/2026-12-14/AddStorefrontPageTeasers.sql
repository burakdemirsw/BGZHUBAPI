/*
    E-Ticaret AI Asistanı — sayfaya göre kendiliğinden açılan balonlar (ürün sayfası ve sepet).

      dbo.StorefrontWidgets.PageTeasersJson   balonların ayarı (JSON dizisi); boşsa hiç kaydedilmemiştir, ikisi de kapalıdır
      dbo.StorefrontClicks                    CK_StorefrontClicks_Placement: product_teaser ve cart_teaser eklenir

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontPageTeasers.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur).
    Önkoşul: AddStorefrontProductPairs.sql (cart_added yerini o ekler; burada da korunur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'PageTeasersJson') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD PageTeasersJson NVARCHAR(MAX) NULL;

IF OBJECT_ID(N'dbo.StorefrontClicks', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_Placement' AND definition LIKE N'%cart[_]teaser%')
BEGIN
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_Placement;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_Placement
        CHECK (Placement IN (N'launcher', N'teaser', N'chat', N'assistant', N'product_card', N'product_sheet', N'footer', N'product_page',
                             N'cart_added', N'product_teaser', N'cart_teaser'));
END
