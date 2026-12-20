-- Carinin siparişleri, yeniden eskiye. Sayfalı.
-- Çıkan OrderNumber: ai_get_order_lines, ai_get_order_flow, ai_get_linked_documents
--#tool get_ordernumber_by_curacccode
--#description Carinin sipariş numaraları, yeniden eskiye. Çıkan OrderNumber ile get_order_flow.
--#param CurrAccCode: Cari kodu (müşteri, mağaza ya da tedarikçi)
--#returns OrderDate, OrderTime, OrderNumber, CurrAccCode, CurrAccDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_get_ordernumber_by_curacccode]
    @CurrAccCode NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT h.OrderDate,
           h.OrderTime,
           h.OrderNumber,
           h.CurrAccCode,
           d.CurrAccDescription,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM trOrderHeader AS h WITH (NOLOCK)
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = h.CurrAccTypeCode
               AND d.CurrAccCode = h.CurrAccCode
               AND d.LangCode = 'TR'
    WHERE h.CurrAccCode = @CurrAccCode
    ORDER BY h.OrderDate DESC,
             h.OrderTime DESC,
             h.OrderNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
