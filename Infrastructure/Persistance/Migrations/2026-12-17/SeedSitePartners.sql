/*
    Ana sayfanın girişindeki ilk iş ortakları (dbo.SiteReferences, Kind = partner). Logolar panelin kendi dosyalarıdır
    (hub.raftakip.com/assets/images/logos); Nebim'in logosu beyazdır, koyu zeminde gösterilir. Yazılar kullanıcının
    verdiği ortaklıklardır (2026-12-17): Meta "Meta Business Partner", diğerleri "Çözüm Ortağı".

    Önce AddSiteReferencePartners.sql, sonra yeni API yayını; bu script API'den SONRA çalıştırılır (eski API iş ortağını
    referans sanıp Referanslar şeridinde gösterir). Yalnız hiç iş ortağı yokken yazar: panelden silinen ortak script yeniden
    çalışınca geri gelmez.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SiteReferences WHERE Kind = N'partner')
BEGIN
    INSERT INTO dbo.SiteReferences (Kind, OrderIndex, Name, PartnerTitle, PartnerTitleEn, SiteUrl, LogoUrl, IsLogoLight)
    VALUES
        (N'partner', 1, N'Ticimax', N'Çözüm Ortağı', N'Solution Partner', NULL, N'https://hub.raftakip.com/assets/images/logos/ticimax_logo.svg', 0),
        (N'partner', 2, N'Meta', N'Meta Business Partner', N'Meta Business Partner', NULL, N'https://hub.raftakip.com/assets/images/logos/meta.svg', 0),
        (N'partner', 3, N'ikas', N'Çözüm Ortağı', N'Solution Partner', NULL, N'https://hub.raftakip.com/assets/images/logos/ikas_logo.svg', 0),
        (N'partner', 4, N'Nebim', N'Çözüm Ortağı', N'Solution Partner', NULL, N'https://hub.raftakip.com/assets/images/logos/nebim-logo.svg', 1),
        (N'partner', 5, N'Shopify', N'Çözüm Ortağı', N'Solution Partner', NULL, N'https://hub.raftakip.com/assets/images/logos/shopify.svg', 0),
        (N'partner', 6, N'Trendyol', N'Çözüm Ortağı', N'Solution Partner', NULL, N'https://hub.raftakip.com/assets/images/logos/trendyol.png', 0);
END;
GO

SELECT OrderIndex, Name, PartnerTitle, IsActive FROM dbo.SiteReferences WHERE Kind = N'partner' ORDER BY OrderIndex;
GO
