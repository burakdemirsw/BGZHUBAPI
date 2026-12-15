/*
    E-Ticaret AI Asistanı — sohbetten değişim talebi iade talebinden ayrı açılır (Ayarlar > Sipariş ve Stok).

      dbo.StorefrontWidgets.IsOrderExchangeEnabled   1: telefonunu doğrulayan ziyaretçi sohbetten değişim talebi açabilir
                                                     (ürünün yerine başka beden / renk). IsOrderReturnEnabled artık yalnız
                                                     iadedir (para iadesi, hediye çeki…).

    Kolon ilk eklenirken iade ayarının değerini alır: iade / değişim talebini açmış mağazada ikisi de açık kalır, davranış
    değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de çalışır (gömülü: StorefrontOrderExchange.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur). Yeni kolon aynı toplu işte derlenemeyeceği için değer EXEC ile yazılır.
    Önkoşul: CreateStorefrontTables.sql, AddStorefrontOrderReturn.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOrderExchangeEnabled') IS NULL
BEGIN
    ALTER TABLE dbo.StorefrontWidgets ADD IsOrderExchangeEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsOrderExchangeEnabled DEFAULT (0);

    EXEC (N'UPDATE dbo.StorefrontWidgets SET IsOrderExchangeEnabled = IsOrderReturnEnabled WHERE IsOrderReturnEnabled = 1;');
END
