/*
    E-Ticaret SMS: ikas sitesi. ikas siparişleri sitenin bildirimiyle (webhook: store/order/created, store/order/updated) gelir;
    adresler firma ikas sitesini E-Ticaret SMS'te seçip kaydedince ikas'a API'den kaydedilir.

      dbo.OrderSmsProviderStatuses  ikas'ın SMS durumları. Kod ikas'ın paket durumudur (orderPackageStatus); tamamen iptal / iade
                                    edilen siparişte siparişin durumu (CANCELLED, REFUNDED) geçerlidir. WAITING_PAYMENT ikas'ın
                                    kendi durumu değildir: hazırlanmamış ve ödemesi beklenen (havale / EFT) sipariş
                                    (OrderSms.Persistance/Concretes/Sources/IkasOrderSmsStatus.cs). Taslak siparişin durumu yoktur.
      dbo.OrderSmsProviderChannels  ikas'ın satış kanalları. Mağazanın kendi kanallarının adını mağaza verdiği için kanal türüne göre
                                    sabit adla yazılır (IkasOrderSmsSource.OwnChannelNames): web sitesi, B2B sitesi ve ikas
                                    paneli açık, mağaza satışı (POS) kapalı başlar. Pazaryeri kanalları adıyla gelir, kapalıdır.

    Metinler Ticimax'tekilerle aynı biçimdedir ({CustomerName} {OrderNumber} {BrandName} {CargoCompany} {TrackingNumber} {TrackingUrl}).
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
    (N'ikas', N'WAITING_PAYMENT',         N'Ödeme Bekliyor',             N'Havale / EFT gibi ödemesi beklenen siparişte. 24 saatten eski siparişlere gönderilmez.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz ödeme bekliyor. Ödemeniz ulaştığında siparişiniz hazırlanacaktır. {BrandName}', 24, 1),
    (N'ikas', N'UNFULFILLED',             N'Sipariş Alındı',             N'Sipariş verildiğinde, hazırlanmadan önce. 24 saatten eski siparişlere gönderilmez.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz alınmıştır. Teşekkür ederiz. {BrandName}', 24, 2),
    (N'ikas', N'READY_FOR_SHIPMENT',      N'Kargoya Hazır',              N'Sipariş paketlenip kargoya hazır olduğunda.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz hazırlanmıştır, kısa süre içinde kargoya verilecektir. {BrandName}', NULL, 3),
    (N'ikas', N'READY_FOR_PICK_UP',       N'Teslim Almaya Hazır',        N'Mağazadan teslim alınacak sipariş hazır olduğunda.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz mağazamızdan teslim almaya hazırdır. {BrandName}', NULL, 4),
    (N'ikas', N'PARTIALLY_FULFILLED',     N'Kısmen Kargoya Verildi',     N'Siparişin bir kısmı kargoya verildiğinde. Metinde takip numarası varsa SMS, takip numarası siteye girilince gider.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki bazı ürünler {CargoCompany} ile kargoya verilmiştir. Takip no: {TrackingNumber} {TrackingUrl} {BrandName}', NULL, 5),
    (N'ikas', N'FULFILLED',               N'Kargoya Verildi',            N'Sipariş kargoya verildiğinde. Metinde takip numarası varsa SMS, takip numarası siteye girilince gider.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz {CargoCompany} ile kargoya verilmiştir. Takip no: {TrackingNumber} {TrackingUrl} {BrandName}', NULL, 6),
    (N'ikas', N'PARTIALLY_DELIVERED',     N'Kısmen Teslim Edildi',       N'Siparişin bir kısmı teslim edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki bazı ürünler teslim edilmiştir. {BrandName}', NULL, 7),
    (N'ikas', N'DELIVERED',               N'Teslim Edildi',              N'Sipariş teslim edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz teslim edilmiştir. Bizi tercih ettiğiniz için teşekkür ederiz. {BrandName}', NULL, 8),
    (N'ikas', N'UNABLE_TO_DELIVER',       N'Teslim Edilemedi',           N'Kargo siparişi teslim edemediğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz teslim edilemedi. Bilgi için bizimle iletişime geçebilirsiniz. {BrandName}', NULL, 9),
    (N'ikas', N'CANCEL_REQUESTED',        N'İptal Talebi',               N'Müşteri iptal talebi oluşturduğunda.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz için iptal talebiniz alınmıştır. {BrandName}', NULL, 10),
    (N'ikas', N'CANCEL_REJECTED',         N'İptal Talebi Reddedildi',    N'İptal talebi kabul edilmediğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz için iptal talebiniz onaylanmamıştır. Bilgi için bizimle iletişime geçebilirsiniz. {BrandName}', NULL, 11),
    (N'ikas', N'PARTIALLY_CANCELLED',     N'Kısmen İptal Edildi',        N'Siparişin bir kısmı iptal edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki bazı ürünler iptal edilmiştir. {BrandName}', NULL, 12),
    (N'ikas', N'CANCELLED',               N'İptal Edildi',               N'Sipariş iptal edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz iptal edilmiştir. {BrandName}', NULL, 13),
    (N'ikas', N'REFUND_REQUESTED',        N'İade Talebi Alındı',         N'Müşteri iade talebi oluşturduğunda.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz için iade talebiniz alınmıştır. {BrandName}', NULL, 14),
    (N'ikas', N'REFUND_REQUEST_ACCEPTED', N'İade Talebi Onaylandı',      N'İade talebi kabul edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz için iade talebiniz onaylanmıştır. {BrandName}', NULL, 15),
    (N'ikas', N'REFUND_REJECTED',         N'İade Talebi Reddedildi',     N'İade talebi kabul edilmediğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz için iade talebiniz onaylanmamıştır. Bilgi için bizimle iletişime geçebilirsiniz. {BrandName}', NULL, 16),
    (N'ikas', N'PARTIALLY_REFUNDED',      N'Kısmi İade Yapıldı',         N'Siparişin bir kısmının iadesi yapıldığında.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki bazı ürünlerin iadesi yapılmıştır. {BrandName}', NULL, 17),
    (N'ikas', N'REFUNDED',                N'İade Edildi',                N'Siparişin iadesi yapıldığında.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizin iadesi yapılmıştır. {BrandName}', NULL, 18)
) AS v (ProviderCode, StatusCode, StatusName, Description, DefaultTemplate, MaxOrderAgeHours, SortOrder)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.OrderSmsProviderStatuses s
    WHERE s.ProviderCode = v.ProviderCode AND s.StatusCode = v.StatusCode);
GO

INSERT INTO dbo.OrderSmsProviderChannels (ProviderCode, ChannelKey, ChannelName, IsMarketplace, IsSmsEnabledByDefault, SortOrder)
SELECT v.ProviderCode, v.ChannelKey, v.ChannelName, v.IsMarketplace, v.IsSmsEnabledByDefault, v.SortOrder
FROM (VALUES
    /* Mağazanın kendi kanalları (kanal türüne göre sabit ad) */
    (N'ikas', N'websitesi',             N'Web Sitesi',                 0, 1, 1),
    (N'ikas', N'b2bsitesi',             N'B2B Sitesi',                 0, 1, 2),
    (N'ikas', N'ikaspaneliellesiparis', N'ikas Paneli (elle sipariş)', 0, 1, 3),
    (N'ikas', N'magazasatisipos',       N'Mağaza Satışı (POS)',        0, 0, 4),
    (N'ikas', N'unspecified',           N'Kaynağı Belirtilmemiş',      0, 0, 7),
    /* Pazaryerleri */
    (N'ikas', N'trendyol',              N'Trendyol',                   1, 0, 20),
    (N'ikas', N'hepsiburada',           N'Hepsiburada',                1, 0, 21),
    (N'ikas', N'n11',                   N'N11',                        1, 0, 22),
    (N'ikas', N'amazon',                N'Amazon',                     1, 0, 23),
    (N'ikas', N'ciceksepeti',           N'Çiçeksepeti',                1, 0, 24),
    (N'ikas', N'pazarama',              N'Pazarama',                   1, 0, 25),
    (N'ikas', N'pttavm',                N'PttAVM',                     1, 0, 26),
    (N'ikas', N'idefix',                N'idefix',                     1, 0, 27),
    (N'ikas', N'boyner',                N'Boyner',                     1, 0, 28),
    (N'ikas', N'beymen',                N'Beymen',                     1, 0, 29)
) AS v (ProviderCode, ChannelKey, ChannelName, IsMarketplace, IsSmsEnabledByDefault, SortOrder)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.OrderSmsProviderChannels c
    WHERE c.ProviderCode = v.ProviderCode AND c.ChannelKey = v.ChannelKey);
GO
