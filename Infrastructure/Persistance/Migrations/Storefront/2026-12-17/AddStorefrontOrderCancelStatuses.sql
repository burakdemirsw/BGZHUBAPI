/*
    E-Ticaret AI Asistanı — sohbetten iptal edilebilecek siparişlerin durumları (Ayarlar > Sipariş ve Stok).

      dbo.StorefrontWidgets.OrderCancelStatusCodes   Sitedeki sipariş durumlarının kodları, virgülle ayrılmış (Ticimax 0,1,2,3;
                                                     ikas / Shopify WAITING_PAYMENT,UNFULFILLED). NULL (varsayılan): mağaza
                                                     seçmedi, platformun önerilen durumları (hazırlanmamış siparişler) geçerli.

    Eski ayar OrderCancelLimit'in yerini alır: preparation (hazırlanana kadar) önerilen durumlarla aynıdır, NULL kalır;
    shipping (kargoya verilene kadar) seçmiş mağazaya Ticimax'in hazırlanan durumları da yazılır. OrderCancelLimit kolonu
    durur (varsayılanı vardır), API artık okumaz.

    İdempotenttir: kolon varsa hiçbir şey yapmaz, mağazanın seçimi değişmez. API açılırken de çalışır (gömülü:
    StorefrontOrderCancelStatuses.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını
    okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: 2026-12-14/AddStorefrontOrderCancel.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OrderCancelStatusCodes') IS NULL
BEGIN
    ALTER TABLE dbo.StorefrontWidgets ADD OrderCancelStatusCodes NVARCHAR(400) NULL;

    EXEC (N'UPDATE dbo.StorefrontWidgets SET OrderCancelStatusCodes = N''0,1,2,3,4,5'' WHERE OrderCancelLimit = N''shipping'';');
END
