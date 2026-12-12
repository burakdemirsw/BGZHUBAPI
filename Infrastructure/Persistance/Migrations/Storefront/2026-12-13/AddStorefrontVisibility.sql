/*
    E-Ticaret AI Asistanı — sohbetin sitede göründüğü saatler.

      dbo.StorefrontWidgets        + VisibilityMode: always (her zaman, varsayılan) / within (yalnız mesai saatlerinde) /
                                     outside (yalnız mesai saatleri dışında). Günler ve saatler WorkingHoursJson'dadır.

    Önkoşul: CreateStorefrontTables.sql, AddStorefrontWorkingHours.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'VisibilityMode') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD VisibilityMode NVARCHAR(10) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_VisibilityMode DEFAULT N'always';
GO
