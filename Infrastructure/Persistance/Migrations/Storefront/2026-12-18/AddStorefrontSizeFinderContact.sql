/*
    Web Sitesi AI Asistanı — "Bedenimi Bul" bedeni söylemeden önce ad soyad ve telefon istesin mi (Ayarlar > Bedenimi Bul).

      dbo.StorefrontWidgets.IsSizeFinderContactRequired   1 (varsayılan): önce ad soyad ve telefon istenir, sonra beden formu gelir;
                                                          0: beden formu doğrudan gelir (sohbette de, sayfadaki pencerede de).

    Kolon 1 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de
    çalışır (gömülü: StorefrontSizeFinderContact.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını
    okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: AddStorefrontSizeFinder.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsSizeFinderContactRequired') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsSizeFinderContactRequired BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsSizeFinderContactRequired DEFAULT (1);
