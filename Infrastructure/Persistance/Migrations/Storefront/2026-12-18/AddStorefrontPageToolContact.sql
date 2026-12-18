/*
    Web Sitesi AI Asistanı — ürün sayfasındaki her düğme aracı göstermeden önce ad soyad ve telefon isteyip istemeyeceğini kendi
    ayarıyla seçer (Ayarlar > Özellikler, aracın penceresi). "Bedenimi Bul"unki IsSizeFinderContactRequired, "Ne Zaman Gelir?"inki
    DeliveryEstimateJson.IsContactRequired'dır (kolon gerekmez).

      dbo.StorefrontWidgets.IsStockAlertContactRequired   1 (varsayılan): "Gelince Haber Ver" bedenleri göstermeden önce ad soyad ve
                                                          telefon ister; 0: bedenler doğrudan gelir, SMS için telefonu kart sorar.
      dbo.StorefrontWidgets.IsCombineContactRequired      1 (varsayılan): "Kombinini Gör" ürünleri göstermeden önce ister; 0: sormaz.
      dbo.StorefrontWidgets.IsTryOnContactRequired        1 (varsayılan): "Üzerimde Gör" formu göstermeden önce ister; 0: sormaz.

    Kolonlar 1 ile eklenir: var olan mağazalarda bugünkü davranış (her zaman istenir) sürer. İdempotenttir (kolon varsa hiçbir şey
    yapmaz). API açılırken de çalışır (gömülü: StorefrontPageToolContact.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar
    olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsStockAlertContactRequired') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsStockAlertContactRequired BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsStockAlertContactRequired DEFAULT (1);

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsCombineContactRequired') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsCombineContactRequired BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsCombineContactRequired DEFAULT (1);

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTryOnContactRequired') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsTryOnContactRequired BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsTryOnContactRequired DEFAULT (1);
