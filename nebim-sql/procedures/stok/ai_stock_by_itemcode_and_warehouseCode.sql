-- Ürünün renk / beden / depo bazında Nebim stoğu. Renk, beden ve depo isteğe bağlıdır. Sayfalı.
-- Raf stoğuyla yan yana görmek için: ai_get_variant_stock
--#tool stock_by_itemcode_and_warehouseCode
--#description Ürün kodunun renk, beden ve depoya göre stoğu.
--#param Itemdim1code: Beden, örn. S, M, 38. Boşsa bütün bedenler
--#param WarehouseCode: Depo kodu, örn. 1-0-1. Boşsa bütün depolar
--#param colorcode: Renk kodu, örn. 535. Boşsa bütün renkler
--#param ItemCode: Ürün kodu, örn. ABC-1234
--#returns OfficeCode, OfficeDescription, WarehouseDescription, WarehouseCode, ItemCode, ColorCode, ItemDim1Code, ColorDescription, Stock:number
CREATE OR ALTER PROCEDURE [dbo].[ai_stock_by_itemcode_and_warehouseCode]
    @Itemdim1code NVARCHAR(255) = NULL,
    @WarehouseCode NVARCHAR(255) = NULL,
    @colorcode NVARCHAR(255) = NULL,
    @ItemCode NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SELECT @Itemdim1code = NULLIF(@Itemdim1code, ''),
           @WarehouseCode = NULLIF(@WarehouseCode, ''),
           @colorcode = NULLIF(@colorcode, '');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT s.WarehouseCode,
               s.ItemCode,
               s.ColorCode,
               s.ItemDim1Code,
               Stock = SUM(s.In_Qty1 - s.Out_Qty1)
        FROM trStock AS s WITH (NOLOCK)
        WHERE s.ItemTypeCode = 1
              AND s.ItemCode = @ItemCode
              AND (@WarehouseCode IS NULL OR s.WarehouseCode = @WarehouseCode)
              AND (@colorcode IS NULL OR s.ColorCode = @colorcode)
              AND (@Itemdim1code IS NULL OR s.ItemDim1Code = @Itemdim1code)
        GROUP BY s.WarehouseCode,
                 s.ItemCode,
                 s.ColorCode,
                 s.ItemDim1Code)
    SELECT w.OfficeCode,
           od.OfficeDescription,
           wd.WarehouseDescription,
           r.WarehouseCode,
           r.ItemCode,
           r.ColorCode,
           r.ItemDim1Code,
           cd.ColorDescription,
           r.Stock,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
        LEFT JOIN cdWarehouse AS w WITH (NOLOCK)
            ON w.WarehouseCode = r.WarehouseCode
        LEFT JOIN cdWarehouseDesc AS wd WITH (NOLOCK)
            ON wd.WarehouseCode = r.WarehouseCode
               AND wd.LangCode = 'TR'
        LEFT JOIN cdOfficeDesc AS od WITH (NOLOCK)
            ON od.OfficeCode = w.OfficeCode
               AND od.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = r.ColorCode
               AND cd.LangCode = 'TR'
    ORDER BY r.ColorCode,
             r.ItemDim1Code,
             r.WarehouseCode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
