/*
    WMS raporlama görünümleri — Nebim'in AllOrders / AllCurrAcc desenine karşılıktır.

    Nebim'de AllOrders satır bazlıdır: trOrderLine + trOrderHeader + trOrderLineCurrency (Doc/Loc/Com).
    Buradaki WmsAllOrders da aynı şekilde satır bazlıdır; ek olarak WMS'te kodla tutulan alanların
    açıklamaları (cari adı, ürün/renk/beden açıklaması, durum, mağaza/depo) da getirilir, böylece
    ekran ve rapor tarafı ayrıca join yazmak zorunda kalmaz.

    Açıklamalar TR dilinden okunur (WmsDefaults.LangCode). Başka dil gerekirse LangCode filtreleri
    değiştirilir ya da görünüm dil başına çoğaltılır.

    Görünümler:
      dbo.WmsAllOrders        — sipariş satırı bazında tüm sipariş verisi (Nebim AllOrders karşılığı)
      dbo.WmsAllOrderHeaders  — sipariş başına tek satır: başlık + adresler + kargo + ödeme + satır özeti
      dbo.WmsAllCurrAcc       — cari kartı + varsayılan adres/iletişim + sipariş istatistikleri

    Kurulum: CreateWmsDatabase.sql sonrası çalıştırılır. Tekrar çalıştırılabilir (CREATE OR ALTER).

    ⚠ 2026-12-18'den beri görünümler ana veritabanında (BgzHub) değil, firma veritabanlarında ve şablondadır
      (BgzFirma_Sablon, öneksiz tablo adlarıyla). Script ana veritabanında hiçbir şey yapmadan durur.
*/
USE BgzHub;
GO

IF DB_NAME() = N'BgzHub' OR OBJECT_ID(N'dbo.CompanyDatabases', N'U') IS NOT NULL
BEGIN
    RAISERROR(N'İptal edildi: WMS görünümleri ana veritabanına basılmaz (firma tabloları orada yok).', 16, 1);
    SET NOEXEC ON;
END
GO

