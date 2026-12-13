/*
    E-Ticaret AI Asistanı — tıklama verileri (sohbet düğmesi, yönlendirmeler, ürün düğmeleri).

      dbo.StorefrontClicks   sitedeki her tıklama. ClickType: chat_open (sohbeti açtı), yönlendirmenin türü
                             (order_tracking / link / message) ya da ürün düğmesi (product_details / product_cart /
                             product_site). Placement: launcher (sohbet düğmesi ve çevresi), teaser (balon),
                             chat (sohbetin başı), assistant (asistanın gösterdiği), product_card (ürün kartı),
                             product_sheet (ürün detayı).
                             VisitorId tarayıcıda üretilen rastgele değerdir; ad, telefon ve IP tutulmaz.

    "Powered by" bağlantısının tıklamaları AddStorefrontPoweredByClicks.sql ile eklenir.

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.StorefrontClicks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontClicks
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontClicks PRIMARY KEY DEFAULT NEWID(),
        CompanyId   UNIQUEIDENTIFIER NOT NULL,
        VisitorId   UNIQUEIDENTIFIER NOT NULL,
        ClickType   NVARCHAR(20)     NOT NULL,
        Placement   NVARCHAR(20)     NOT NULL,
        Label       NVARCHAR(60)     NULL,
        Target      NVARCHAR(500)    NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontClicks_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontClicks_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontClicks_ClickType CHECK (ClickType IN (N'chat_open', N'order_tracking', N'link', N'message', N'product_details', N'product_cart', N'product_site')),
        CONSTRAINT CK_StorefrontClicks_Placement CHECK (Placement IN (N'launcher', N'teaser', N'chat', N'assistant', N'product_card', N'product_sheet'))
    );
    CREATE INDEX IX_StorefrontClicks_Company ON dbo.StorefrontClicks (CompanyId, CreatedDate)
        INCLUDE (VisitorId, ClickType, Placement, Label, Target);
END
GO
