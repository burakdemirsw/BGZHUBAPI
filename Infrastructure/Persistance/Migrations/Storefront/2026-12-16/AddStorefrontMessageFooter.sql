/*
    E-Ticaret AI Asistanı — mesajların sonuna eklenen metin (Ayarlar > Görünüm > Mesaj sonu).

      dbo.StorefrontWidgets.MessageFooter                 Asistanın her cevabının sonuna olduğu gibi eklenen kelime, cümle
                                                          ya da emoji (en fazla 200); NULL ise eklenmez.
      dbo.StorefrontWidgets.AddFooterToOperatorMessages   1: metin temsilcinin Sohbetler'den yazdığı mesajların sonuna da
                                                          eklenir; 0 (varsayılan): yalnız asistanın cevaplarına.

    Kolonlar NULL / 0 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API
    açılırken de çalışır (gömülü: StorefrontMessageFooter.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan
    asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'MessageFooter') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD MessageFooter NVARCHAR(200) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'AddFooterToOperatorMessages') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD AddFooterToOperatorMessages BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_AddFooterToOperatorMessages DEFAULT (0);
