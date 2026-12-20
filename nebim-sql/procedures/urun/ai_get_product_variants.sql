-- Ürünün varyantları: renk + beden, ana barkod, diğer barkodlar, depo stoğu (Nebim) ve raf stoğu. Sayfalı.
-- Ürün kodu ya da barkoddan biri gerekir. @ColorCode renk kodu ya da adı olabilir. @OnlyInStock = 1: yalnız stokta olanlar.
-- Çıkan ItemCode + ColorCode + ItemDim1Code / Barcode: ai_get_variant_stock, ai_get_stock_movements, ai_get_product_documents
-- Raf takibi olmayan müşteride raf kolonları boş gelir.
--#tool get_product_variants
--#description Ürünün renk ve beden varyantları: barkod ve stok adediyle. Ürün kodu ya da barkoddan biri gerekir. Depo ve raf kırılımı: get_variant_stock.
--#param ItemCode: Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu
--#param Barcode: Barkod (her tip olur). ItemCode ya da Barcode zorunlu
--#param ColorCode: Renk kodu ya da adı, örn. 535 ya da Siyah
--#param ItemDim1Code: Beden, örn. S, M, 38
--#param OnlyInStock bool: Yalnız stoğu olanlar için true
--#returns ItemCode, ItemDescription, ColorCode, ColorDescription, ItemDim1Code, Barcode, OtherBarcodes, StockQty:number, ShelfQty:number, TotalStockQty:number, TotalShelfQty:number
CREATE OR ALTER PROCEDURE [dbo].[ai_get_product_variants]
    @ItemCode NVARCHAR(255) = NULL,
    @Barcode NVARCHAR(255) = NULL,
    @ColorCode NVARCHAR(255) = NULL,
    @ItemDim1Code NVARCHAR(255) = NULL,
    @OnlyInStock NVARCHAR(10) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- '1' ve 'true' dışındaki değer (boş, 0, false) "hepsi" sayılır
    SET @OnlyInStock = CASE WHEN LOWER(@OnlyInStock) IN ('1', 'true') THEN '1' END;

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
        ShelfQty FLOAT NOT NULL
    );

--#if AllProductStock
    INSERT INTO @Shelf (ItemCode, ColorCode, ItemDim1Code, ShelfQty)
    SELECT v.ItemCode, v.ColorCode, v.ItemDim1Code, SUM(a.Quantity)
    FROM @Variants AS v
        INNER JOIN AllProductStock AS a
            ON a.ItemCode = v.ItemCode
               AND a.ColorCode = v.ColorCode
               AND a.ItemDim1Code = v.ItemDim1Code
    GROUP BY v.ItemCode, v.ColorCode, v.ItemDim1Code
    OPTION (RECOMPILE);
--#end

    WITH Result
    AS (SELECT v.ItemTypeCode,
               v.ItemCode,
               v.ColorCode,
               v.ItemDim1Code,
               StockQty = ISNULL(s.StockQty, 0),
               ShelfQty = ISNULL(sh.ShelfQty, 0)
        FROM @Variants AS v
            OUTER APPLY
        (
            SELECT StockQty = SUM(st.In_Qty1 - st.Out_Qty1)
            FROM trStock AS st WITH (NOLOCK)
            WHERE st.ItemTypeCode = v.ItemTypeCode
                  AND st.ItemCode = v.ItemCode
                  AND st.ColorCode = v.ColorCode
                  AND st.ItemDim1Code = v.ItemDim1Code
        ) AS s
            LEFT JOIN @Shelf AS sh
                ON sh.ItemCode = v.ItemCode
                   AND sh.ColorCode = v.ColorCode
                   AND sh.ItemDim1Code = v.ItemDim1Code)
    SELECT r.ItemCode,
           id.ItemDescription,
           r.ColorCode,
           cd.ColorDescription,
           r.ItemDim1Code,
           mb.Barcode,
           OtherBarcodes = ob.OtherBarcodes,
           r.StockQty,
--#if AllProductStock
           r.ShelfQty,
--#else
--@            ShelfQty = CAST(NULL AS FLOAT),
--#end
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
        OUTER APPLY dbo.ai_fn_main_barcode(r.ItemTypeCode, r.ItemCode, r.ColorCode, r.ItemDim1Code) AS mb
        OUTER APPLY
    (
        SELECT OtherBarcodes = STRING_AGG(b.BarcodeTypeCode + ': ' + b.Barcode, ', ')
        FROM prItemBarcode AS b WITH (NOLOCK)
        WHERE b.ItemTypeCode = r.ItemTypeCode
              AND b.ItemCode = r.ItemCode
              AND b.ColorCode = r.ColorCode
              AND b.ItemDim1Code = r.ItemDim1Code
              AND b.Barcode <> ISNULL(mb.Barcode, '')
    ) AS ob
    WHERE (@OnlyInStock IS NULL OR r.StockQty > 0)
    ORDER BY r.ItemCode,
             r.ColorCode,
             dim.SortOrder,
             r.ItemDim1Code
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
