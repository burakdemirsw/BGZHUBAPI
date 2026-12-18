/*
    Web Sitesi AI Asistanı — test modu (Ayarlar > Genel).

      dbo.StorefrontWidgets.IsTestMode   1: sohbet sitede yayınlanmaz; sitenin ziyaretçisine sohbet düğmesi, balonlar ve ürün
                                         sayfası düğmeleri çıkmaz, sohbet uçları test bayrağı taşımayan isteği reddeder. Yalnız
                                         panelin önizlemesi ("Bu Sayfada Dene") ve sitede ?bgz_test=1 ile açılan tarayıcı sohbeti
                                         görür. 0 (varsayılan): sohbet herkese açıktır.

    Kolon 0 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de
    çalışır (gömülü: StorefrontTestMode.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını
    okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTestMode') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsTestMode BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsTestMode DEFAULT (0);
