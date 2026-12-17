/*
    Web Sitesi AI Asistanı — her siteye ve sektöre uygun asistan (Ayarlar > Genel).

      dbo.StorefrontWidgets.AssistantMode       sitenin ne yaptığı: sales (ürün satar, varsayılan), service (hizmet verir),
                                                software (yazılım satar). Ürün satmayan sitede ürün ve sipariş özellikleri sunulmaz.
      dbo.StorefrontWidgets.IsLeadFormEnabled   1: asistan teklif, demo ya da görüşme isteyene talep formu gösterir; 0 (varsayılan).
      dbo.ExtensionDefinitions 'customsite'     "Kendi Sitem": e-ticaret altyapısı olmayan site. Ayarı ve bağlantı bilgisi yoktur;
                                                şirketin satırı asistan bu siteyle kaydedilince açılır. Mention boş: AI Sohbet'te
                                                eklenti olarak görünmez.

    Var olan mağazalarda davranış değişmez. İdempotenttir (kolon / tanım varsa dokunmaz). API açılırken de çalışır (gömülü:
    StorefrontAssistantMode.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan asistan ayarlarını okuyamaz. GO ve
    süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'AssistantMode') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD AssistantMode NVARCHAR(20) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_AssistantMode DEFAULT (N'sales');

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsLeadFormEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsLeadFormEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsLeadFormEnabled DEFAULT (0);

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitions WHERE Code = N'customsite')
   AND EXISTS (SELECT 1 FROM dbo.ExtensionCategories WHERE Code = N'website')
    INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), N'customsite', N'Kendi Sitem', N'website', 1, SYSDATETIME(), SYSDATETIME());
