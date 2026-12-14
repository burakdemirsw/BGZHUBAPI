/*
    E-Ticaret AI Asistanı — "Yetkiliye bildireyim mi?" sorusunun aç / kapa ayarı (Ayarlar > Çalışma Saatleri).

      dbo.StorefrontWidgets.IsOperatorRequestEnabled   1 (varsayılan): asistan çözemediği konuda yetkiliye bildirmeyi sorar

    Var olan asistanlarda açık başlar, davranış değişmez. İdempotenttir. API açılırken de çalışır (gömülü:
    StorefrontOperatorRequestSetting.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını
    okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOperatorRequestEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsOperatorRequestEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsOperatorRequestEnabled DEFAULT (1);
