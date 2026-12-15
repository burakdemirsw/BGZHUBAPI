/*
    Soru & Cevap: AI emin olmasa da cevabı gönderilecek konular.

    dbo.MarketplaceQuestionAiChannelSettings
        AlwaysSendCategories   Virgülle konu kodları (stock,shipping…); AutoAnswerCategories'in alt kümesidir. Bu konularda
                               AI'ın kontrol istediği cevap taslakta beklemez, pazaryerine gönderilir. Konu yalnız
                               AutoAnswerCategories'te ise emin olunmayan cevap, hiçbirinde değilse her cevap onay bekler.

    Var olan kayıtlar boş dolar; bugünkü davranış değişmez.
    Önkoşul: Migrations/Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql.
    İdempotenttir. API açılırken de çalışır (Persistance projesine gömülü, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
*/

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiChannelSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.MarketplaceQuestionAiChannelSettings', N'AlwaysSendCategories') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiChannelSettings ADD AlwaysSendCategories NVARCHAR(500) NOT NULL
        CONSTRAINT DF_MarketplaceQuestionAiChannelSettings_AlwaysSendCategories DEFAULT N'';
