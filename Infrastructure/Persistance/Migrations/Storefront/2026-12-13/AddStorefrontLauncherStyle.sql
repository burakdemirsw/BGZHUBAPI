/*
    E-Ticaret AI Asistanı — sitedeki sohbet düğmesinin biçimi.

      dbo.StorefrontWidgets        + LauncherStyle: round (yalnız simge olan yuvarlak düğme, varsayılan) / bar (sohbetin
                                     başlığı ve simge olan çubuk). Mevcut kayıtlar yuvarlak kalır.

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'LauncherStyle') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD LauncherStyle NVARCHAR(10) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_LauncherStyle DEFAULT N'round';
GO
