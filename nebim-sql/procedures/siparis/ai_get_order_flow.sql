-- Siparişin satır satır akışı: sipariş → irsaliye → fatura. Ne kadarı sevk / fatura edildi, ne kadarı bekliyor. Sayfalı.
-- @OrderNumber: Nebim sipariş no, site sipariş no (DocumentNumber) ya da pazaryeri sipariş no (Description).
-- Bağlantı: trShipmentLine.OrderLineID ve trInvoiceLine.OrderLineID → trOrderLine.OrderLineID
-- Çıkan ShippingNumbers: ai_get_shipment_lines; InvoiceNumbers: ai_get_invoice_lines; varyant: ai_get_variant_stock
--#tool get_order_flow
--#description Siparişin satır satır akışı: sipariş, irsaliye, fatura; kaç adedi sevk / fatura edildi, kaçı bekliyor. Site ve pazaryeri sipariş numarası da olur. Çıkan ürün anahtarıyla get_variant_stock, InvoiceNumbers ile get_invoice_lines.
--#param OrderNumber: Nebim, site ya da pazaryeri sipariş numarası
--#returns OrderNumber, OrderDate, CurrAccCode, CurrAccDescription, ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Barcode, OrderQty:number, CancelQty:number, ShippedQty:number, InvoicedQty:number, RemainingQty:number, LineStatus, ShippingNumbers, InvoiceNumbers
CREATE OR ALTER PROCEDURE [dbo].[ai_get_order_flow]
    @OrderNumber NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    DECLARE @Orders TABLE (OrderHeaderID UNIQUEIDENTIFIER NOT NULL PRIMARY KEY);

    INSERT INTO @Orders (OrderHeaderID)
    SELECT h.OrderHeaderID FROM trOrderHeader AS h WITH (NOLOCK) WHERE h.OrderNumber = @OrderNumber;

    -- Nebim numarası değilse site / pazaryeri sipariş numarasıdır
    IF @@ROWCOUNT = 0
        INSERT INTO @Orders (OrderHeaderID)
        SELECT h.OrderHeaderID
        FROM trOrderHeader AS h WITH (NOLOCK)
        WHERE @OrderNumber <> ''
              AND (h.DocumentNumber = @OrderNumber OR h.Description = @OrderNumber);

    WITH Lines
    AS (SELECT h.OrderNumber,
               h.OrderDate,
               h.CurrAccTypeCode,
               h.CurrAccCode,
               l.ItemTypeCode,
               l.ItemCode,
               l.ColorCode,
               l.ItemDim1Code,
               l.SortOrder,
               l.OrderLineID,
               OrderQty = l.Qty1,
               CancelQty = l.CancelQty1,
               NetQty = l.Qty1 - l.CancelQty1,
               l.IsClosed,
               ShippedQty = ISNULL(sh.Qty, 0),
               sh.ShippingNumbers,
               InvoicedQty = ISNULL(iv.Qty, 0),
               iv.InvoiceNumbers
        FROM @Orders AS o
            INNER JOIN trOrderHeader AS h WITH (NOLOCK)
                ON h.OrderHeaderID = o.OrderHeaderID
            INNER JOIN trOrderLine AS l WITH (NOLOCK)
                ON l.OrderHeaderID = h.OrderHeaderID
            OUTER APPLY
        (
            SELECT Qty = SUM(x.Qty),
                   ShippingNumbers = STRING_AGG(x.ShippingNumber, ', ')
            FROM
            (
                SELECT shh.ShippingNumber, Qty = SUM(sl.Qty1)
                FROM trShipmentLine AS sl WITH (NOLOCK)
                    INNER JOIN trShipmentHeader AS shh WITH (NOLOCK)
                        ON shh.ShipmentHeaderID = sl.ShipmentHeaderID
                WHERE sl.OrderLineID = l.OrderLineID
                GROUP BY shh.ShippingNumber
            ) AS x
        ) AS sh
            OUTER APPLY
        (
            SELECT Qty = SUM(x.Qty),
                   InvoiceNumbers = STRING_AGG(x.InvoiceNumber, ', ')
            FROM
            (
                SELECT ih.InvoiceNumber, Qty = SUM(il.Qty1)
                FROM trInvoiceLine AS il WITH (NOLOCK)
                    INNER JOIN trInvoiceHeader AS ih WITH (NOLOCK)
                        ON ih.InvoiceHeaderID = il.InvoiceHeaderID
                WHERE il.OrderLineID = l.OrderLineID
                GROUP BY ih.InvoiceNumber
            ) AS x
        ) AS iv)
    SELECT r.OrderNumber,
           r.OrderDate,
           r.CurrAccCode,
           d.CurrAccDescription,
           r.ItemCode,
           id.ItemDescription,
           r.ColorCode,
           cd.ColorDescription,
           r.ItemDim1Code,
           mb.Barcode,
           r.OrderQty,
           r.CancelQty,
           r.ShippedQty,
           r.InvoicedQty,
           RemainingQty = CASE
                              WHEN r.IsClosed = 1 OR r.NetQty <= q.DoneQty THEN 0
                              ELSE r.NetQty - q.DoneQty
                          END,
           LineStatus = CASE
                            WHEN r.NetQty <= 0 THEN N'İptal'
                            WHEN r.InvoicedQty >= r.NetQty THEN N'Faturalandı'
                            WHEN r.InvoicedQty > 0 THEN N'Kısmen faturalandı'
                            WHEN r.ShippedQty >= r.NetQty THEN N'İrsaliyesi kesildi, fatura bekliyor'
                            WHEN r.ShippedQty > 0 THEN N'Kısmen irsaliyesi kesildi'
                            WHEN r.IsClosed = 1 THEN N'Kapatıldı'
                            ELSE N'Bekliyor'
                        END,
           r.ShippingNumbers,
           r.InvoiceNumbers,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Lines AS r
        CROSS APPLY (SELECT DoneQty = CASE WHEN r.ShippedQty > r.InvoicedQty THEN r.ShippedQty ELSE r.InvoicedQty END) AS q
        LEFT JOIN cdItemDesc AS id WITH (NOLOCK)
            ON id.ItemTypeCode = r.ItemTypeCode
               AND id.ItemCode = r.ItemCode
               AND id.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = r.ColorCode
               AND cd.LangCode = 'TR'
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = r.CurrAccTypeCode
               AND d.CurrAccCode = r.CurrAccCode
               AND d.LangCode = 'TR'
        OUTER APPLY dbo.ai_fn_main_barcode(r.ItemTypeCode, r.ItemCode, r.ColorCode, r.ItemDim1Code) AS mb
    ORDER BY r.OrderDate DESC,
             r.OrderNumber,
             r.SortOrder,
             r.OrderLineID
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
