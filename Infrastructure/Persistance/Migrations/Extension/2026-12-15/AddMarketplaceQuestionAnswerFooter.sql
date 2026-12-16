/*
    Soru & Cevap: AI cevabının sonuna eklenen metin.

    dbo.MarketplaceQuestionAiSettings
        AnswerFooter               Şirketin yazdığı metin (imza, teşekkür); AI'ın yazdığı her cevabın sonuna olduğu gibi
                                   eklenir. Boşsa eklenmez.
        AddFooterToManualAnswers   1 ise metin panelden gönderilen her cevabın (elle yazılan dahil) sonuna da eklenir.

    Var olan kayıtlar boş / 0 kalır; bugünkü davranış değişmez.
    Önkoşul: Migrations/Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql.
    İdempotenttir. API açılırken de çalışır (Persistance projesine gömülü, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
*/

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'AnswerFooter') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings ADD AnswerFooter NVARCHAR(300) NULL;

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'AddFooterToManualAnswers') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings ADD AddFooterToManualAnswers BIT NOT NULL
        CONSTRAINT DF_MarketplaceQuestionAiSettings_AddFooterToManualAnswers DEFAULT 0;
