-- Raf stoğu: ürün + renk + beden hangi rafta kaç adet. Bütün filtreler isteğe bağlıdır. Sayfalı.
-- Depo stoğuyla yan yana görmek için: ai_get_variant_stock
--#requires AllProductStock
--#tool get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode
--#description Raf raf stok: ürün, renk, beden, depo ya da raf numarasına göre. Depo stoğu ile raf stoğunu yan yana görmek için get_variant_stock.
--#param warehouseCode: Depo kodu, örn. 1-0-1. Boşsa bütün depolar
--#param ItemDim1Code: Beden, örn. S, M, 38
--#param ShelfNo: Raf numarası
--#param colorcode: Renk kodu, örn. 535
--#param ItemCode: Ürün kodu, örn. ABC-1234
--#returns WarehouseCode, ShelfNo, ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Quantity:integer
CREATE OR ALTER PROCEDURE [dbo].[ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode]
    @warehouseCode NVARCHAR(255) = NULL,
    @ItemDim1Code NVARCHAR(255) = NULL,
    @ShelfNo NVARCHAR(255) = NULL,
    @colorcode NVARCHAR(255) = NULL,
    @ItemCode NVARCHAR(255) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SELECT @warehouseCode = NULLIF(@warehouseCode, ''),
           @ItemDim1Code = NULLIF(@ItemDim1Code, ''),
           @ShelfNo = NULLIF(@ShelfNo, ''),
           @colorcode = NULLIF(@colorcode, ''),
           @ItemCode = NULLIF(@ItemCode, '');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT s.WarehouseCode,
               s.ShelfNo,
               s.ItemCode,
               s.ColorCode,
               s.ItemDim1Code,
               Quantity = SUM(s.Quantity)
        FROM AllProductStock AS s
        WHERE (@ItemCode IS NULL OR s.ItemCode = @ItemCode)
              AND (@ShelfNo IS NULL OR s.ShelfNo = @ShelfNo)
              AND (@colorcode IS NULL OR s.ColorCode = @colorcode)
              AND (@ItemDim1Code IS NULL OR s.ItemDim1Code = @ItemDim1Code)
              AND (@warehouseCode IS NULL OR s.WarehouseCode = @warehouseCode)
        GROUP BY s.WarehouseCode,
                 s.ShelfNo,
                 s.ItemCode,
                 s.ColorCode,
                 s.ItemDim1Code)
    SELECT r.WarehouseCode,
           r.ShelfNo,
           r.ItemCode,
           d.ItemDescription,
           r.ColorCode,
           cd.ColorDescription,
           r.ItemDim1Code,
           r.Quantity,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
        LEFT JOIN cdItemDesc AS d WITH (NOLOCK)
            ON d.ItemTypeCode = 1
               AND d.ItemCode = r.ItemCode
               AND d.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = r.ColorCode
               AND cd.LangCode = 'TR'
    ORDER BY r.WarehouseCode,
             r.ItemCode,
             r.ColorCode,
             r.ItemDim1Code,
             r.ShelfNo
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
