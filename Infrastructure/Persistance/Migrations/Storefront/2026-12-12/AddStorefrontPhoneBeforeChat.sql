/*
    E-Ticaret AI Asistanı — sohbetten önce cep telefonu.

      dbo.StorefrontWidgets        + IsPhoneRequiredBeforeChat: ziyaretçi sohbete yazmadan önce cep telefonunu girer
                                     (varsayılan açık; var olan widget'lar da açık başlar, panelden kapatılabilir)
      dbo.StorefrontChatSessions   + VisitorPhone: sohbet başında girilen cep telefonu (5XXXXXXXXX, doğrulanmaz);
                                     Sohbetler ekranında görünür, aranır, sipariş formuna hazır gelir

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsPhoneRequiredBeforeChat') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsPhoneRequiredBeforeChat BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsPhoneRequiredBeforeChat DEFAULT 1;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'VisitorPhone') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD VisitorPhone NVARCHAR(20) NULL;
GO
