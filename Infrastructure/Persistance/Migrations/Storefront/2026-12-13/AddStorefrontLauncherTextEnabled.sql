/*
    E-Ticaret AI Asistanı — karşılama balonunun kendiliğinden açılması ayara bağlı.

      dbo.StorefrontWidgets        + IsLauncherTextEnabled: 1 (varsayılan) balon sayfa açılınca kendiliğinden çıkar;
                                     0 çıkmaz, yalnız sohbet düğmesi görünür. LauncherText kayıtlı kalır.

    Önkoşul: CreateStorefrontTables.sql, AddStorefrontLauncherText.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsLauncherTextEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsLauncherTextEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsLauncherTextEnabled DEFAULT 1;
GO
