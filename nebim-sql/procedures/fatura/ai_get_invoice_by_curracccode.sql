-- Carinin faturaları, yeniden eskiye. Sayfalı.
-- Çıkan InvoiceNumber: ai_get_invoice_lines, ai_get_linked_documents
--#tool get_invoice_by_curracccode
--#description Carinin fatura numaraları, yeniden eskiye. Satırlar: get_invoice_lines.
--#param CurrAccCode: Cari kodu (müşteri, mağaza ya da tedarikçi)
--#returns InvoiceNumber, InvoiceTime, InvoiceDate, CurrAccCode, CurrAccDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoice_by_curracccode]
    @CurrAccCode NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT h.InvoiceNumber,
           h.InvoiceTime,
           h.InvoiceDate,
           h.CurrAccCode,
           d.CurrAccDescription,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM trInvoiceHeader AS h WITH (NOLOCK)
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = h.CurrAccTypeCode
               AND d.CurrAccCode = h.CurrAccCode
               AND d.LangCode = 'TR'
    WHERE h.CurrAccCode = @CurrAccCode
    ORDER BY h.InvoiceDate DESC,
             h.InvoiceTime DESC,
             h.InvoiceNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
