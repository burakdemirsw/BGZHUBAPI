/*
    Web Sitesi AI Asistanı — ürün sayfasındaki "Gelince Haber Ver", "Kombinini Gör" ve "Üzerimde Gör" düğmeleri müşteriyi sohbete
    aktarıp aktarmayacağını kendi ayarıyla seçer (Ayarlar > Özellikler, aracın penceresi). Kapalıyken araç sitenin ürün sayfasındaki
    küçük penceredir, sohbete bir şey yazılmaz. "Bedenimi Bul"unki IsSizeFinderInChat, "Ne Zaman Gelir?"inki
    DeliveryEstimateJson.IsInChat'tir (kolon gerekmez).

      dbo.StorefrontWidgets.IsStockAlertInChat   1 (varsayılan): "Gelince Haber Ver" sohbeti açar; 0: beden seçimi ve kayıt penceredir.
      dbo.StorefrontWidgets.IsCombineInChat      1 (varsayılan): "Kombinini Gör" sohbeti açar; 0: ürünler penceredir, sitede açılır.
      dbo.StorefrontWidgets.IsTryOnInChat        1 (varsayılan): "Üzerimde Gör" sohbeti açar; 0: form ve görsel penceredir.

    Kolonlar 1 ile eklenir: var olan mağazalarda bugünkü davranış (sohbete aktarılır) sürer. İdempotenttir (kolon varsa hiçbir şey
    yapmaz). API açılırken de çalışır (gömülü: StorefrontPageToolInChat.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar
    olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsStockAlertInChat') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsStockAlertInChat BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsStockAlertInChat DEFAULT (1);

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsCombineInChat') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsCombineInChat BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsCombineInChat DEFAULT (1);

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTryOnInChat') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsTryOnInChat BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsTryOnInChat DEFAULT (1);
