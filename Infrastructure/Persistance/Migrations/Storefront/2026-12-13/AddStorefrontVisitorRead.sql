/*
    E-Ticaret AI Asistanı — ziyaretçi cevapları gördü mü (Sohbetler ekranında "Görüldü" / "Görülmedi").

      dbo.StorefrontChatSessions   + VisitorReadDate: ziyaretçinin gördüğü son cevabın (AI / temsilci) tarihi (UTC); bu
                                     tarihe kadar yazılanlar görülmüştür

    Var olan oturumlarda boştur: görülüp görülmediği bilinmez, ekranda bir şey yazmaz. Ziyaretçi sohbeti yeniden açınca dolar.
    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'VisitorReadDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD VisitorReadDate DATETIME2 NULL;
GO
