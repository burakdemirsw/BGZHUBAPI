/*
    E-Ticaret AI Asistanı — sohbet başında telefonla birlikte ad soyad (tek kutu).

      dbo.StorefrontChatSessions   + VisitorName: ziyaretçinin yazdığı ad soyad; var olan oturumlarda boştur

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'VisitorName') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD VisitorName NVARCHAR(200) NULL;
GO
