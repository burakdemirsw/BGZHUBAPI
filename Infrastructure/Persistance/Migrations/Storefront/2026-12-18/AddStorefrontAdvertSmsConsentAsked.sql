/*
    Web Sitesi AI Asistanı — telefon istenen formlarda kampanya ve hatırlatma SMS'i izni sorulsun mu
    (Ayarlar > Sipariş ve Stok > Yarım kalan sepeti hatırlat > Kampanya SMS'i izni iste).

      dbo.StorefrontWidgets.IsAdvertSmsConsentAsked   1 (varsayılan): sepet hatırlatması açıkken formlarda işaretsiz izin kutusu çıkar;
                                                      0: kutu çıkmaz, yeni izin toplanmaz; hatırlatma yalnız önceden izin verene gider.

    Kolon 1 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de
    çalışır (gömülü: StorefrontAdvertSmsConsentAsked.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan
    ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsAdvertSmsConsentAsked') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsAdvertSmsConsentAsked BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsAdvertSmsConsentAsked DEFAULT (1);
