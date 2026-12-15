/*
    E-Ticaret AI Asistanı — sohbetin altındaki "Powered by" bağlantısı ayara bağlı (Ayarlar > Görünüm).

      dbo.StorefrontWidgets.IsPoweredByEnabled   1 (varsayılan): bağlantı sohbetin ve "Mesajlar" ekranının altında durur;
                                                 0: gösterilmez.
      dbo.StorefrontWidgets.PoweredByUrl         Bağlantının adresi (https, en fazla 500); NULL ise hazır adres
                                                 (StorefrontCodes.PoweredBy.DefaultUrl, bogazicisoft.com).

    Kolonlar 1 / NULL ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API
    açılırken de çalışır (gömülü: StorefrontPoweredBy.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan asistan
    ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsPoweredByEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsPoweredByEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsPoweredByEnabled DEFAULT (1);

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'PoweredByUrl') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD PoweredByUrl NVARCHAR(500) NULL;
