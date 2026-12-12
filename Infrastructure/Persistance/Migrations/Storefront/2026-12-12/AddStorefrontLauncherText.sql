/*
    E-Ticaret AI Asistanı — sohbet düğmesinin balon yazısı.

      dbo.StorefrontWidgets        + LauncherText: sitedeki sohbet düğmesinin yanında çıkan balonun yazısı
                                     (en fazla 80 karakter; boşsa balon çıkmaz, düğme yalnız hareketlenir)

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'LauncherText') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD LauncherText NVARCHAR(80) NULL;
GO
