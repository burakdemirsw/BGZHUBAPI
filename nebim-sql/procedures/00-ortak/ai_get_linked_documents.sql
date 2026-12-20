-- Belge zinciri: verilen numaranın bağlı olduğu bütün siparişler, irsaliyeler, faturalar ve iadeler. Sayfalı.
-- @Number her türlü numara olabilir: Nebim sipariş / irsaliye / fatura no, e-fatura no, site ya da pazaryeri sipariş no.
-- Bağlantılar: satır kimlikleri (OrderLineID, ShipmentLineID) ve iadede aynı carinin aynı referansı (Description).
-- Çıkan DocumentNumber: ai_get_order_flow, ai_get_shipment_lines, ai_get_invoice_lines, ai_get_invoice_detail_by_invoice_number
--#tool get_linked_documents
--#description Verilen numaraya bağlı bütün belgeler: sipariş, irsaliye, fatura, iade. Numara Nebim, e-fatura, site ya da pazaryeri numarası olabilir; türü bilinmiyorsa da kullanılır.
--#param Number: Herhangi bir belge numarası
--#returns DocumentType, DocumentNumber, EInvoiceNumber, DocumentDate, DocumentTime, CurrAccCode, CurrAccDescription, WarehouseCode, SiteOrderNumber, Reference, LineCount:integer, Qty:number, NetAmount:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_linked_documents]
    @Number NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @Number = LTRIM(RTRIM(@Number));
    IF ISNULL(@Number, '') = ''
    BEGIN
        RAISERROR('Belge numarasi bos olamaz.', 16, 1);
        RETURN;
    END;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    DECLARE @Docs TABLE
    (
        Kind CHAR(1) NOT NULL, -- O: sipariş, S: irsaliye, I: fatura
        HeaderID UNIQUEIDENTIFIER NOT NULL,
        PRIMARY KEY (Kind, HeaderID)
    );

    -- 1) Numaranın kendisi
    INSERT INTO @Docs (Kind, HeaderID)
    SELECT 'O', h.OrderHeaderID
    FROM trOrderHeader AS h WITH (NOLOCK)
    WHERE h.OrderNumber = @Number OR h.DocumentNumber = @Number OR h.Description = @Number
    UNION
    SELECT 'S', h.ShipmentHeaderID
    FROM trShipmentHeader AS h WITH (NOLOCK)
    WHERE h.ShippingNumber = @Number
    UNION
    SELECT 'I', h.InvoiceHeaderID
    FROM trInvoiceHeader AS h WITH (NOLOCK)
    WHERE h.InvoiceNumber = @Number OR h.EInvoiceNumber = @Number OR h.Description = @Number;

    -- 2) Bağlı belgeler: yeni belge çıkmayana kadar, en fazla 4 tur (sipariş → irsaliye → fatura → iade)
    DECLARE @Round INT = 0, @Added INT = 1;
    WHILE @Added > 0 AND @Round < 4
    BEGIN
        INSERT INTO @Docs (Kind, HeaderID)
        SELECT n.Kind, n.HeaderID
        FROM
        (
            -- sipariş → irsaliye
            SELECT Kind = 'S', HeaderID = sl.ShipmentHeaderID
            FROM @Docs AS k
                INNER JOIN trOrderLine AS ol WITH (NOLOCK) ON ol.OrderHeaderID = k.HeaderID
                INNER JOIN trShipmentLine AS sl WITH (NOLOCK) ON sl.OrderLineID = ol.OrderLineID
            WHERE k.Kind = 'O'
            UNION
            -- sipariş → fatura
            SELECT 'I', il.InvoiceHeaderID
            FROM @Docs AS k
                INNER JOIN trOrderLine AS ol WITH (NOLOCK) ON ol.OrderHeaderID = k.HeaderID
                INNER JOIN trInvoiceLine AS il WITH (NOLOCK) ON il.OrderLineID = ol.OrderLineID
            WHERE k.Kind = 'O'
            UNION
            -- sipariş → iade faturası (satır bağı yoktur; aynı cari, aynı referans)
            SELECT 'I', ih.InvoiceHeaderID
            FROM @Docs AS k
                INNER JOIN trOrderHeader AS oh WITH (NOLOCK) ON oh.OrderHeaderID = k.HeaderID
                INNER JOIN trInvoiceHeader AS ih WITH (NOLOCK)
                    ON ih.CurrAccTypeCode = oh.CurrAccTypeCode
                       AND ih.CurrAccCode = oh.CurrAccCode
                       AND ih.Description = oh.Description
            WHERE k.Kind = 'O' AND oh.Description <> '' AND ih.IsReturn = 1
            UNION
            -- irsaliye → sipariş
            SELECT 'O', ol.OrderHeaderID
            FROM @Docs AS k
                INNER JOIN trShipmentLine AS sl WITH (NOLOCK) ON sl.ShipmentHeaderID = k.HeaderID
                INNER JOIN trOrderLine AS ol WITH (NOLOCK) ON ol.OrderLineID = sl.OrderLineID
            WHERE k.Kind = 'S'
            UNION
            -- irsaliye → fatura
            SELECT 'I', il.InvoiceHeaderID
            FROM @Docs AS k
                INNER JOIN trShipmentLine AS sl WITH (NOLOCK) ON sl.ShipmentHeaderID = k.HeaderID
                INNER JOIN trInvoiceLine AS il WITH (NOLOCK) ON il.ShipmentLineID = sl.ShipmentLineID
            WHERE k.Kind = 'S'
            UNION
            -- fatura → sipariş
            SELECT 'O', ol.OrderHeaderID
            FROM @Docs AS k
                INNER JOIN trInvoiceLine AS il WITH (NOLOCK) ON il.InvoiceHeaderID = k.HeaderID
                INNER JOIN trOrderLine AS ol WITH (NOLOCK) ON ol.OrderLineID = il.OrderLineID
            WHERE k.Kind = 'I'
            UNION
            -- fatura → irsaliye
            SELECT 'S', sl.ShipmentHeaderID
            FROM @Docs AS k
                INNER JOIN trInvoiceLine AS il WITH (NOLOCK) ON il.InvoiceHeaderID = k.HeaderID
                INNER JOIN trShipmentLine AS sl WITH (NOLOCK) ON sl.ShipmentLineID = il.ShipmentLineID
            WHERE k.Kind = 'I'
            UNION
            -- iade faturası → sipariş
            SELECT 'O', oh.OrderHeaderID
            FROM @Docs AS k
                INNER JOIN trInvoiceHeader AS ih WITH (NOLOCK) ON ih.InvoiceHeaderID = k.HeaderID
                INNER JOIN trOrderHeader AS oh WITH (NOLOCK)
                    ON oh.CurrAccTypeCode = ih.CurrAccTypeCode
                       AND oh.CurrAccCode = ih.CurrAccCode
                       AND oh.Description = ih.Description
            WHERE k.Kind = 'I' AND ih.IsReturn = 1 AND ih.Description <> ''
        ) AS n
        WHERE NOT EXISTS (SELECT 1 FROM @Docs AS k WHERE k.Kind = n.Kind AND k.HeaderID = n.HeaderID)
        OPTION (RECOMPILE);

        SELECT @Added = @@ROWCOUNT, @Round = @Round + 1;
    END;

    WITH Docs
    AS (SELECT StepOrder = 1, DocumentType = N'Sipariş', DocumentNumber = h.OrderNumber, EInvoiceNumber = CAST(NULL AS NVARCHAR(30)),
               DocumentDate = h.OrderDate, DocumentTime = h.OrderTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode,
               SiteOrderNumber = h.DocumentNumber, Reference = h.Description, a.LineCount, a.Qty, a.NetAmount
        FROM @Docs AS k
            INNER JOIN trOrderHeader AS h WITH (NOLOCK) ON h.OrderHeaderID = k.HeaderID
            OUTER APPLY (SELECT LineCount = COUNT(*), Qty = SUM(l.Qty1 - l.CancelQty1), NetAmount = SUM(l.Loc_NetAmount)
                         FROM AllOrders AS l WHERE l.OrderHeaderID = h.OrderHeaderID) AS a
        WHERE k.Kind = 'O'
        UNION ALL
        SELECT 2, CASE WHEN h.IsReturn = 1 THEN N'İade İrsaliyesi' ELSE N'İrsaliye' END, h.ShippingNumber, NULL,
               h.ShippingDate, h.ShippingTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode,
               NULL, h.Description, a.LineCount, a.Qty, NULL
        FROM @Docs AS k
            INNER JOIN trShipmentHeader AS h WITH (NOLOCK) ON h.ShipmentHeaderID = k.HeaderID
            OUTER APPLY (SELECT LineCount = COUNT(*), Qty = SUM(l.Qty1)
                         FROM trShipmentLine AS l WITH (NOLOCK) WHERE l.ShipmentHeaderID = h.ShipmentHeaderID) AS a
        WHERE k.Kind = 'S'
        UNION ALL
        SELECT CASE WHEN h.IsReturn = 1 THEN 4 ELSE 3 END, CASE WHEN h.IsReturn = 1 THEN N'İade Faturası' ELSE N'Fatura' END,
               h.InvoiceNumber, h.EInvoiceNumber,
               h.InvoiceDate, h.InvoiceTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode,
               NULL, h.Description, a.LineCount, a.Qty, a.NetAmount
        FROM @Docs AS k
            INNER JOIN trInvoiceHeader AS h WITH (NOLOCK) ON h.InvoiceHeaderID = k.HeaderID
            OUTER APPLY (SELECT LineCount = COUNT(*), Qty = SUM(l.Qty1), NetAmount = SUM(l.Loc_NetAmount)
                         FROM AllInvoices AS l WHERE l.InvoiceHeaderID = h.InvoiceHeaderID) AS a
        WHERE k.Kind = 'I')
    SELECT r.DocumentType,
           r.DocumentNumber,
           EInvoiceNumber = NULLIF(RTRIM(r.EInvoiceNumber), ''),
           r.DocumentDate,
           r.DocumentTime,
           r.CurrAccCode,
           d.CurrAccDescription,
           r.WarehouseCode,
           r.SiteOrderNumber,
           r.Reference,
           r.LineCount,
           r.Qty,
           r.NetAmount,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Docs AS r
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = r.CurrAccTypeCode
               AND d.CurrAccCode = r.CurrAccCode
               AND d.LangCode = 'TR'
    ORDER BY r.StepOrder,
             r.DocumentDate,
             r.DocumentTime,
             r.DocumentNumber
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