/* ═══════════════════════════════════════════════════════════════════════
   SİPARİŞ SATIRLARI (Nebim AllOrders karşılığı)
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW dbo.WmsAllOrders
AS
SELECT
    -- ── Sipariş başlığı ──
      oh.OrderHeaderId
    , oh.CompanyId
    , oh.OrderNumber
    , oh.DocumentNumber
    , oh.OrderDate
    , oh.OrderTime
    , oh.OrderTypeCode
    , OrderTypeDescription = otd.OrderTypeDescription
    , oh.ProcessCode
    , ProcessDescription = prd.ProcessDescription
    , oh.StatusCode
    , StatusDescription = osd.StatusDescription
    , oh.StatusDate
    , oh.IsCancelOrder
    , oh.Description
    , oh.InternalDescription

    -- ── Cari ──
    , oh.CurrAccTypeCode
    , oh.CurrAccCode
    , CurrAccName = cud.CurrAccDescription
    , cu.TaxNumber
    , cu.TaxOfficeCode
    , cu.IdentityNum
    , cu.IsIndividualAcc
    , oh.IsCommercial

    -- ── Ofis / depo / mağaza ──
    , oh.OfficeCode
    , OfficeDescription = ofc.OfficeDescription
    , oh.WarehouseCode
    , WarehouseDescription = whs.WarehouseDescription
    , oh.StoreCode
    , StoreDescription = str.StoreDescription

    -- ── Sevkiyat / ödeme ──
    , oh.ShipmentMethodCode
    , oh.IsCashOnDelivery
    , PaymentMethodCode = pay.PaymentMethodCode
    , PaymentMethodDescription = pmd.PaymentMethodDescription
    , PaymentAmount = pay.Amount
    , PaymentCurrencyCode = pay.CurrencyCode
    , PaymentDate = pay.PaymentDate

    -- ── Kargo (güncel gönderi) ──
    , DeliveryCompanyCode = cgo.DeliveryCompanyCode
    , DeliveryCompanyDescription = dcd.DeliveryCompanyDescription
    , CargoTrackingNumber = cgo.CargoTrackingNumber
    , CargoTrackingLink = cgo.CargoTrackingLink
    , PackageCount = cgo.PackageCount
    , ShippedDate = cgo.ShippedDate
    , DeliveredDate = cgo.DeliveredDate
    , EstimatedDeliveryEndDate = cgo.EstimatedDeliveryEndDate

    -- ── Kaynak (pazaryeri / website) ──
    , oh.ExtensionCode
    , oh.CompanyExtensionId
    , oh.SourceOrderKey
    , oh.ExternalOrderId
    , oh.ExternalPackageId
    , oh.SalesChannel
    , oh.SyncSource
    , oh.SourceLastModifiedDate
    , oh.LastSyncedDate
    , oh.AgreedDeliveryDate
    , oh.IsSalesViaInternet
    , oh.IsGiftBoxRequested
    , oh.GiftMessage
    , OrderCreatedDate = oh.CreatedDate
    , OrderUpdatedDate = oh.UpdatedDate

    -- ── Satır ──
    , ol.OrderLineId
    , ol.SortOrder
    , ol.ExternalLineId
    , ol.ItemCode
    , ItemDescription = itd.ItemDescription
    , ol.ColorCode
    , ColorDescription = cld.ColorDescription
    , ol.ItemDim1Code
    , ItemDim1Description = dmd.ItemDim1Description
    , ImageUrl = ivr.ImageUrl
    , ol.UsedBarcode
    , ol.StockCode
    , ol.ExternalProductId
    , ol.LineDescription
    , ol.Quantity
    , ol.CancelQuantity
    , ol.PickedQuantity
    , ol.ReturnedQuantity
    , RemainingQuantity = ol.Quantity - ol.CancelQuantity - ol.PickedQuantity
    , ol.CancelDate
    , ol.CancelReason
    , LineStatusCode = ol.StatusCode
    , LineStatusDescription = lsd.StatusDescription
    , ol.VatRate
    , ol.CommissionRate
    , UnitPrice = ol.Price
    , ol.PriceCurrencyCode
    , ol.PriceExchangeRate

    -- ── Belge dövizi tutarları (Nebim Doc_ öneki) ──
    , Doc_CurrencyCode = ol.Doc_CurrencyCode
    , Doc_ExchangeRate = ISNULL(cdo.ExchangeRate, 0)
    , Doc_PriceVI = ISNULL(cdo.PriceVI, 0)
    , Doc_AmountVI = ISNULL(cdo.AmountVI, 0)
    , Doc_Price = ISNULL(cdo.Price, 0)
    , Doc_Amount = ISNULL(cdo.Amount, 0)
    , Doc_LDiscount = ISNULL(cdo.LDiscount, 0)
    , Doc_LDiscountVI = ISNULL(cdo.LDiscountVI, 0)
    , Doc_TDiscount = ISNULL(cdo.TDiscount, 0)
    , Doc_TDiscountVI = ISNULL(cdo.TDiscountVI, 0)
    , Doc_TaxBase = ISNULL(cdo.TaxBase, 0)
    , Doc_Pct = ISNULL(cdo.Pct, 0)
    , Doc_Vat = ISNULL(cdo.Vat, 0)
    , Doc_VatDeduction = ISNULL(cdo.VatDeduction, 0)
    , Doc_NetAmount = ISNULL(cdo.NetAmount, 0)

    -- ── Yerel para birimi tutarları (Nebim Loc_ öneki) ──
    , Loc_CurrencyCode = oh.LocalCurrencyCode
    , Loc_ExchangeRate = ISNULL(clo.ExchangeRate, 0)
    , Loc_PriceVI = ISNULL(clo.PriceVI, 0)
    , Loc_AmountVI = ISNULL(clo.AmountVI, 0)
    , Loc_Price = ISNULL(clo.Price, 0)
    , Loc_Amount = ISNULL(clo.Amount, 0)
    , Loc_LDiscount = ISNULL(clo.LDiscount, 0)
    , Loc_LDiscountVI = ISNULL(clo.LDiscountVI, 0)
    , Loc_TDiscount = ISNULL(clo.TDiscount, 0)
    , Loc_TDiscountVI = ISNULL(clo.TDiscountVI, 0)
    , Loc_TaxBase = ISNULL(clo.TaxBase, 0)
    , Loc_Pct = ISNULL(clo.Pct, 0)
    , Loc_Vat = ISNULL(clo.Vat, 0)
    , Loc_VatDeduction = ISNULL(clo.VatDeduction, 0)
    , Loc_NetAmount = ISNULL(clo.NetAmount, 0)
FROM dbo.WmsOrderLines ol
    INNER JOIN dbo.WmsOrders oh ON oh.OrderHeaderId = ol.OrderHeaderId
    LEFT JOIN dbo.WmsOrderLineCurrencies cdo ON cdo.OrderLineId = ol.OrderLineId AND cdo.CurrencyCode = ol.Doc_CurrencyCode
    LEFT JOIN dbo.WmsOrderLineCurrencies clo ON clo.OrderLineId = ol.OrderLineId AND clo.CurrencyCode = oh.LocalCurrencyCode
    LEFT JOIN dbo.WmsCurrAcc cu ON cu.CompanyId = oh.CompanyId AND cu.CurrAccTypeCode = oh.CurrAccTypeCode AND cu.CurrAccCode = oh.CurrAccCode
    LEFT JOIN dbo.WmsCurrAccDesc cud ON cud.CompanyId = oh.CompanyId AND cud.CurrAccTypeCode = oh.CurrAccTypeCode AND cud.CurrAccCode = oh.CurrAccCode AND cud.LangCode = N'TR'
    LEFT JOIN dbo.WmsOfficeDesc ofc ON ofc.CompanyId = oh.CompanyId AND ofc.OfficeCode = oh.OfficeCode AND ofc.LangCode = N'TR'
    LEFT JOIN dbo.WmsWarehouseDesc whs ON whs.CompanyId = oh.CompanyId AND whs.WarehouseCode = oh.WarehouseCode AND whs.LangCode = N'TR'
    LEFT JOIN dbo.WmsStores str ON str.CompanyId = oh.CompanyId AND str.StoreCode = oh.StoreCode
    LEFT JOIN dbo.WmsOrderTypeDesc otd ON otd.OrderTypeCode = oh.OrderTypeCode AND otd.LangCode = N'TR'
    LEFT JOIN dbo.WmsProcessDesc prd ON prd.ProcessCode = oh.ProcessCode AND prd.LangCode = N'TR'
    LEFT JOIN dbo.WmsOrderStatusDesc osd ON osd.StatusCode = oh.StatusCode AND osd.LangCode = N'TR'
    LEFT JOIN dbo.WmsOrderStatusDesc lsd ON lsd.StatusCode = ol.StatusCode AND lsd.LangCode = N'TR'
    LEFT JOIN dbo.WmsItemDescriptions itd ON itd.CompanyId = ol.CompanyId AND itd.ItemCode = ol.ItemCode AND itd.LangCode = N'TR'
    LEFT JOIN dbo.WmsColorDesc cld ON cld.CompanyId = ol.CompanyId AND cld.ColorCode = ol.ColorCode AND cld.LangCode = N'TR'
    LEFT JOIN dbo.WmsItemDim1Desc dmd ON dmd.CompanyId = ol.CompanyId AND dmd.ItemDim1Code = ol.ItemDim1Code AND dmd.LangCode = N'TR'
    -- Satırı kapsayan en özel görsel: boş renk/beden "tümü" demektir, renk → beden → partisiz sırasıyla seçilir.
    OUTER APPLY (
        SELECT TOP 1 m.ImageUrl
        FROM dbo.WmsItemImages m
        WHERE m.CompanyId = ol.CompanyId
          AND m.ItemCode = ol.ItemCode
          AND m.IsActive = 1
          AND (m.ColorCode = ol.ColorCode OR m.ColorCode IS NULL)
          AND (m.ItemDim1Code = ol.ItemDim1Code OR m.ItemDim1Code IS NULL)
        ORDER BY CASE WHEN m.ColorCode IS NULL THEN 1 ELSE 0 END,
                 CASE WHEN m.ItemDim1Code IS NULL THEN 1 ELSE 0 END,
                 CASE WHEN m.BatchCode IS NULL THEN 0 ELSE 1 END,
                 m.IsDefault DESC, m.SortOrder
    ) ivr
    -- Kargo ve ödeme başlık bazındadır; satır çoğaltmamak için tek kayıt alınır.
    OUTER APPLY (
        SELECT TOP 1 c.DeliveryCompanyCode, c.CargoTrackingNumber, c.CargoTrackingLink, c.PackageCount,
               c.ShippedDate, c.DeliveredDate, c.EstimatedDeliveryEndDate
        FROM dbo.WmsOrderCargos c
        WHERE c.OrderHeaderId = oh.OrderHeaderId
        ORDER BY c.IsCurrent DESC, c.UpdatedDate DESC
    ) cgo
    OUTER APPLY (
        SELECT TOP 1 p.PaymentMethodCode, p.Amount, p.CurrencyCode, p.PaymentDate
        FROM dbo.WmsOrderPayments p
        WHERE p.OrderHeaderId = oh.OrderHeaderId
        ORDER BY p.SortOrder
    ) pay
    LEFT JOIN dbo.WmsDeliveryCompanyDesc dcd ON dcd.CompanyId = oh.CompanyId AND dcd.DeliveryCompanyCode = cgo.DeliveryCompanyCode AND dcd.LangCode = N'TR'
    LEFT JOIN dbo.WmsPaymentMethodDesc pmd ON pmd.PaymentMethodCode = pay.PaymentMethodCode AND pmd.LangCode = N'TR';
GO

/* ═══════════════════════════════════════════════════════════════════════
   SİPARİŞ BAŞLIKLARI (sipariş başına tek satır; liste ekranları için)
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW dbo.WmsAllOrderHeaders
AS
SELECT
      oh.OrderHeaderId
    , oh.CompanyId
    , oh.OrderNumber
    , oh.DocumentNumber
    , oh.OrderDate
    , oh.OrderTime
    , oh.OrderTypeCode
    , OrderTypeDescription = otd.OrderTypeDescription
    , oh.ProcessCode
    , ProcessDescription = prd.ProcessDescription
    , oh.StatusCode
    , StatusDescription = osd.StatusDescription
    , oh.StatusDate
    , oh.IsCancelOrder
    , oh.Description

    -- ── Cari ──
    , oh.CurrAccTypeCode
    , oh.CurrAccCode
    , CurrAccName = cud.CurrAccDescription
    , CurrAccEmail = eml.CommAddress
    , CurrAccPhone = mbl.CommAddress
    , cu.TaxNumber
    , cu.TaxOfficeCode
    , cu.IdentityNum
    , oh.IsCommercial

    -- ── Teslimat adresi ──
    , ShippingRecipient = LTRIM(RTRIM(ISNULL(shp.FirstName, N'') + N' ' + ISNULL(shp.LastName, N'')))
    , ShippingPhone = shp.Phone
    , ShippingAddress = shp.Address
    , ShippingCityCode = shp.CityCode
    , ShippingDistrictCode = shp.DistrictCode
    , ShippingCountryCode = shp.CountryCode
    , ShippingZipCode = shp.ZipCode

    -- ── Fatura adresi ──
    , BillingRecipient = LTRIM(RTRIM(ISNULL(bil.FirstName, N'') + N' ' + ISNULL(bil.LastName, N'')))
    , BillingCompanyName = bil.CompanyName
    , BillingAddress = bil.Address
    , BillingTaxNumber = bil.TaxNumber
    , BillingTaxOfficeCode = bil.TaxOfficeCode

    -- ── Ofis / depo / mağaza ──
    , oh.OfficeCode
    , OfficeDescription = ofc.OfficeDescription
    , oh.WarehouseCode
    , WarehouseDescription = whs.WarehouseDescription
    , oh.StoreCode
    , StoreDescription = str.StoreDescription

    -- ── Kargo ve ödeme ──
    , DeliveryCompanyCode = cgo.DeliveryCompanyCode
    , DeliveryCompanyDescription = dcd.DeliveryCompanyDescription
    , CargoTrackingNumber = cgo.CargoTrackingNumber
    , CargoTrackingLink = cgo.CargoTrackingLink
    , ShippedDate = cgo.ShippedDate
    , DeliveredDate = cgo.DeliveredDate
    , PaymentMethodCode = pay.PaymentMethodCode
    , PaymentMethodDescription = pmd.PaymentMethodDescription
    , PaymentAmount = pay.Amount
    , oh.IsCashOnDelivery
    , oh.ShipmentMethodCode

    -- ── Satır özeti (tutarlar belge dövizindedir) ──
    , LineCount = sum.LineCount
    , TotalQuantity = sum.TotalQuantity
    , TotalCancelQuantity = sum.TotalCancelQuantity
    , TotalGrossAmount = sum.TotalGrossAmount
    , TotalDiscount = sum.TotalDiscount
    , TotalTaxBase = sum.TotalTaxBase
    , TotalVat = sum.TotalVat
    , TotalNetAmount = sum.TotalNetAmount
    , oh.Doc_CurrencyCode
    , oh.LocalCurrencyCode
    , oh.ExchangeRate

    -- ── Kaynak ──
    , oh.ExtensionCode
    , oh.CompanyExtensionId
    , oh.SourceOrderKey
    , oh.ExternalOrderId
    , oh.ExternalPackageId
    , oh.SalesChannel
    , oh.SyncSource
    , oh.SourceLastModifiedDate
    , oh.LastSyncedDate
    , OrderCreatedDate = oh.CreatedDate
    , OrderUpdatedDate = oh.UpdatedDate
FROM dbo.WmsOrders oh
    LEFT JOIN dbo.WmsCurrAcc cu ON cu.CompanyId = oh.CompanyId AND cu.CurrAccTypeCode = oh.CurrAccTypeCode AND cu.CurrAccCode = oh.CurrAccCode
    LEFT JOIN dbo.WmsCurrAccDesc cud ON cud.CompanyId = oh.CompanyId AND cud.CurrAccTypeCode = oh.CurrAccTypeCode AND cud.CurrAccCode = oh.CurrAccCode AND cud.LangCode = N'TR'
    LEFT JOIN dbo.WmsOrderPostalAddresses shp ON shp.OrderHeaderId = oh.OrderHeaderId AND shp.AddressTypeCode = 1
    LEFT JOIN dbo.WmsOrderPostalAddresses bil ON bil.OrderHeaderId = oh.OrderHeaderId AND bil.AddressTypeCode = 2
    LEFT JOIN dbo.WmsOfficeDesc ofc ON ofc.CompanyId = oh.CompanyId AND ofc.OfficeCode = oh.OfficeCode AND ofc.LangCode = N'TR'
    LEFT JOIN dbo.WmsWarehouseDesc whs ON whs.CompanyId = oh.CompanyId AND whs.WarehouseCode = oh.WarehouseCode AND whs.LangCode = N'TR'
    LEFT JOIN dbo.WmsStores str ON str.CompanyId = oh.CompanyId AND str.StoreCode = oh.StoreCode
    LEFT JOIN dbo.WmsOrderTypeDesc otd ON otd.OrderTypeCode = oh.OrderTypeCode AND otd.LangCode = N'TR'
    LEFT JOIN dbo.WmsProcessDesc prd ON prd.ProcessCode = oh.ProcessCode AND prd.LangCode = N'TR'
    LEFT JOIN dbo.WmsOrderStatusDesc osd ON osd.StatusCode = oh.StatusCode AND osd.LangCode = N'TR'
    -- Carinin varsayılan e-posta / cep telefonu
    OUTER APPLY (
        SELECT TOP 1 cc.CommAddress
        FROM dbo.WmsCurrAccCommunications cc
        WHERE cc.CompanyId = oh.CompanyId AND cc.CurrAccTypeCode = oh.CurrAccTypeCode
          AND cc.CurrAccCode = oh.CurrAccCode AND cc.CommunicationTypeCode = 1
        ORDER BY cc.UpdatedDate DESC
    ) eml
    OUTER APPLY (
        SELECT TOP 1 cc.CommAddress
        FROM dbo.WmsCurrAccCommunications cc
        WHERE cc.CompanyId = oh.CompanyId AND cc.CurrAccTypeCode = oh.CurrAccTypeCode
          AND cc.CurrAccCode = oh.CurrAccCode AND cc.CommunicationTypeCode = 2
        ORDER BY cc.UpdatedDate DESC
    ) mbl
    OUTER APPLY (
        SELECT TOP 1 c.DeliveryCompanyCode, c.CargoTrackingNumber, c.CargoTrackingLink, c.ShippedDate, c.DeliveredDate
        FROM dbo.WmsOrderCargos c
        WHERE c.OrderHeaderId = oh.OrderHeaderId
        ORDER BY c.IsCurrent DESC, c.UpdatedDate DESC
    ) cgo
    OUTER APPLY (
        SELECT TOP 1 p.PaymentMethodCode, p.Amount
        FROM dbo.WmsOrderPayments p
        WHERE p.OrderHeaderId = oh.OrderHeaderId
        ORDER BY p.SortOrder
    ) pay
    OUTER APPLY (
        SELECT LineCount = COUNT(*),
               TotalQuantity = ISNULL(SUM(ol.Quantity), 0),
               TotalCancelQuantity = ISNULL(SUM(ol.CancelQuantity), 0),
               TotalGrossAmount = ISNULL(SUM(lc.AmountVI), 0),
               TotalDiscount = ISNULL(SUM(lc.LDiscountVI + lc.TDiscountVI), 0),
               TotalTaxBase = ISNULL(SUM(lc.TaxBase), 0),
               TotalVat = ISNULL(SUM(lc.Vat), 0),
               TotalNetAmount = ISNULL(SUM(lc.NetAmount), 0)
        FROM dbo.WmsOrderLines ol
            LEFT JOIN dbo.WmsOrderLineCurrencies lc ON lc.OrderLineId = ol.OrderLineId AND lc.CurrencyCode = ol.Doc_CurrencyCode
        WHERE ol.OrderHeaderId = oh.OrderHeaderId
    ) sum
    LEFT JOIN dbo.WmsDeliveryCompanyDesc dcd ON dcd.CompanyId = oh.CompanyId AND dcd.DeliveryCompanyCode = cgo.DeliveryCompanyCode AND dcd.LangCode = N'TR'
    LEFT JOIN dbo.WmsPaymentMethodDesc pmd ON pmd.PaymentMethodCode = pay.PaymentMethodCode AND pmd.LangCode = N'TR';
GO

/* ═══════════════════════════════════════════════════════════════════════
   CARİ HESAPLAR (kart + varsayılanlar + sipariş istatistikleri)
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW dbo.WmsAllCurrAcc
AS
SELECT
      cu.Id AS CurrAccId
    , cu.CompanyId
    , cu.CurrAccTypeCode
    , CurrAccTypeDescription = ctd.CurrAccTypeDescription
    , cu.CurrAccCode
    , CurrAccName = cud.CurrAccDescription
    , cu.FirstName
    , cu.LastName
    , cu.IsIndividualAcc
    , cu.TaxNumber
    , cu.TaxOfficeCode
    , cu.IdentityNum
    , cu.IsSubjectToEInvoice
    , cu.OfficeCode
    , OfficeDescription = ofc.OfficeDescription
    , cu.CurrencyCode
    , cu.DataLanguageCode
    , cu.IsSendAdvertSMS
    , cu.IsSendAdvertMail
    , cu.IsActive

    -- ── Kaynak (pazaryeri / website) ──
    , cu.SourceProvider
    , cu.ExternalCurrAccId

    -- ── Varsayılan iletişim ──
    , Email = eml.CommAddress
    , Mobile = mbl.CommAddress

    -- ── Varsayılan teslimat adresi ──
    , ShippingRecipient = LTRIM(RTRIM(ISNULL(sha.RecipientFirstName, N'') + N' ' + ISNULL(sha.RecipientLastName, N'')))
    , ShippingPhone = sha.RecipientPhone
    , ShippingAddress = sha.Address
    , ShippingCityCode = sha.CityCode
    , ShippingDistrictCode = sha.DistrictCode
    , ShippingCountryCode = sha.CountryCode
    , ShippingZipCode = sha.ZipCode

    -- ── Varsayılan fatura adresi ──
    , BillingCompanyName = bia.RecipientCompanyName
    , BillingAddress = bia.Address
    , BillingTaxNumber = bia.TaxNumber
    , BillingTaxOfficeCode = bia.TaxOfficeCode

    -- ── Sipariş istatistikleri (iptal siparişler hariç) ──
    , OrderCount = ord.OrderCount
    , FirstOrderDate = ord.FirstOrderDate
    , LastOrderDate = ord.LastOrderDate
    , TotalNetAmount = ord.TotalNetAmount

    , CurrAccCreatedDate = cu.CreatedDate
    , CurrAccUpdatedDate = cu.UpdatedDate
FROM dbo.WmsCurrAcc cu
    LEFT JOIN dbo.WmsCurrAccDesc cud ON cud.CompanyId = cu.CompanyId AND cud.CurrAccTypeCode = cu.CurrAccTypeCode AND cud.CurrAccCode = cu.CurrAccCode AND cud.LangCode = N'TR'
    LEFT JOIN dbo.WmsCurrAccTypeDesc ctd ON ctd.CurrAccTypeCode = cu.CurrAccTypeCode AND ctd.LangCode = N'TR'
    LEFT JOIN dbo.WmsOfficeDesc ofc ON ofc.CompanyId = cu.CompanyId AND ofc.OfficeCode = cu.OfficeCode AND ofc.LangCode = N'TR'
    LEFT JOIN dbo.WmsCurrAccDefault cdf ON cdf.CompanyId = cu.CompanyId AND cdf.CurrAccTypeCode = cu.CurrAccTypeCode AND cdf.CurrAccCode = cu.CurrAccCode
    LEFT JOIN dbo.WmsCurrAccPostalAddresses sha ON sha.PostalAddressId = cdf.ShippingAddressId
    LEFT JOIN dbo.WmsCurrAccPostalAddresses bia ON bia.PostalAddressId = cdf.BillingAddressId
    LEFT JOIN dbo.WmsCurrAccCommunications eml ON eml.CommunicationId = cdf.CommunicationId
    LEFT JOIN dbo.WmsCurrAccCommunications mbl ON mbl.CommunicationId = cdf.PersonalMobileId
    OUTER APPLY (
        SELECT OrderCount = COUNT(*),
               FirstOrderDate = MIN(o.OrderDate),
               LastOrderDate = MAX(o.OrderDate),
               TotalNetAmount = ISNULL(SUM(t.NetAmount), 0)
        FROM dbo.WmsOrders o
            OUTER APPLY (
                SELECT NetAmount = SUM(lc.NetAmount)
                FROM dbo.WmsOrderLines ol
                    LEFT JOIN dbo.WmsOrderLineCurrencies lc ON lc.OrderLineId = ol.OrderLineId AND lc.CurrencyCode = ol.Doc_CurrencyCode
                WHERE ol.OrderHeaderId = o.OrderHeaderId
            ) t
        WHERE o.CompanyId = cu.CompanyId
          AND o.CurrAccTypeCode = cu.CurrAccTypeCode
          AND o.CurrAccCode = cu.CurrAccCode
          AND o.IsCancelOrder = 0
    ) ord;
GO

/* ═══════════════════════════════════════════════════════════════════════
   KALAN MİKTARLAR (Nebim AllProcessFlowLines, stOrder, stShipment karşılığı)

   Sipariş satırı başına zincirin her adımında kaç adet olduğu; siparişsiz irsaliye satırları ayrıca gelir. Miktar ayrı tabloda
   tutulmaz, belgelerden hesaplanır. İade belgeleri sayılmaz (iade irsaliyesi kalan miktarı açmaz).
   İrsaliyesiz akışta (e-ticaret, peşin satış: sipariş → toplama → fatura) siparişten doğrudan kesilen fatura irsaliye yerine
   geçer: o satır sevk edilmiş de sayılır.
   ═══════════════════════════════════════════════════════════════════════ */
