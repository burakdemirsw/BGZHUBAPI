/*
    E-Ticaret AI Asistanı — sohbetin yönlendirmeleri (balondaki ve sohbetteki düğmeler, asistanın gösterdiği sayfalar).

      dbo.StorefrontWidgets        + ShortcutsJson: [{ type, label, url, message, assistantHint, isShownInLauncher }];
                                     type: order_tracking / link / message. NULL = hiç kaydedilmedi (varsayılan: sipariş
                                     takip), [] = yönlendirme yok.

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'ShortcutsJson') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD ShortcutsJson NVARCHAR(MAX) NULL;
GO
