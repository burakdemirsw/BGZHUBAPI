/*
    E-Ticaret AI Asistanı — sohbet penceresinin teması.

      dbo.StorefrontWidgets        + ThemeCode: classic (Klasik, varsayılan) / boutique (Butik) / soft (Yumuşak) / dark (Koyu).
                                     Renk AccentColor'dan gelmeye devam eder; mevcut kayıtlar Klasik kalır.

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'ThemeCode') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD ThemeCode NVARCHAR(20) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_ThemeCode DEFAULT N'classic';
GO
