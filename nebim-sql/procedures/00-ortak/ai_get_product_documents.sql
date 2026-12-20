-- Ürünün / varyantın geçtiği belgeler tek listede: sipariş, irsaliye, fatura, iade. Yeniden eskiye. Sayfalı.
-- Ürün kodu ya da barkoddan biri gerekir. @DocumentType: siparis, irsaliye, fatura, iade (boşsa hepsi).
-- Çıkan DocumentNumber: ai_get_linked_documents, ai_get_order_flow, ai_get_shipment_lines, ai_get_invoice_lines
--#tool get_product_documents
--#description Ürünün ya da varyantın geçtiği sipariş, irsaliye, fatura ve iadeler tek listede, yeniden eskiye. Ürün kodu ya da barkoddan biri gerekir. Çıkan DocumentNumber ile get_linked_documents.
--#param ItemCode: Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu
--#param Barcode: Barkod (her tip olur). ItemCode ya da Barcode zorunlu
--#param ColorCode: Renk kodu ya da adı, örn. 535 ya da Siyah
--#param ItemDim1Code: Beden, örn. S, M, 38
--#param DocumentType: siparis, irsaliye, fatura ya da iade. Boşsa hepsi
--#param StartDate date: Başlangıç tarihi, yyyy-MM-dd
--#param EndDate date: Bitiş tarihi, yyyy-MM-dd
--#returns DocumentType, DocumentNumber, DocumentDate, DocumentTime, CurrAccCode, CurrAccDescription, WarehouseCode, Qty:number, LineCount:integer, TotalQty:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_product_documents]
    @ItemCode NVARCHAR(255) = NULL,
    @Barcode NVARCHAR(255) = NULL,
    @ColorCode NVARCHAR(255) = NULL,
    @ItemDim1Code NVARCHAR(255) = NULL,
    @DocumentType NVARCHAR(50) = NULL,
    @StartDate NVARCHAR(40) = NULL,
    @EndDate NVARCHAR(40) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- "Sipariş", "SİPARİŞ", "siparis" aynı sayılır; tanınmayan değer bütün belgeleri getirir
    SET @DocumentType = CASE
                            WHEN @DocumentType COLLATE Latin1_General_CI_AI LIKE '%siparis%' OR @DocumentType LIKE '%order%' THEN 'siparis'
                            WHEN @DocumentType COLLATE Latin1_General_CI_AI LIKE '%irsaliye%' OR @DocumentType LIKE '%ship%' THEN 'irsaliye'
                            WHEN @DocumentType COLLATE Latin1_General_CI_AI LIKE '%iade%' OR @DocumentType LIKE '%return%' THEN 'iade'
                            WHEN @DocumentType COLLATE Latin1_General_CI_AI LIKE '%fatura%' OR @DocumentType LIKE '%invoice%' THEN 'fatura'
                        END;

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

    WITH Docs
    AS (SELECT DocumentType = N'Sipariş', TypeKey = 'siparis', DocumentNumber = h.OrderNumber,
               DocumentDate = h.OrderDate, DocumentTime = h.OrderTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode,
               Qty = SUM(l.Qty1 - l.CancelQty1), LineCount = COUNT(*)
        FROM @Variants AS v
            INNER JOIN trOrderLine AS l WITH (NOLOCK)
                ON l.ItemTypeCode = v.ItemTypeCode
                   AND l.ItemCode = v.ItemCode
                   AND l.ColorCode = v.ColorCode
                   AND l.ItemDim1Code = v.ItemDim1Code
            INNER JOIN trOrderHeader AS h WITH (NOLOCK) ON h.OrderHeaderID = l.OrderHeaderID
        GROUP BY h.OrderHeaderID, h.OrderNumber, h.OrderDate, h.OrderTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode
        UNION ALL
        SELECT CASE WHEN h.IsReturn = 1 THEN N'İade İrsaliyesi' ELSE N'İrsaliye' END,
               CASE WHEN h.IsReturn = 1 THEN 'irsaliye iade' ELSE 'irsaliye' END, h.ShippingNumber,
               h.ShippingDate, h.ShippingTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode,
               SUM(l.Qty1), COUNT(*)
        FROM @Variants AS v
            INNER JOIN trShipmentLine AS l WITH (NOLOCK)
                ON l.ItemTypeCode = v.ItemTypeCode
                   AND l.ItemCode = v.ItemCode
                   AND l.ColorCode = v.ColorCode
                   AND l.ItemDim1Code = v.ItemDim1Code
            INNER JOIN trShipmentHeader AS h WITH (NOLOCK) ON h.ShipmentHeaderID = l.ShipmentHeaderID
        GROUP BY h.ShipmentHeaderID, h.IsReturn, h.ShippingNumber, h.ShippingDate, h.ShippingTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode
        UNION ALL
        SELECT CASE WHEN h.IsReturn = 1 THEN N'İade Faturası' ELSE N'Fatura' END,
               CASE WHEN h.IsReturn = 1 THEN 'fatura iade' ELSE 'fatura' END, h.InvoiceNumber,
               h.InvoiceDate, h.InvoiceTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode,
               SUM(l.Qty1), COUNT(*)
        FROM @Variants AS v
            INNER JOIN trInvoiceLine AS l WITH (NOLOCK)
                ON l.ItemTypeCode = v.ItemTypeCode
                   AND l.ItemCode = v.ItemCode
                   AND l.ColorCode = v.ColorCode
                   AND l.ItemDim1Code = v.ItemDim1Code
            INNER JOIN trInvoiceHeader AS h WITH (NOLOCK) ON h.InvoiceHeaderID = l.InvoiceHeaderID
        GROUP BY h.InvoiceHeaderID, h.IsReturn, h.InvoiceNumber, h.InvoiceDate, h.InvoiceTime, h.CurrAccTypeCode, h.CurrAccCode, h.WarehouseCode)
    SELECT r.DocumentType,
           r.DocumentNumber,
           r.DocumentDate,
           r.DocumentTime,
           r.CurrAccCode,
           d.CurrAccDescription,
           r.WarehouseCode,
           r.Qty,
           r.LineCount,
           TotalQty = SUM(r.Qty) OVER (PARTITION BY r.DocumentType),
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Docs AS r
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = r.CurrAccTypeCode
               AND d.CurrAccCode = r.CurrAccCode
               AND d.LangCode = 'TR'
    WHERE (@DocumentType IS NULL OR CHARINDEX(@DocumentType, r.TypeKey) > 0)
          AND (@From IS NULL OR r.DocumentDate >= @From)
          AND (@To IS NULL OR r.DocumentDate <= @To)
    ORDER BY r.DocumentDate DESC,
             r.DocumentTime DESC,
             r.DocumentNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
