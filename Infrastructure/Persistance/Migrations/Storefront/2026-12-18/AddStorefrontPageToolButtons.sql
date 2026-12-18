/*
    Web Sitesi AI Asistanı — ürün sayfasındaki araçların her biri kendi düğmesidir (Ayarlar > Özellikler); sohbette de çalışan
    araçların düğmesi ayrıca kapatılabilir.

      dbo.StorefrontWidgets.IsStockAlertPageButtonEnabled   1 (varsayılan): "Gelince Haber Ver" ürün sayfasında düğme olarak da görünür;
                                                            0: yalnız sohbette sunulur.
      dbo.StorefrontWidgets.IsTryOnPageButtonEnabled        1 (varsayılan): tahmini görsel ürün sayfasında "Üzerimde Gör" düğmesiyle de
                                                            sunulur; 0: yalnız sohbette.

    Kolonlar 1 ile eklenir: var olan mağazalarda açık araçların düğmesi görünmeye devam eder. İdempotenttir (kolon varsa hiçbir şey
    yapmaz). API açılırken de çalışır (gömülü: StorefrontPageToolButtons.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar
    olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsStockAlertPageButtonEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsStockAlertPageButtonEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsStockAlertPageButtonEnabled DEFAULT (1);

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTryOnPageButtonEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsTryOnPageButtonEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsTryOnPageButtonEnabled DEFAULT (1);
