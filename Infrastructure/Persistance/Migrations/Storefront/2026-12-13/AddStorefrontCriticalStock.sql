/*
    E-Ticaret AI Asistanı — kritik stok (sitedeki stok gerçeği tutmayabilir diye satılmayan son adetler).

      dbo.StorefrontWidgets         + CriticalStock: sohbette satılabilir stok = sitedeki stok - CriticalStock (varyant
                                      başına); 0 = stoğun tamamı satılır (mevcut widget'lar değişmez)
      dbo.StorefrontCatalogProducts + MaxVariantStock: stoğu en yüksek varyantın stoğu; ürün dizini senkronlanınca dolar,
                                      boşken TotalStock'a bakılır

    Önkoşul: CreateStorefrontTables.sql, AddStorefrontCatalogAndKnowledge.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'CriticalStock') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD CriticalStock INT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_CriticalStock DEFAULT (0);
GO

IF COL_LENGTH(N'dbo.StorefrontCatalogProducts', N'MaxVariantStock') IS NULL
    ALTER TABLE dbo.StorefrontCatalogProducts ADD MaxVariantStock DECIMAL(18, 2) NULL;
GO
