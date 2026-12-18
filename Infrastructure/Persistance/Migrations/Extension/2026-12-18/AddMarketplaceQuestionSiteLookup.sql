/*
    Soru & Cevap: ürün bilgisinin e-ticaret sitesinden de okunması.

    dbo.MarketplaceQuestionAiSettings
        SiteCompanyExtensionId   Ürün bilgisinin de okunduğu site (şirketin Ticimax / ikas / Shopify eklentisi); boşsa site
                                 kullanılmaz. Eklentiye FK yoktur: eklenti silinirse site okunmaz.
        SiteLookupMode           Siteye ne zaman bakılacağı: missing = ürün pazaryerinden okunamazsa, always = her soruda
                                 (pazaryerinde yazmayan ölçü, kumaş gibi bilgi için).

    Var olan kayıtlarda site boş kalır; bugünkü davranış değişmez.
    Önkoşul: Migrations/Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql.
    İdempotenttir. API açılırken de çalışır (Persistance projesine gömülü, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
*/

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'SiteCompanyExtensionId') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings ADD SiteCompanyExtensionId UNIQUEIDENTIFIER NULL;

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'SiteLookupMode') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings ADD SiteLookupMode NVARCHAR(20) NOT NULL
        CONSTRAINT DF_MarketplaceQuestionAiSettings_SiteLookupMode DEFAULT N'missing';
