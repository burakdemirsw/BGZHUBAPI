/*
    E-Ticaret SMS: Shopify sitesi. Shopify siparişleri sitenin bildirimiyle (webhook: orders/create, orders/updated) gelir; adresler firma
    Shopify sitesini E-Ticaret SMS'te seçip kaydedince Shopify'a API'den kaydedilir.

      dbo.OrderSmsProviderStatuses  Shopify'ın SMS durumları. Shopify durumu ayrı alanlarda tutar (iptal, ödeme, gönderim); kod bunlardan
                                    ortak kuralla tek koda indirilir (Extension.Application ShopifyOrderStatusKeys +
                                    OrderSms.Persistance/Concretes/Sources/ShopifyOrderSmsStatus.cs). WAITING_PAYMENT ve DELIVERED
                                    Shopify'ın kendi kodu değildir: hazırlanmamış ve ödemesi beklenen (havale / EFT) sipariş; bütün
                                    gönderileri teslim edilen sipariş. Kapıda ödemeli sipariş UNFULFILLED (Sipariş Alındı) sayılır.
      dbo.OrderSmsProviderChannels  Shopify'ın sipariş kaynakları (sourceName). Mağazanın kendi kaynakları sabit adla yazılır
                                    (ShopifyOrderSmsSource.OwnSourceNames): web sitesi ve Shopify panelinden / mobilden elle sipariş açık,
                                    mağaza satışı (POS) kapalı başlar. Başka kaynaklar (pazaryeri, satış kanalı uygulamaları) Shopify'ın
                                    yazdığı adla gelir, ilk görüldüklerinde kapalıdır.

    Metinler Ticimax ve ikas'takilerle aynı biçimdedir ({CustomerName} {OrderNumber} {BrandName} {CargoCompany} {TrackingNumber} {TrackingUrl}).
    İdempotenttir; satırlar yalnız yoksa eklenir. Önkoşul: CreateOrderSmsTables.sql, AddOrderSmsChannels.sql.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

INSERT INTO dbo.OrderSmsProviderStatuses (ProviderCode, StatusCode, StatusName, Description, DefaultTemplate, MaxOrderAgeHours, SortOrder)
SELECT v.ProviderCode, v.StatusCode, v.StatusName, v.Description, v.DefaultTemplate, v.MaxOrderAgeHours, v.SortOrder
FROM (VALUES
    (N'shopify', N'WAITING_PAYMENT',     N'Ödeme Bekliyor',          N'Havale / EFT gibi ödemesi beklenen siparişte (kapıda ödemeli sipariş "Sipariş Alındı" sayılır). 24 saatten eski siparişlere gönderilmez.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz ödeme bekliyor. Ödemeniz ulaştığında siparişiniz hazırlanacaktır. {BrandName}', 24, 1),
    (N'shopify', N'UNFULFILLED',         N'Sipariş Alındı',          N'Sipariş verildiğinde (ödendi ya da kapıda ödemeli), hazırlanmadan önce. 24 saatten eski siparişlere gönderilmez.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz alınmıştır. Teşekkür ederiz. {BrandName}', 24, 2),
    (N'shopify', N'IN_PROGRESS',         N'Hazırlanıyor',            N'Siparişin hazırlanmasına başlandığında (depo ya da gönderim uygulaması işi aldığında).',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz hazırlanıyor. {BrandName}', NULL, 3),
    (N'shopify', N'PARTIALLY_FULFILLED', N'Kısmen Kargoya Verildi',  N'Siparişin bir kısmı kargoya verildiğinde. Metinde takip numarası varsa SMS, takip numarası siteye girilince gider.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki bazı ürünler {CargoCompany} ile kargoya verilmiştir. Takip no: {TrackingNumber} {TrackingUrl} {BrandName}', NULL, 4),
    (N'shopify', N'FULFILLED',           N'Kargoya Verildi',         N'Sipariş kargoya verildiğinde. Metinde takip numarası varsa SMS, takip numarası siteye girilince gider.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz {CargoCompany} ile kargoya verilmiştir. Takip no: {TrackingNumber} {TrackingUrl} {BrandName}', NULL, 5),
    (N'shopify', N'DELIVERED',           N'Teslim Edildi',           N'Bütün gönderiler teslim edildiğinde (kargo firması teslimi Shopify''a bildiriyorsa).',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz teslim edilmiştir. Bizi tercih ettiğiniz için teşekkür ederiz. {BrandName}', NULL, 6),
    (N'shopify', N'CANCELLED',           N'İptal Edildi',            N'Sipariş iptal edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz iptal edilmiştir. {BrandName}', NULL, 7),
    (N'shopify', N'REFUNDED',            N'İade Edildi',             N'Siparişin bütün tutarı iade edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizin iadesi yapılmıştır. {BrandName}', NULL, 8)
) AS v (ProviderCode, StatusCode, StatusName, Description, DefaultTemplate, MaxOrderAgeHours, SortOrder)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.OrderSmsProviderStatuses s
    WHERE s.ProviderCode = v.ProviderCode AND s.StatusCode = v.StatusCode);
GO

INSERT INTO dbo.OrderSmsProviderChannels (ProviderCode, ChannelKey, ChannelName, IsMarketplace, IsSmsEnabledByDefault, SortOrder)
SELECT v.ProviderCode, v.ChannelKey, v.ChannelName, v.IsMarketplace, v.IsSmsEnabledByDefault, v.SortOrder
FROM (VALUES
    /* Mağazanın kendi kaynakları (Shopify sourceName → sabit ad) */
    (N'shopify', N'websitesi',                N'Web Sitesi',                    0, 1, 1),
    (N'shopify', N'shopifypaneliellesiparis', N'Shopify Paneli (elle sipariş)', 0, 1, 2),
    (N'shopify', N'shopifymobilellesiparis',  N'Shopify Mobil (elle sipariş)',  0, 1, 3),
    (N'shopify', N'magazasatisipos',          N'Mağaza Satışı (POS)',           0, 0, 4),
    (N'shopify', N'unspecified',              N'Kaynağı Belirtilmemiş',         0, 0, 7)
) AS v (ProviderCode, ChannelKey, ChannelName, IsMarketplace, IsSmsEnabledByDefault, SortOrder)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.OrderSmsProviderChannels c
    WHERE c.ProviderCode = v.ProviderCode AND c.ChannelKey = v.ChannelKey);
GO
