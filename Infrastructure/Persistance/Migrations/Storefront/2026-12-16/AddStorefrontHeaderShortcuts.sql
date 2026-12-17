/*
    E-Ticaret AI Asistanı — yönlendirmeyi sohbetin başlığında da gösterme (örn. WhatsApp simgesi).

      dbo.StorefrontWidgets.ShortcutsJson     her yönlendirmeye isShownInHeader eklenir; JSON olduğundan kolon değişmez,
                                              alanı olmayan eski kayıt başlıkta görünmez
      dbo.StorefrontClicks                    CK_StorefrontClicks_Placement: header eklenir (başlıktaki simgeye tıklama)

    Var olan kayıtlar değişmez. API'den önce çalıştırılır; eski API'yi etkilemez.
    Önkoşul: AddStorefrontPageTeasers.sql (product_teaser, cart_teaser yerlerini o ekler; burada da korunur).
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.StorefrontClicks', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_Placement' AND definition LIKE N'%''header''%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_Placement;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_Placement
        CHECK (Placement IN (N'launcher', N'teaser', N'chat', N'assistant', N'product_card', N'product_sheet', N'footer', N'product_page',
                             N'cart_added', N'product_teaser', N'cart_teaser', N'header'));
    COMMIT TRANSACTION;
END
GO
