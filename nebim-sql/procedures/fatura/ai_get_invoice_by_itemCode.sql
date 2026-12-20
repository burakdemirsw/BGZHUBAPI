-- Ürünün geçtiği faturalar, yeniden eskiye. Aynı ürün faturada birden çok satırdaysa fatura tek satırdır. Sayfalı.
-- Renk / beden / barkoda göre arama: ai_get_product_documents
--#tool get_invoice_by_itemCode
--#description Ürünün geçtiği faturalar, yeniden eskiye. Renk / beden / barkod ile aramak için get_product_documents.
--#param ItemCode: Ürün kodu, örn. ABC-1234
--#returns InvoiceDate, InvoiceTime, CurrAccCode, CurrAccDescription, InvoiceNumber, ItemCode
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoice_by_itemCode]
    @ItemCode NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               h.InvoiceHeaderID,
               h.InvoiceDate,
               h.InvoiceTime,
               h.CurrAccTypeCode,
               h.CurrAccCode,
               h.InvoiceNumber,
               l.ItemCode
        FROM trInvoiceLine AS l WITH (NOLOCK)
            INNER JOIN trInvoiceHeader AS h WITH (NOLOCK)
                ON h.InvoiceHeaderID = l.InvoiceHeaderID
        WHERE l.ItemCode = @ItemCode)
    SELECT r.InvoiceDate,
           r.InvoiceTime,
           r.CurrAccCode,
           d.CurrAccDescription,
           r.InvoiceNumber,
           r.ItemCode,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = r.CurrAccTypeCode
               AND d.CurrAccCode = r.CurrAccCode
               AND d.LangCode = 'TR'
    ORDER BY r.InvoiceDate DESC,
             r.InvoiceTime DESC,
             r.InvoiceNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
