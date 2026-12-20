-- Tarih aralığındaki faturalar, yeniden eskiye. En fazla 7 gün. Sayfalı.
-- Çıkan InvoiceNumber: ai_get_invoice_lines, ai_get_invoice_detail_by_invoice_number, ai_get_linked_documents
--#tool get_invoices_by_startdate_enddate
--#description Tarih aralığındaki faturalar, yeniden eskiye. Aralık en çok 7 gündür.
--#param EndDate date: Bitiş tarihi, yyyy-MM-dd. Başlangıçtan en çok 7 gün sonra
--#param StartDate date: Başlangıç tarihi, yyyy-MM-dd
--#returns InvoiceDate, InvoiceTime, InvoiceNumber, Description, CurrAccCode, CurrAccDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoices_by_startdate_enddate]
    @EndDate NVARCHAR(40),
    @StartDate NVARCHAR(40),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @From DATE, @To DATE, @Skip INT, @Take INT;
    SELECT @From = StartDate, @To = EndDate FROM dbo.ai_fn_date_range(@StartDate, @EndDate);
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    IF @From IS NULL OR @To IS NULL OR @From > @To OR DATEDIFF(DAY, @From, @To) > 7
    BEGIN
        RAISERROR('Tarih araligi en fazla 7 gun olabilir ve baslangic tarihi bitis tarihinden sonra olamaz.', 16, 1);
        RETURN;
    END;

    SELECT h.InvoiceDate,
           h.InvoiceTime,
           h.InvoiceNumber,
           h.Description,
           h.CurrAccCode,
           d.CurrAccDescription,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM trInvoiceHeader AS h WITH (NOLOCK)
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = h.CurrAccTypeCode
               AND d.CurrAccCode = h.CurrAccCode
               AND d.LangCode = 'TR'
    WHERE h.InvoiceDate BETWEEN @From AND @To
    ORDER BY h.InvoiceDate DESC,
             h.InvoiceTime DESC,
             h.InvoiceNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
