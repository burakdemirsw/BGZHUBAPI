-- Ürün arama: ürün kodu, barkod ya da ürün adından kelimeler (hepsi geçmeli). Sayfalı. Zincirin başlangıcıdır.
-- Çıkan ItemCode: ai_get_product_variants, ai_get_variant_stock, ai_get_product_documents
--#tool search_product
--#description Ürün adı, ürün kodu ya da barkoddan ürün bulur. Ürün kodu bilinmiyorsa ilk adım budur. Çıkan ItemCode ile get_product_variants, get_variant_stock ve get_product_documents çağrılır.
--#param Search: Ürün adı, kodu ya da barkod; adın bir parçası yeter
--#returns ItemCode, ItemDescription, VariantCount:integer, ColorCount:integer, SizeCount:integer, StockQty:number, IsBlocked:boolean
CREATE OR ALTER PROCEDURE [dbo].[ai_search_product]
    @Search NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    DECLARE @Words TABLE (Word NVARCHAR(255) NOT NULL);
    INSERT INTO @Words (Word)
    SELECT DISTINCT value FROM STRING_SPLIT(@Search, ' ') WHERE value <> '';

    WITH Matched
    AS (SELECT i.ItemTypeCode,
               i.ItemCode,
               ItemDescription = ISNULL(d.ItemDescription, ''),
               i.IsBlocked,
               MatchOrder = CASE
                                WHEN i.ItemCode = @Search THEN 0
                                WHEN EXISTS (SELECT 1 FROM prItemBarcode AS b WITH (NOLOCK)
                                             WHERE b.Barcode = @Search AND b.ItemTypeCode = i.ItemTypeCode AND b.ItemCode = i.ItemCode) THEN 1
                                WHEN CHARINDEX(@Search, i.ItemCode) > 0 THEN 2
                                ELSE 3
                            END,
               i.CreatedDate
        FROM cdItem AS i WITH (NOLOCK)
            LEFT JOIN cdItemDesc AS d WITH (NOLOCK)
                ON d.ItemTypeCode = i.ItemTypeCode
                   AND d.ItemCode = i.ItemCode
                   AND d.LangCode = 'TR'
        WHERE i.ItemTypeCode = 1
              AND (
                      CHARINDEX(@Search, i.ItemCode) > 0
                      OR EXISTS (SELECT 1 FROM prItemBarcode AS b WITH (NOLOCK)
                                 WHERE b.Barcode = @Search AND b.ItemTypeCode = i.ItemTypeCode AND b.ItemCode = i.ItemCode)
                      OR NOT EXISTS (SELECT 1 FROM @Words AS w
                                     WHERE CHARINDEX(w.Word COLLATE Latin1_General_CI_AI, ISNULL(d.ItemDescription, '') COLLATE Latin1_General_CI_AI) = 0)
                  )),
         Paged
    AS (SELECT m.*,
               TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
        FROM Matched AS m
        ORDER BY m.MatchOrder,
                 m.CreatedDate DESC,
                 m.ItemCode
        OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY)
    SELECT p.ItemCode,
           p.ItemDescription,
           v.VariantCount,
           v.ColorCount,
           v.SizeCount,
           StockQty = ISNULL(s.StockQty, 0),
           p.IsBlocked,
           p.TotalCount,
           p.TotalPages
    FROM Paged AS p
        OUTER APPLY
    (
        SELECT VariantCount = COUNT(*),
               ColorCount = COUNT(DISTINCT iv.ColorCode),
               SizeCount = COUNT(DISTINCT iv.ItemDim1Code)
        FROM prItemVariant AS iv WITH (NOLOCK)
        WHERE iv.ItemTypeCode = p.ItemTypeCode
              AND iv.ItemCode = p.ItemCode
    ) AS v
        OUTER APPLY
    (
        SELECT StockQty = SUM(st.In_Qty1 - st.Out_Qty1)
        FROM trStock AS st WITH (NOLOCK)
        WHERE st.ItemTypeCode = p.ItemTypeCode
              AND st.ItemCode = p.ItemCode
    ) AS s
    ORDER BY p.MatchOrder,
             p.CreatedDate DESC,
             p.ItemCode;
END;
GO
