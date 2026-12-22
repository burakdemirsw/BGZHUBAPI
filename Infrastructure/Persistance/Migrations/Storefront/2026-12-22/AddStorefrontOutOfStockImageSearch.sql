/*
    Web Sitesi AI Asistanı — resimle aramada stokta olmayan ürünler (Ayarlar > Sipariş ve Stok).

      dbo.StorefrontWidgets.IsOutOfStockImageSearchEnabled   1: stokta olmayan ürünlerin görselleri de taranır, müşterinin
                                                             gönderdiği fotoğrafla bulunur. 0 (varsayılan): yalnız stoktaki
                                                             ürünlerin görselleri taranır (Qdrant'ta yer tutmasın diye); stoğu
                                                             biten ürünün vektörleri görsel tarama işinde silinir.

    Kolon 0 ile eklenir: yalnız stoktakiler taranır (kullanıcı kararı, 2026-12-22). İdempotenttir (kolon varsa hiçbir şey yapmaz).
    API açılırken de çalışır (gömülü: StorefrontOutOfStockImageSearch.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolon
    olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOutOfStockImageSearchEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsOutOfStockImageSearchEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsOutOfStockImageSearchEnabled DEFAULT (0);
