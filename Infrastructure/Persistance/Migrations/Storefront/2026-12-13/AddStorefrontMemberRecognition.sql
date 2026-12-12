/*
    E-Ticaret AI Asistanı — sitedeki üyeyi telefonla tanıma ve kayıtlı adresini kullanma.

      dbo.StorefrontChatSessions   + IsCustomerRecognized: oturumun müşterisi girilen telefonla siteden bulundu (bilgileri
                                     sohbette yazılmadı); telefon doğrulanmadıkça ad / e-posta maskeli gösterilir
      dbo.StorefrontCarts          + IsSavedAddress: teslimat adresi sitedeki kayıtlı adreslerden seçildi; telefon
                                     doğrulanmadıkça maskeli gösterilir

    Var olan oturum ve sepetlerde ikisi de 0'dır (bilgiler sohbette girilmişti).
    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'IsCustomerRecognized') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD IsCustomerRecognized BIT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_IsCustomerRecognized DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontCarts', N'IsSavedAddress') IS NULL
    ALTER TABLE dbo.StorefrontCarts ADD IsSavedAddress BIT NOT NULL
        CONSTRAINT DF_StorefrontCarts_IsSavedAddress DEFAULT 0;
GO
