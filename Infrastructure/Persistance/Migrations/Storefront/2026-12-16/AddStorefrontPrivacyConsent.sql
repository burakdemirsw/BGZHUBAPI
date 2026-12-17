/*
    E-Ticaret AI Asistanı — KVKK onay kutusu (Ayarlar > Müşteri Bilgileri).

      dbo.StorefrontWidgets.IsPrivacyConsentRequired   1: ad / telefon istenen formlarda KVKK aydınlatma metni zorunlu onay
                                                       kutusuyla istenir, işaretlenmeden form gönderilmez (yalnız
                                                       PrivacyNoticeUrl doluyken açılır); 0 (varsayılan): yalnız bağlantı
                                                       gösterilir.

    Kolon 0 ile eklenir: var olan mağazalarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken
    de çalışır (gömülü: StorefrontPrivacyConsent.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan
    ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql, AddStorefrontPrivacyNotice.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsPrivacyConsentRequired') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsPrivacyConsentRequired BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsPrivacyConsentRequired DEFAULT (0);