CREATE OR ALTER VIEW dbo.WmsAllProcessFlowLines
AS
SELECT
      ol.CompanyId
    , SourceCode = CAST(N'Order' AS NVARCHAR(10))
    , oh.ProcessCode
    , oh.OrderHeaderId
    , oh.OrderNumber
    , ol.OrderLineId
    , ShipmentHeaderId = CAST(NULL AS UNIQUEIDENTIFIER)
    , ShipmentNumber = CAST(NULL AS NVARCHAR(30))
    , ShipmentLineId = CAST(NULL AS UNIQUEIDENTIFIER)
    , oh.OfficeCode
    , oh.WarehouseCode
    , CurrAccTypeCode = oh.CurrAccTypeCode
    , CurrAccCode = oh.CurrAccCode
    , ol.ItemCode
    , ol.ColorCode
    , ol.ItemDim1Code
    , OrderQuantity = q.OrderQuantity
    , ReservedQuantity = q.ReservedQuantity
    , PickedQuantity = q.PickedQuantity
    , ShippedQuantity = q.ShippedQuantity
    , InvoicedQuantity = q.InvoicedQuantity
      -- Toplanmadan sevk / fatura edilen satır artık toplanmaz.
    , RemainingPickingQuantity = IIF(q.OrderQuantity > IIF(q.PickedQuantity > q.ShippedQuantity, q.PickedQuantity, q.ShippedQuantity),
                                     q.OrderQuantity - IIF(q.PickedQuantity > q.ShippedQuantity, q.PickedQuantity, q.ShippedQuantity), 0)
    , RemainingShipmentQuantity = IIF(q.OrderQuantity > q.ShippedQuantity, q.OrderQuantity - q.ShippedQuantity, 0)
    , RemainingInvoiceQuantity = IIF(q.OrderQuantity > q.InvoicedQuantity, q.OrderQuantity - q.InvoicedQuantity, 0)
    , ShippedNotInvoicedQuantity = IIF(q.ShippedQuantity > q.InvoicedQuantity, q.ShippedQuantity - q.InvoicedQuantity, 0)
