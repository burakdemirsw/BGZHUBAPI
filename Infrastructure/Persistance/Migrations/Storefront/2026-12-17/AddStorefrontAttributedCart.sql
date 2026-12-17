/*
    E-Ticaret AI Asistanı — sohbetten gelen satışın direkt / dolaylı katkıya ayrılması (Raporlar → Sohbetten gelen satış).

      dbo.StorefrontAttributedOrders.HasCartProduct   Siparişteki bir ürün, siparişten önce sohbetin sepetine eklenmişti: 1
                                                      direkt, 0 dolaylı katkı. Varsayılan 0.

    Kolon ilk eklendiğinde daha önce kesin bağlanmış siparişler (site, product) yeniden bakılmak üzere sıraya yazılır
    (dbo.StorefrontOrderChecks); arka plan işi (STOREFRONT_ORDER_MATCH) siparişi okuyup sepete bakar.

    İdempotenttir; sonraki çalıştırmalar sıraya bir şey yazmaz. API açılırken de çalışır (gömülü:
    StorefrontAttributedCart.Fields.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: 2026-12-17/AddStorefrontOrderChecks.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontAttributedOrders', N'HasCartProduct') IS NULL
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    ALTER TABLE dbo.StorefrontAttributedOrders
        ADD HasCartProduct BIT NOT NULL CONSTRAINT DF_StorefrontAttributedOrders_HasCartProduct DEFAULT 0;

    INSERT INTO dbo.StorefrontOrderChecks (CompanyId, CompanyExtensionId, OrderNumber, ExternalOrderId, NextCheckDate)
    SELECT a.CompanyId, w.CompanyExtensionId, a.OrderNumber, a.ExternalOrderId, SYSUTCDATETIME()
    FROM dbo.StorefrontAttributedOrders a
    JOIN dbo.StorefrontWidgets w ON w.Id = a.WidgetId
    WHERE a.MatchType IN ('site', 'product')
      AND NOT EXISTS (SELECT 1 FROM dbo.StorefrontOrderChecks c WHERE c.CompanyExtensionId = w.CompanyExtensionId AND c.OrderNumber = a.OrderNumber);

    COMMIT TRANSACTION;
END;
