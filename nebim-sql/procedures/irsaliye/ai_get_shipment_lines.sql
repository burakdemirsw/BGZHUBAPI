-- İrsaliyenin satırları: ürün, renk, beden, barkod, adet; bağlı sipariş ve fatura numaralarıyla. Sayfalı.
-- Çıkan varyant: ai_get_variant_stock; InvoiceNumbers: ai_get_invoice_lines; OrderNumber: ai_get_order_flow
--#tool get_shipment_lines
--#description İrsaliyenin satırları: ürün, renk, beden, barkod, adet; bağlı sipariş ve fatura numaralarıyla.
--#param ShippingNumber: İrsaliye numarası, örn. 1-BP-6-1355
--#returns ShippingNumber, ShippingDate, WarehouseCode, ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Barcode, Qty1:number, Price:number, PriceCurrencyCode, OrderNumber, InvoiceNumbers, InvoicedQty:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_shipment_lines]
    @ShippingNumber NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT h.ShippingNumber,
           h.ShippingDate,
           h.WarehouseCode,
           l.ItemCode,
           id.ItemDescription,
           l.ColorCode,
           cd.ColorDescription,
           l.ItemDim1Code,
           mb.Barcode,
           l.Qty1,
           l.Price,
           l.PriceCurrencyCode,
           oh.OrderNumber,
           inv.InvoiceNumbers,
           InvoicedQty = ISNULL(inv.InvoicedQty, 0),
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM trShipmentHeader AS h WITH (NOLOCK)
        INNER JOIN trShipmentLine AS l WITH (NOLOCK)
            ON l.ShipmentHeaderID = h.ShipmentHeaderID
        LEFT JOIN cdItemDesc AS id WITH (NOLOCK)
            ON id.ItemTypeCode = l.ItemTypeCode
               AND id.ItemCode = l.ItemCode
               AND id.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = l.ColorCode
               AND cd.LangCode = 'TR'
        LEFT JOIN trOrderLine AS ol WITH (NOLOCK)
            ON ol.OrderLineID = l.OrderLineID
        LEFT JOIN trOrderHeader AS oh WITH (NOLOCK)
            ON oh.OrderHeaderID = ol.OrderHeaderID
        OUTER APPLY dbo.ai_fn_main_barcode(l.ItemTypeCode, l.ItemCode, l.ColorCode, l.ItemDim1Code) AS mb
        OUTER APPLY
    (
        SELECT InvoicedQty = SUM(x.Qty),
               InvoiceNumbers = STRING_AGG(x.InvoiceNumber, ', ')
        FROM
        (
            SELECT ih.InvoiceNumber, Qty = SUM(il.Qty1)
            FROM trInvoiceLine AS il WITH (NOLOCK)
                INNER JOIN trInvoiceHeader AS ih WITH (NOLOCK) ON ih.InvoiceHeaderID = il.InvoiceHeaderID
            WHERE il.ShipmentLineID = l.ShipmentLineID
            GROUP BY ih.InvoiceNumber
        ) AS x
    ) AS inv
    WHERE h.ShippingNumber = @ShippingNumber
    ORDER BY l.ItemCode,
             l.ColorCode,
             l.ItemDim1Code,
             l.ShipmentLineID
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