FROM dbo.WmsOrderLines ol
INNER JOIN dbo.WmsOrders oh ON oh.OrderHeaderId = ol.OrderHeaderId
CROSS APPLY
(
    SELECT
          OrderQuantity = ol.Quantity - ol.CancelQuantity
        , ReservedQuantity = ISNULL((SELECT SUM(rl.Quantity - rl.CancelQuantity) FROM dbo.WmsReserveLines rl WHERE rl.OrderLineId = ol.OrderLineId), 0)
        , PickedQuantity = ISNULL((SELECT SUM(pl.PickedQuantity)
                                   FROM dbo.WmsPickingLines pl
                                   INNER JOIN dbo.WmsPickings pk ON pk.Id = pl.PickingId
                                   WHERE pl.OrderLineId = ol.OrderLineId AND pk.Status <> 9), 0)
        , ShippedQuantity = ISNULL((SELECT SUM(sl.Quantity)
                                    FROM dbo.WmsShipmentLines sl
                                    INNER JOIN dbo.WmsShipments sh ON sh.ShipmentHeaderId = sl.ShipmentHeaderId
                                    WHERE sl.OrderLineId = ol.OrderLineId AND sh.IsReturn = 0), 0)
                          + ISNULL((SELECT SUM(il.Quantity)
                                    FROM dbo.WmsInvoiceLines il
                                    INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                    WHERE il.OrderLineId = ol.OrderLineId AND il.ShipmentLineId IS NULL AND ih.IsReturn = 0), 0)
          -- Fatura satırı siparişe doğrudan ya da irsaliye satırı üzerinden bağlıdır; ikisi birden doluysa bir kez sayılır.
        , InvoicedQuantity = ISNULL((SELECT SUM(il.Quantity)
                                     FROM dbo.WmsInvoiceLines il
                                     INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                     WHERE il.OrderLineId = ol.OrderLineId AND ih.IsReturn = 0), 0)
                           + ISNULL((SELECT SUM(il.Quantity)
                                     FROM dbo.WmsShipmentLines sl
                                     INNER JOIN dbo.WmsInvoiceLines il ON il.ShipmentLineId = sl.ShipmentLineId AND il.OrderLineId IS NULL
                                     INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                     WHERE sl.OrderLineId = ol.OrderLineId AND ih.IsReturn = 0), 0)
) q

