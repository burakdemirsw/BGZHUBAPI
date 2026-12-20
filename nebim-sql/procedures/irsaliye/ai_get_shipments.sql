-- İrsaliyeler, yeniden eskiye: tarih, cari, depo, ürün, sipariş ya da fatura numarasına göre. Sayfalı.
-- Bütün filtreler isteğe bağlıdır; hiçbiri verilmezse en son irsaliyeler gelir.
-- Depolar arası / mağazaya transfer irsaliyesinde ToWarehouseCode hedef depodur, diğerlerinde boştur. @WarehouseCode çıkış ya da
-- hedef depoyla eşleşir: transferi iki depo da görür.
-- Bağlantı: trInvoiceLine.ShipmentLineID → trShipmentLine.ShipmentLineID, trShipmentLine.OrderLineID → trOrderLine.OrderLineID
-- Çıkan ShippingNumber: ai_get_shipment_lines, ai_get_linked_documents
--#tool get_shipments
--#description İrsaliyeler, yeniden eskiye: tarih, cari / tedarikçi, depo, ürün, sipariş ya da fatura numarasına göre; filtreler isteğe bağlı. Depolar arası / mağazaya transfer irsaliyeleri de buradadır: ToWarehouseCode hedef depodur. Çıkan ShippingNumber ile get_shipment_lines.
--#param StartDate date: Başlangıç tarihi, yyyy-MM-dd
--#param EndDate date: Bitiş tarihi, yyyy-MM-dd
--#param CurrAccCode: Cari kodu (müşteri, mağaza ya da tedarikçi)
--#param WarehouseCode: Depo kodu, örn. 1-0-1; çıkış ya da hedef depo. Boşsa bütün depolar
--#param ItemCode: Ürün kodu, örn. ABC-1234
--#param OrderNumber: Nebim sipariş numarası
--#param InvoiceNumber: Fatura ya da e-fatura numarası
--#returns ShippingNumber, ShippingDate, ShippingTime, ShipmentType, CurrAccCode, CurrAccDescription, WarehouseCode, WarehouseDescription, ToWarehouseCode, ToWarehouseDescription, LineCount:integer, TotalQty:number, InvoiceNumbers, OrderNumbers, Description
CREATE OR ALTER PROCEDURE [dbo].[ai_get_shipments]
    @StartDate NVARCHAR(40) = NULL,
    @EndDate NVARCHAR(40) = NULL,
    @CurrAccCode NVARCHAR(255) = NULL,
    @WarehouseCode NVARCHAR(255) = NULL,
    @ItemCode NVARCHAR(255) = NULL,
    @OrderNumber NVARCHAR(255) = NULL,
    @InvoiceNumber NVARCHAR(255) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SELECT @CurrAccCode = NULLIF(@CurrAccCode, ''),
           @WarehouseCode = NULLIF(@WarehouseCode, ''),
           @ItemCode = NULLIF(@ItemCode, ''),
           @OrderNumber = NULLIF(@OrderNumber, ''),
           @InvoiceNumber = NULLIF(@InvoiceNumber, '');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    DECLARE @From DATE, @To DATE;
    SELECT @From = StartDate, @To = EndDate FROM dbo.ai_fn_date_range(@StartDate, @EndDate);

    WITH Paged
    AS (SELECT h.ShipmentHeaderID,
               h.ShippingNumber,
               h.ShippingDate,
               h.ShippingTime,
               h.ProcessCode,
               h.IsReturn,
               h.CurrAccTypeCode,
               h.CurrAccCode,
               h.WarehouseCode,
               ToWarehouseCode = NULLIF(h.ToWarehouseCode, ''),
               h.Description,
               TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
        FROM trShipmentHeader AS h WITH (NOLOCK)
        WHERE (@From IS NULL OR h.ShippingDate >= @From)
              AND (@To IS NULL OR h.ShippingDate <= @To)
              AND (@CurrAccCode IS NULL OR h.CurrAccCode = @CurrAccCode)
              AND (@WarehouseCode IS NULL OR h.WarehouseCode = @WarehouseCode OR h.ToWarehouseCode = @WarehouseCode)
              AND (
                      @ItemCode IS NULL
                      OR EXISTS (SELECT 1 FROM trShipmentLine AS l WITH (NOLOCK)
                                 WHERE l.ShipmentHeaderID = h.ShipmentHeaderID AND l.ItemCode = @ItemCode)
                  )
              AND (
                      @OrderNumber IS NULL
                      OR EXISTS (SELECT 1
                                 FROM trShipmentLine AS l WITH (NOLOCK)
                                     INNER JOIN trOrderLine AS ol WITH (NOLOCK) ON ol.OrderLineID = l.OrderLineID
                                     INNER JOIN trOrderHeader AS oh WITH (NOLOCK) ON oh.OrderHeaderID = ol.OrderHeaderID
                                 WHERE l.ShipmentHeaderID = h.ShipmentHeaderID AND oh.OrderNumber = @OrderNumber)
                  )
              AND (
                      @InvoiceNumber IS NULL
                      OR EXISTS (SELECT 1
                                 FROM trShipmentLine AS l WITH (NOLOCK)
                                     INNER JOIN trInvoiceLine AS il WITH (NOLOCK) ON il.ShipmentLineID = l.ShipmentLineID
                                     INNER JOIN trInvoiceHeader AS ih WITH (NOLOCK) ON ih.InvoiceHeaderID = il.InvoiceHeaderID
                                 WHERE l.ShipmentHeaderID = h.ShipmentHeaderID
                                       AND (ih.InvoiceNumber = @InvoiceNumber OR ih.EInvoiceNumber = @InvoiceNumber))
                  )
        ORDER BY h.ShippingDate DESC,
                 h.ShippingTime DESC,
                 h.ShippingNumber DESC
        OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY)
    SELECT r.ShippingNumber,
           r.ShippingDate,
           r.ShippingTime,
           ShipmentType = ISNULL(pd.ProcessDescription, r.ProcessCode) + CASE WHEN r.IsReturn = 1 THEN N' (İade)' ELSE N'' END,
           r.CurrAccCode,
           d.CurrAccDescription,
           r.WarehouseCode,
           wd.WarehouseDescription,
           r.ToWarehouseCode,
           ToWarehouseDescription = twd.WarehouseDescription,
           t.LineCount,
           t.TotalQty,
           inv.InvoiceNumbers,
           ord.OrderNumbers,
           r.Description,
           r.TotalCount,
           r.TotalPages
    FROM Paged AS r
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = r.CurrAccTypeCode
               AND d.CurrAccCode = r.CurrAccCode
               AND d.LangCode = 'TR'
        LEFT JOIN bsProcessDesc AS pd WITH (NOLOCK)
            ON pd.ProcessCode = r.ProcessCode
               AND pd.LangCode = 'TR'
        LEFT JOIN cdWarehouseDesc AS wd WITH (NOLOCK)
            ON wd.WarehouseCode = r.WarehouseCode
               AND wd.LangCode = 'TR'
        LEFT JOIN cdWarehouseDesc AS twd WITH (NOLOCK)
            ON twd.WarehouseCode = r.ToWarehouseCode
               AND twd.LangCode = 'TR'
        OUTER APPLY
    (
        SELECT LineCount = COUNT(*),
               TotalQty = SUM(l.Qty1)
        FROM trShipmentLine AS l WITH (NOLOCK)
        WHERE l.ShipmentHeaderID = r.ShipmentHeaderID
    ) AS t
        OUTER APPLY
    (
        SELECT InvoiceNumbers = STRING_AGG(x.InvoiceNumber, ', ')
        FROM
        (
            SELECT DISTINCT ih.InvoiceNumber
            FROM trShipmentLine AS l WITH (NOLOCK)
                INNER JOIN trInvoiceLine AS il WITH (NOLOCK) ON il.ShipmentLineID = l.ShipmentLineID
                INNER JOIN trInvoiceHeader AS ih WITH (NOLOCK) ON ih.InvoiceHeaderID = il.InvoiceHeaderID
            WHERE l.ShipmentHeaderID = r.ShipmentHeaderID
        ) AS x
    ) AS inv
        OUTER APPLY
    (
        SELECT OrderNumbers = STRING_AGG(x.OrderNumber, ', ')
        FROM
        (
            SELECT DISTINCT oh.OrderNumber
            FROM trShipmentLine AS l WITH (NOLOCK)
                INNER JOIN trOrderLine AS ol WITH (NOLOCK) ON ol.OrderLineID = l.OrderLineID
                INNER JOIN trOrderHeader AS oh WITH (NOLOCK) ON oh.OrderHeaderID = ol.OrderHeaderID
            WHERE l.ShipmentHeaderID = r.ShipmentHeaderID
        ) AS x
    ) AS ord
    ORDER BY r.ShippingDate DESC,
             r.ShippingTime DESC,
             r.ShippingNumber DESC
    OPTION (RECOMPILE);
END;
GO
