-- Ürünün geçtiği siparişler, yeniden eskiye. Aynı ürün siparişte birden çok satırdaysa sipariş tek satırdır. Sayfalı.
-- Renk / beden / barkoda göre arama: ai_get_product_documents
--#tool get_order_by_itemcode
--#description Ürünün geçtiği siparişler, yeniden eskiye. Renk / beden / barkod ile aramak için get_product_documents.
--#param ItemCode: Ürün kodu, örn. ABC-1234
--#returns OrderDate, OrderTime, CurrAccCode, CurrAccDescription, OrderNumber, ItemCode
CREATE OR ALTER PROCEDURE [dbo].[ai_get_order_by_itemcode]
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
               h.OrderHeaderID,
               h.OrderDate,
               h.OrderTime,
               h.CurrAccTypeCode,
               h.CurrAccCode,
               h.OrderNumber,
               l.ItemCode
        FROM trOrderLine AS l WITH (NOLOCK)
            INNER JOIN trOrderHeader AS h WITH (NOLOCK)
                ON h.OrderHeaderID = l.OrderHeaderID
        WHERE l.ItemCode = @ItemCode)
    SELECT r.OrderDate,
           r.OrderTime,
           r.CurrAccCode,
           d.CurrAccDescription,
           r.OrderNumber,
           r.ItemCode,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = r.CurrAccTypeCode
               AND d.CurrAccCode = r.CurrAccCode
               AND d.LangCode = 'TR'
    ORDER BY r.OrderDate DESC,
             r.OrderTime DESC,
             r.OrderNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
