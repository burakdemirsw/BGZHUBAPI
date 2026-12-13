/*
    E-Ticaret AI Asistanı — KVKK aydınlatma metni bağlantısı.

      dbo.StorefrontWidgets        + PrivacyNoticeUrl: mağazanın KVKK sayfasının adresi (https). Sohbette ad / telefon
                                     istenen formlarda bağlantı olarak gösterilir; NULL ise gösterilmez.

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'PrivacyNoticeUrl') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD PrivacyNoticeUrl NVARCHAR(500) NULL;
GO
