/*
    E-Ticaret AI Asistanı — tıklama verileri: sohbetin altındaki "Powered by bogazicisoft.com" bağlantısı.

      dbo.StorefrontClicks   CK_StorefrontClicks_ClickType: powered_by, CK_StorefrontClicks_Placement: footer
                             (sohbetin ve "Mesajlar" ekranının altı) eklenir.

    Önkoşul: AddStorefrontClicks.sql. API'den önce çalıştırılır; eski API'yi etkilemez.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_ClickType' AND definition LIKE N'%powered[_]by%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_ClickType;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_ClickType
        CHECK (ClickType IN (N'chat_open', N'order_tracking', N'link', N'message', N'product_details', N'product_cart', N'product_site', N'powered_by'));
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_Placement' AND definition LIKE N'%footer%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_Placement;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_Placement
        CHECK (Placement IN (N'launcher', N'teaser', N'chat', N'assistant', N'product_card', N'product_sheet', N'footer'));
    COMMIT TRANSACTION;
END
GO
