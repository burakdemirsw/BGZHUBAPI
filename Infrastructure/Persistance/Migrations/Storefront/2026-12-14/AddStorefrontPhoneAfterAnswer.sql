/*
    E-Ticaret AI Asistanı — telefonun ilk cevaptan sonra istenmesi (Ayarlar > Müşteri Bilgileri).

      dbo.StorefrontWidgets.IsPhoneAskedAfterAnswer   1: ziyaretçi sorusunu yazar, asistan cevaplar, ad soyad ve telefon
                                                      sonra istenir (isteğe bağlı); yetkiliye bildirmede zorunludur

    Sohbetten önce telefon (IsPhoneRequiredBeforeChat) açıkken geçerli değildir. Var olan asistanlarda kapalı başlar, davranış
    değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontPhoneAfterAnswer.Fields.sql, AppSchemaInstaller);
    API'nin bu sürümü kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni
    olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsPhoneAskedAfterAnswer') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsPhoneAskedAfterAnswer BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsPhoneAskedAfterAnswer DEFAULT (0);
