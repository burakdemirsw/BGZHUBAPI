-- Siparişin satırları (ürün, renk, beden, sipariş ve iptal adedi, tutar). Sayfalı.
-- Çıkan ItemCode + ColorCode + ItemDim1Code: ai_get_variant_stock. İrsaliye / fatura durumu: ai_get_order_flow
--#tool get_order_lines
--#description Siparişin satırları: ürün, renk, beden, adet, tutar. Sevk ve fatura durumu: get_order_flow; stok: get_variant_stock.
--#param OrderNumber: Nebim sipariş numarası, örn. 1-R-2-231810
--#returns OrderNumber, OrderDate, OrderTime, ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Qty1:number, CancelQty1:number, Loc_NetAmount:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_order_lines]
    @OrderNumber NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT o.OrderNumber,
           o.OrderDate,
           o.OrderTime,
           o.ItemCode,
           ItemDescription = ISNULL(d.ItemDescription, ''),
           o.ColorCode,
           ColorDescription = ISNULL(cd.ColorDescription, ''),
           o.ItemDim1Code,
           o.Qty1,
           o.CancelQty1,
           o.Loc_NetAmount,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM AllOrders AS o
        LEFT JOIN cdItemDesc AS d WITH (NOLOCK)
            ON d.ItemTypeCode = o.ItemTypeCode
               AND d.ItemCode = o.ItemCode
               AND d.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = o.ColorCode
               AND cd.LangCode = 'TR'
    WHERE o.OrderNumber = @OrderNumber
    ORDER BY o.ItemCode,
             o.ColorCode,
             o.ItemDim1Code,
             o.OrderLineID
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
