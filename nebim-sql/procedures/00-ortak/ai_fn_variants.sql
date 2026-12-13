-- Bağlantının çekirdeği: ürün kodu ve / veya barkoddan varyantları (ürün + renk + beden) bulur.
-- Stok, raf, sipariş, irsaliye ve fatura satırları aynı anahtarla (ItemTypeCode, ItemCode, ColorCode, ItemDim1Code) bağlanır.
--   @ItemCode / @Barcode : en az biri gerekir; ikisi de boşsa satır dönmez. Barkodun tipi fark etmez (EAN13, TRD, HB).
--   @ColorCode           : renk kodu ya da renk adı (535 ya da Siyah)
--   @ItemDim1Code        : beden (S, M, 38)
CREATE OR ALTER FUNCTION [dbo].[ai_fn_variants]
(
    @ItemCode NVARCHAR(255),
    @Barcode NVARCHAR(255),
    @ColorCode NVARCHAR(255),
    @ItemDim1Code NVARCHAR(255)
)
RETURNS TABLE
AS
RETURN
(
    SELECT DISTINCT
           v.ItemTypeCode,
           v.ItemCode,
           v.ColorCode,
           v.ItemDim1Code
    FROM prItemVariant AS v WITH (NOLOCK)
        LEFT JOIN cdColorDesc AS cd WITH (NOLOCK)
            ON cd.ColorCode = v.ColorCode
               AND cd.LangCode = 'TR'
    WHERE v.ItemTypeCode = 1
          AND (NULLIF(@ItemCode, '') IS NOT NULL OR NULLIF(@Barcode, '') IS NOT NULL)
          AND (NULLIF(@ItemCode, '') IS NULL OR v.ItemCode = @ItemCode)
          AND (
                  NULLIF(@Barcode, '') IS NULL
                  OR EXISTS
                  (
                      SELECT 1
                      FROM prItemBarcode AS b WITH (NOLOCK)
                      WHERE b.Barcode = @Barcode
                            AND b.ItemTypeCode = v.ItemTypeCode
                            AND b.ItemCode = v.ItemCode
                            AND b.ColorCode = v.ColorCode
                            AND b.ItemDim1Code = v.ItemDim1Code
                  )
              )
          AND (NULLIF(@ColorCode, '') IS NULL OR v.ColorCode = @ColorCode OR cd.ColorDescription = @ColorCode)
          AND (NULLIF(@ItemDim1Code, '') IS NULL OR v.ItemDim1Code = @ItemDim1Code)
);
GO