UNION ALL

SELECT
      sl.CompanyId
    , SourceCode = CAST(N'Shipment' AS NVARCHAR(10))
    , sh.ProcessCode
    , OrderHeaderId = CAST(NULL AS UNIQUEIDENTIFIER)
    , OrderNumber = CAST(NULL AS NVARCHAR(30))
    , OrderLineId = CAST(NULL AS UNIQUEIDENTIFIER)
    , sh.ShipmentHeaderId
    , sh.ShipmentNumber
    , sl.ShipmentLineId
    , sh.OfficeCode
    , sh.WarehouseCode
    , sh.CurrAccTypeCode
    , sh.CurrAccCode
    , sl.ItemCode
    , sl.ColorCode
    , sl.ItemDim1Code
    , OrderQuantity = 0
    , ReservedQuantity = 0
    , PickedQuantity = 0
    , ShippedQuantity = sl.Quantity
    , InvoicedQuantity = i.InvoicedQuantity
    , RemainingPickingQuantity = 0
    , RemainingShipmentQuantity = 0
    , RemainingInvoiceQuantity = IIF(sl.Quantity > i.InvoicedQuantity, sl.Quantity - i.InvoicedQuantity, 0)
    , ShippedNotInvoicedQuantity = IIF(sl.Quantity > i.InvoicedQuantity, sl.Quantity - i.InvoicedQuantity, 0)
FROM dbo.WmsShipmentLines sl
INNER JOIN dbo.WmsShipments sh ON sh.ShipmentHeaderId = sl.ShipmentHeaderId
CROSS APPLY
(
    SELECT InvoicedQuantity = ISNULL((SELECT SUM(il.Quantity)
                                      FROM dbo.WmsInvoiceLines il
                                      INNER JOIN dbo.WmsInvoices ih ON ih.InvoiceHeaderId = il.InvoiceHeaderId
                                      WHERE il.ShipmentLineId = sl.ShipmentLineId AND ih.IsReturn = 0), 0)
) i
WHERE sl.OrderLineId IS NULL AND sh.IsReturn = 0;
GO

SET NOEXEC OFF;
GO
