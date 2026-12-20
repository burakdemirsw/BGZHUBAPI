-- Varyantın depo stoğu (Nebim, trStock) ile raf stoğu (AllProductStock) yan yana, depo bazında. Sayfalı.
-- Ürün kodu ya da barkoddan biri gerekir; renk, beden ve depo isteğe bağlıdır. Stoğu olmayan depo listelenmez.
-- Difference = depo stoğu - raf stoğu. Shelves: adedi en çok 10 raf (RAF: ADET). Hareket dökümü: ai_get_stock_movements
-- Raf takibi olmayan müşteride raf kolonları boş gelir.
--#tool get_variant_stock
--#description Varyantın depo stoğu ile raf stoğu yan yana, depo bazında; raf numaralarıyla. Ürün kodu ya da barkoddan biri gerekir. Adedin nereden geldiği: get_stock_movements.
--#param ItemCode: Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu
--#param Barcode: Barkod (her tip olur). ItemCode ya da Barcode zorunlu
--#param ColorCode: Renk kodu ya da adı, örn. 535 ya da Siyah
--#param ItemDim1Code: Beden, örn. S, M, 38
--#param WarehouseCode: Depo kodu, örn. 1-0-1. Boşsa bütün depolar
--#returns ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Barcode, WarehouseCode, WarehouseDescription, StockQty:number, ShelfQty:number, Difference:number, Shelves, TotalStockQty:number, TotalShelfQty:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_variant_stock]
    @ItemCode NVARCHAR(255) = NULL,
    @Barcode NVARCHAR(255) = NULL,
    @ColorCode NVARCHAR(255) = NULL,
    @ItemDim1Code NVARCHAR(255) = NULL,
    @WarehouseCode NVARCHAR(255) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SET @WarehouseCode = NULLIF(@WarehouseCode, '');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    DECLARE @Variants TABLE
    (
        ItemTypeCode TINYINT NOT NULL,
        ItemCode NVARCHAR(30) NOT NULL,
        ColorCode NVARCHAR(10) NOT NULL,
        ItemDim1Code NVARCHAR(10) NOT NULL,
        PRIMARY KEY (ItemTypeCode, ItemCode, ColorCode, ItemDim1Code)
    );

    INSERT INTO @Variants (ItemTypeCode, ItemCode, ColorCode, ItemDim1Code)
    SELECT ItemTypeCode, ItemCode, ColorCode, ItemDim1Code
    FROM dbo.ai_fn_variants(@ItemCode, @Barcode, @ColorCode, @ItemDim1Code);

    DECLARE @Shelf TABLE
    (
        ItemCode NVARCHAR(30) NOT NULL,
        ColorCode NVARCHAR(10) NOT NULL,
        ItemDim1Code NVARCHAR(10) NOT NULL,
        WarehouseCode NVARCHAR(10) NOT NULL,
        ShelfNo NVARCHAR(100) NOT NULL,
        Quantity FLOAT NOT NULL
    );

--#if AllProductStock
    INSERT INTO @Shelf (ItemCode, ColorCode, ItemDim1Code, WarehouseCode, ShelfNo, Quantity)
    SELECT v.ItemCode, v.ColorCode, v.ItemDim1Code, a.WarehouseCode, ISNULL(a.ShelfNo, ''), SUM(a.Quantity)
    FROM @Variants AS v
        INNER JOIN AllProductStock AS a
            ON a.ItemCode = v.ItemCode
               AND a.ColorCode = v.ColorCode
               AND a.ItemDim1Code = v.ItemDim1Code
    WHERE (@WarehouseCode IS NULL OR a.WarehouseCode = @WarehouseCode)
    GROUP BY v.ItemCode, v.ColorCode, v.ItemDim1Code, a.WarehouseCode, ISNULL(a.ShelfNo, '')
    HAVING SUM(a.Quantity) <> 0
    OPTION (RECOMPILE);
