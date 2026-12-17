/*
    E-Ticaret AI Asistanı — "Bedenimi Bul" müşteriyi sohbete aktarsın mı (Ayarlar > Görünüm > Ürün sayfası).

      dbo.StorefrontWidgets.IsSizeFinderInChat   1 (varsayılan): düğme sohbeti açar, beden sohbette söylenir;
                                                 0: beden ürün sayfasındaki pencerede söylenir, sohbet açılmaz.

    Kolon 1 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de
    çalışır (gömülü: StorefrontSizeFinderInChat.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını
    okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: AddStorefrontSizeFinder.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsSizeFinderInChat') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsSizeFinderInChat BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsSizeFinderInChat DEFAULT (1);
