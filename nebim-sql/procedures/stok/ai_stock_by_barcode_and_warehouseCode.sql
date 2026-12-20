-- Barkodu verilen varyantın depo bazında Nebim stoğu. @warehouseCode isteğe bağlıdır. Sayfalı.
-- Raf stoğuyla yan yana görmek için: ai_get_variant_stock
--#tool stock_by_barcode_and_warehouseCode
--#description Barkodun depo depo stoğu.
--#param warehouseCode: Depo kodu, örn. 1-0-1. Boşsa bütün depolar
--#param barcode: Barkod (her tip olur)
--#returns OfficeCode, OfficeDescription, WarehouseDescription, WarehouseCode, ItemCode, ColorCode, ItemDim1Code, ColorDescription, Stock:number
CREATE OR ALTER PROCEDURE [dbo].[ai_stock_by_barcode_and_warehouseCode]
    @warehouseCode NVARCHAR(255) = NULL,
    @barcode NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SET @warehouseCode = NULLIF(@warehouseCode, '');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT s.WarehouseCode,
               s.ItemCode,
               s.ColorCode,
               s.ItemDim1Code,
               Stock = SUM(s.In_Qty1 - s.Out_Qty1)
        FROM dbo.ai_fn_variants(NULL, @barcode, NULL, NULL) AS v
            INNER JOIN trStock AS s WITH (NOLOCK)
                ON s.ItemTypeCode = v.ItemTypeCode
                   AND s.ItemCode = v.ItemCode
                   AND s.ColorCode = v.ColorCode
                   AND s.ItemDim1Code = v.ItemDim1Code
        WHERE (@warehouseCode IS NULL OR s.WarehouseCode = @warehouseCode)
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