--#end

    WITH Both
    AS (SELECT v.ItemTypeCode, v.ItemCode, v.ColorCode, v.ItemDim1Code, s.WarehouseCode,
               StockQty = SUM(s.In_Qty1 - s.Out_Qty1),
               ShelfQty = CAST(0 AS FLOAT)
        FROM @Variants AS v
            INNER JOIN trStock AS s WITH (NOLOCK)
                ON s.ItemTypeCode = v.ItemTypeCode
                   AND s.ItemCode = v.ItemCode
                   AND s.ColorCode = v.ColorCode
                   AND s.ItemDim1Code = v.ItemDim1Code
        WHERE (@WarehouseCode IS NULL OR s.WarehouseCode = @WarehouseCode)
        GROUP BY v.ItemTypeCode, v.ItemCode, v.ColorCode, v.ItemDim1Code, s.WarehouseCode
        UNION ALL
        SELECT 1, sh.ItemCode, sh.ColorCode, sh.ItemDim1Code, sh.WarehouseCode, 0, SUM(sh.Quantity)
        FROM @Shelf AS sh
        GROUP BY sh.ItemCode, sh.ColorCode, sh.ItemDim1Code, sh.WarehouseCode),
         Result
    AS (SELECT b.ItemTypeCode, b.ItemCode, b.ColorCode, b.ItemDim1Code, b.WarehouseCode,
               StockQty = SUM(b.StockQty),
               ShelfQty = SUM(b.ShelfQty)
        FROM Both AS b
        GROUP BY b.ItemTypeCode, b.ItemCode, b.ColorCode, b.ItemDim1Code, b.WarehouseCode
        HAVING SUM(b.StockQty) <> 0 OR SUM(b.ShelfQty) <> 0)
    SELECT r.ItemCode,
           id.ItemDescription,
           r.ColorCode,
           cd.ColorDescription,
           r.ItemDim1Code,
           mb.Barcode,
           r.WarehouseCode,
           wd.WarehouseDescription,
           r.StockQty,
--#if AllProductStock
           r.ShelfQty,
           Difference = r.StockQty - r.ShelfQty,
--#else
--@            ShelfQty = CAST(NULL AS FLOAT),
--@            Difference = CAST(NULL AS FLOAT),
--#end
           sl.Shelves,
           TotalStockQty = SUM(r.StockQty) OVER (),
--#if AllProductStock
           TotalShelfQty = SUM(r.ShelfQty) OVER (),
--#else
--@            TotalShelfQty = CAST(NULL AS FLOAT),
--#end
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
        LEFT JOIN cdItemDesc AS id WITH (NOLOCK)
            ON id.ItemTypeCode = r.ItemTypeCode
               AND id.ItemCode = r.ItemCode
               AND id.LangCode = 'TR'
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = r.ColorCode
               AND cd.LangCode = 'TR'
        LEFT JOIN cdItemDim1 AS dim WITH (NOLOCK)
            ON dim.ItemDim1Code = r.ItemDim1Code
        LEFT JOIN cdWarehouseDesc AS wd WITH (NOLOCK)
            ON wd.WarehouseCode = r.WarehouseCode
               AND wd.LangCode = 'TR'
        OUTER APPLY dbo.ai_fn_main_barcode(r.ItemTypeCode, r.ItemCode, r.ColorCode, r.ItemDim1Code) AS mb
        OUTER APPLY
    (
        SELECT Shelves = STRING_AGG(t.ShelfNo + ': ' + CONVERT(NVARCHAR(20), t.Quantity), ', ') WITHIN GROUP (ORDER BY t.Quantity DESC, t.ShelfNo)
        FROM
        (
            SELECT TOP (10) sh.ShelfNo, sh.Quantity
            FROM @Shelf AS sh
            WHERE sh.ItemCode = r.ItemCode
                  AND sh.ColorCode = r.ColorCode
                  AND sh.ItemDim1Code = r.ItemDim1Code
                  AND sh.WarehouseCode = r.WarehouseCode
            ORDER BY sh.Quantity DESC, sh.ShelfNo
        ) AS t
    ) AS sl
    ORDER BY r.ItemCode,
             r.ColorCode,
             dim.SortOrder,
             r.ItemDim1Code,
             r.WarehouseCode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
