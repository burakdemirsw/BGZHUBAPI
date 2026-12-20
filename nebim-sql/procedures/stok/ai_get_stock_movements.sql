-- Varyantın stok hareketleri: hangi belgeyle (fatura, irsaliye, iç işlem) ne zaman kaç adet girdi / çıktı. Sayfalı.
-- Ürün kodu ya da barkoddan biri gerekir; diğer filtreler isteğe bağlıdır.
-- Bağlantı: trStock.ApplicationID = belgenin satırı (InvoiceLineID / ShipmentLineID / InnerLineID).
-- Çıkan DocumentNumber: ai_get_linked_documents, ai_get_invoice_lines, ai_get_shipment_lines, ai_get_inner_process_lines
--#tool get_stock_movements
--#description Varyantın stok hareketleri: hangi belgeyle ne zaman kaç adet girdi ya da çıktı. Ürün kodu ya da barkoddan biri gerekir. Çıkan DocumentNumber ile get_linked_documents.
--#param ItemCode: Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu
--#param Barcode: Barkod (her tip olur). ItemCode ya da Barcode zorunlu
--#param ColorCode: Renk kodu ya da adı, örn. 535 ya da Siyah
--#param ItemDim1Code: Beden, örn. S, M, 38
--#param WarehouseCode: Depo kodu, örn. 1-0-1. Boşsa bütün depolar
--#param StartDate date: Başlangıç tarihi, yyyy-MM-dd
--#param EndDate date: Bitiş tarihi, yyyy-MM-dd
--#returns OperationDate, OperationTime, DocumentType, DocumentNumber, OrderNumber, ItemCode, ColorCode, ItemDim1Code, WarehouseCode, FromWarehouseCode, InQty:number, OutQty:number, CurrAccCode, CurrAccDescription, TotalInQty:number, TotalOutQty:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_stock_movements]
    @ItemCode NVARCHAR(255) = NULL,
    @Barcode NVARCHAR(255) = NULL,
    @ColorCode NVARCHAR(255) = NULL,
    @ItemDim1Code NVARCHAR(255) = NULL,
    @WarehouseCode NVARCHAR(255) = NULL,
    @StartDate NVARCHAR(40) = NULL,
    @EndDate NVARCHAR(40) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SET @WarehouseCode = NULLIF(@WarehouseCode, '');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    DECLARE @From DATE, @To DATE;
    SELECT @From = StartDate, @To = EndDate FROM dbo.ai_fn_date_range(@StartDate, @EndDate);

    DECLARE @Variants TABLE
    (
        ItemTypeCode TINYINT NOT NULL,
        ItemCode NVARCHAR(30) NOT NULL,
        ColorCode NVARCHAR(10) NOT NULL,
        ItemDim1Code NVARCHAR(10) NOT NULL,
        PRIMARY KEY (ItemTypeCode, ItemCode, ColorCode, ItemDim1Code)
    );

    INSERT INTO @Variants (ItemTypeCode, ItemCode, ColorCode, ItemDim1Code)
    SELECT ItemTypeCode, ItemCode, ColorCode, ItemDim1Code
    FROM dbo.ai_fn_variants(@ItemCode, @Barcode, @ColorCode, @ItemDim1Code);

    SELECT s.OperationDate,
           s.OperationTime,
           DocumentType = CASE
                              WHEN s.ApplicationCode = 'Invoi' THEN N'Fatura'
                              WHEN s.ApplicationCode = 'Shipm' THEN N'İrsaliye'
                              ELSE ISNULL(ipd.InnerProcessDescription, s.ApplicationCode)
                          END + CASE WHEN s.IsReturn = 1 THEN N' (İade)' ELSE N'' END,
           s.DocumentNumber,
           oh.OrderNumber,
           s.ItemCode,
           s.ColorCode,
           s.ItemDim1Code,
           s.WarehouseCode,
           s.FromWarehouseCode,
           InQty = s.In_Qty1,
           OutQty = s.Out_Qty1,
           s.CurrAccCode,
           d.CurrAccDescription,
           TotalInQty = SUM(s.In_Qty1) OVER (),
           TotalOutQty = SUM(s.Out_Qty1) OVER (),
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM @Variants AS v
        INNER JOIN trStock AS s WITH (NOLOCK)
            ON s.ItemTypeCode = v.ItemTypeCode
               AND s.ItemCode = v.ItemCode
               AND s.ColorCode = v.ColorCode
               AND s.ItemDim1Code = v.ItemDim1Code
        LEFT JOIN bsInnerProcessDesc AS ipd WITH (NOLOCK)
            ON ipd.InnerProcessCode = s.InnerProcessCode
               AND ipd.LangCode = 'TR'
        LEFT JOIN trInvoiceLine AS il WITH (NOLOCK)
            ON s.ApplicationCode = 'Invoi'
               AND il.InvoiceLineID = s.ApplicationID
        LEFT JOIN trOrderLine AS ol WITH (NOLOCK)
            ON ol.OrderLineID = il.OrderLineID
        LEFT JOIN trOrderHeader AS oh WITH (NOLOCK)
            ON oh.OrderHeaderID = ol.OrderHeaderID
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = s.CurrAccTypeCode
               AND d.CurrAccCode = s.CurrAccCode
               AND d.LangCode = 'TR'
    WHERE (@WarehouseCode IS NULL OR s.WarehouseCode = @WarehouseCode)
          AND (@From IS NULL OR s.OperationDate >= @From)
          AND (@To IS NULL OR s.OperationDate <= @To)
    ORDER BY s.OperationDate DESC,
             s.OperationTime DESC,
             s.StockID
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
