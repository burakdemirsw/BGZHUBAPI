/*
    E-Ticaret AI Asistanı — kombin ürünler (Ayarlar > Sipariş ve Stok).

      dbo.StorefrontWidgets.IsCombinationEnabled   1: asistan mağazanın sitesinde (Ticimax) tanımladığı kombinleri önerir;
                                                   0 (varsayılan): kombinler kullanılmaz.

    Kombinler burada saklanmaz, siteden okunur. Kolon 0 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir
    (kolon varsa hiçbir şey yapmaz). API açılırken de çalışır (gömülü: StorefrontCombinations.Fields.sql, AppSchemaInstaller);
    API'nin bu sürümü kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni
    olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsCombinationEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsCombinationEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsCombinationEnabled DEFAULT (0);
