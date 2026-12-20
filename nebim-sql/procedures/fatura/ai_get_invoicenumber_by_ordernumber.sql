-- Siparişin faturaları (parçalı sevkiyatta birden çok olabilir). Her fatura tek satırdır. Sayfalı.
-- Satır bazında ne kadarının faturalandığı: ai_get_order_flow
--#tool get_invoicenumber_by_ordernumber
--#description Siparişin fatura numaraları. Siparişin satır satır sevk ve fatura durumu: get_order_flow.
--#param OrderNumber: Nebim sipariş numarası, örn. 1-R-2-231810
--#returns InvoiceDate, InvoiceTime, InvoiceNumber, EInvoiceNumber
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoicenumber_by_ordernumber]
    @OrderNumber NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               ih.InvoiceHeaderID,
               ih.InvoiceDate,
               ih.InvoiceTime,
               ih.InvoiceNumber,
               ih.EInvoiceNumber
        FROM trOrderHeader AS oh WITH (NOLOCK)
            INNER JOIN trOrderLine AS ol WITH (NOLOCK)
                ON ol.OrderHeaderID = oh.OrderHeaderID
            INNER JOIN trInvoiceLine AS il WITH (NOLOCK)
                ON il.OrderLineID = ol.OrderLineID
            INNER JOIN trInvoiceHeader AS ih WITH (NOLOCK)
                ON ih.InvoiceHeaderID = il.InvoiceHeaderID
        WHERE oh.OrderNumber = @OrderNumber)
    SELECT r.InvoiceDate,
           r.InvoiceTime,
           r.InvoiceNumber,
           r.EInvoiceNumber,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.InvoiceDate DESC,
             r.InvoiceTime DESC,
             r.InvoiceNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
