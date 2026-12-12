/*
    Soru & Cevap: otomatik cevaplamada test modu.

    dbo.MarketplaceQuestionAiChannelSettings
        IsTestMode   1: otomatik cevaplama soruları AI ile cevaplar ama pazaryerine göndermez; gönderilecek cevap taslak
                     olarak kontrol bekler. Kullanıcının elle gönderdiği cevap etkilenmez.
    dbo.MarketplaceQuestionAiDrafts
        IsTestMode   1: otomatik cevaplama bu cevabı gönderecekti, test modu yüzünden göndermedi (Status PENDING_REVIEW).

    Var olan kayıtlar 0 ile dolar; bugünkü davranış değişmez.
    Önkoşul: Migrations/Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql.
    API'nin bu sürümü kolonlar olmadan çalışmaz: script API yayınından ÖNCE çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionAiChannelSettings', N'IsTestMode') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiChannelSettings ADD IsTestMode BIT NOT NULL
        CONSTRAINT DF_MarketplaceQuestionAiChannelSettings_IsTestMode DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionAiDrafts', N'IsTestMode') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiDrafts ADD IsTestMode BIT NOT NULL
        CONSTRAINT DF_MarketplaceQuestionAiDrafts_IsTestMode DEFAULT 0;
GO
