/*
    E-Ticaret AI Asistanı — yönlendirmelerin karşılama balonunda görünmesi ayara bağlı (Ayarlar > Yönlendirmeler).

      dbo.StorefrontWidgets.IsTeaserShortcutsEnabled   1 (varsayılan): dokunmatik ekranda "sohbet düğmesinde göster"i açık
                                                       yönlendirmeler balonun altında durur; 0: balonda yalnız yazı vardır.
                                                       Bilgisayardaki yelpaze ve sohbetin başındaki düğmeler değişmez.

    Kolon 1 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken
    de çalışır (gömülü: StorefrontTeaserShortcuts.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan
    ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTeaserShortcutsEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsTeaserShortcutsEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsTeaserShortcutsEnabled DEFAULT (1);
