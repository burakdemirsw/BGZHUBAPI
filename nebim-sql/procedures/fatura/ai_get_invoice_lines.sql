-- Faturanın satırları (ürün, renk, beden, adet, tutar). Sayfalı.
-- Çıkan ItemCode + ColorCode + ItemDim1Code: ai_get_variant_stock, ai_get_product_documents
--#tool get_invoice_lines
--#description Faturanın satırları: ürün, renk, beden, adet, tutar. Çıkan ItemCode, ColorCode, ItemDim1Code ile get_variant_stock.
--#param InvoiceNumber: Fatura numarası, örn. 1-R-7-86638
--#returns InvoiceNumber, InvoiceDate, InvoiceTime, ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Qty1:number, Loc_NetAmount:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoice_lines]
    @InvoiceNumber NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT o.InvoiceNumber,
           o.InvoiceDate,
           o.InvoiceTime,
           o.ItemCode,
           ItemDescription = ISNULL(d.ItemDescription, ''),
           o.ColorCode,
           ColorDescription = ISNULL(cd.ColorDescription, ''),
           o.ItemDim1Code,
           o.Qty1,
           o.Loc_NetAmount,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM AllInvoices AS o
        LEFT JOIN cdItemDesc AS d WITH (NOLOCK)
            ON d.ItemTypeCode = o.ItemTypeCode
               AND d.ItemCode = o.ItemCode
               AND d.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = o.ColorCode
               AND cd.LangCode = 'TR'
    WHERE o.InvoiceNumber = @InvoiceNumber
    ORDER BY o.ItemCode,
             o.ColorCode,
             o.ItemDim1Code,
             o.InvoiceLineID
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
