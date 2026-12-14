/*
    E-Ticaret AI Asistanı — sohbetten verilen siparişin e-ticaret sitesindeki kaynağı (Ticimax SiparisKaynagi).

      dbo.StorefrontWidgets.OrderSourceName   firmanın seçtiği kaynak; NULL: varsayılan ("BGZHUB")

    Var olan kayıtlar değişmez, siparişleri "BGZHUB" kaynağıyla gitmeye devam eder. E-Ticaret SMS de bu kolonu okur
    (OrderSmsKnownChannelReader). İdempotenttir. API açılırken de çalışır (gömülü: StorefrontOrderSource.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OrderSourceName') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD OrderSourceName NVARCHAR(50) NULL;
