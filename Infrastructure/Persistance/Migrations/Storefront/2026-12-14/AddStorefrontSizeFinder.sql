/*
    E-Ticaret AI Asistanı — ürün sayfasındaki "Bedenimi Bul" düğmesi.

      dbo.StorefrontWidgets  + IsSizeFinderEnabled: düğme sitenin ürün sayfalarında görünsün (varsayılan açık; mevcut
                               kayıtlarda da açık gelir).
      dbo.StorefrontClicks   CK_StorefrontClicks_ClickType: product_size, CK_StorefrontClicks_Placement: product_page eklenir.

    Önkoşul: CreateStorefrontTables.sql, AddStorefrontPoweredByClicks.sql. API'den önce çalıştırılır; eski API'yi etkilemez.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsSizeFinderEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsSizeFinderEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsSizeFinderEnabled DEFAULT 1;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_ClickType' AND definition LIKE N'%product[_]size%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_ClickType;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_ClickType
        CHECK (ClickType IN (N'chat_open', N'order_tracking', N'link', N'message', N'product_details', N'product_cart', N'product_site', N'powered_by', N'product_size'));
    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontClicks') AND name = N'CK_StorefrontClicks_Placement' AND definition LIKE N'%product[_]page%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.StorefrontClicks DROP CONSTRAINT IF EXISTS CK_StorefrontClicks_Placement;
    ALTER TABLE dbo.StorefrontClicks ADD CONSTRAINT CK_StorefrontClicks_Placement
        CHECK (Placement IN (N'launcher', N'teaser', N'chat', N'assistant', N'product_card', N'product_sheet', N'footer', N'product_page'));
    COMMIT TRANSACTION;
END
GO
