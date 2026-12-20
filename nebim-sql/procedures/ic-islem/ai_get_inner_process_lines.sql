-- Bir iç işlem fişinin satırları. Sayfalı.
-- Çıkan ItemCode + ColorCode + ItemDim1Code: ai_get_variant_stock, ai_get_stock_movements
--#tool get_inner_process_lines
--#description İç işlem fişinin satırları: ürün, renk, beden, adet.
--#param InnerNumber: İç işlem fiş numarası
--#returns OperationDate, OperationTime, ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Qty1:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_inner_process_lines]
    @InnerNumber NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT l.OperationDate,
           l.OperationTime,
           l.ItemCode,
           d.ItemDescription,
           l.ColorCode,
           cd.ColorDescription,
           l.ItemDim1Code,
           l.Qty1,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM AllInnerLines AS l
        LEFT JOIN cdItemDesc AS d WITH (NOLOCK)
            ON d.ItemTypeCode = l.ItemTypeCode
               AND d.ItemCode = l.ItemCode
               AND d.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = l.ColorCode
               AND cd.LangCode = 'TR'
    WHERE l.InnerNumber = @InnerNumber
    ORDER BY l.ItemCode,
             l.ColorCode,
             l.ItemDim1Code,
             l.InnerLineID
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
