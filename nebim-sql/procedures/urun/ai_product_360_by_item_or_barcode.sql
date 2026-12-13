-- Ürün kodu ya da barkoddan ürün özeti: ad, fotoğraf, toplam stok, depo sayısı (tek kayıt).
CREATE OR ALTER PROCEDURE [dbo].[ai_product_360_by_item_or_barcode]
    @warehouseCode NVARCHAR(255),
    @itemCode NVARCHAR(255),
    @barcode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    WITH Resolved
    AS (SELECT ItemCode = COALESCE(NULLIF(@itemCode, ''),
                          (
                              SELECT TOP 1
                                  pib.ItemCode
                              FROM prItemBarcode pib
                              WHERE pib.Barcode = @barcode
                          )),
               ColorCode =
               (
                   SELECT TOP 1
                       pib.ColorCode
                   FROM prItemBarcode pib
                   WHERE pib.Barcode = @barcode
               ),
               ItemDim1Code =
               (
                   SELECT TOP 1
                       pib.ItemDim1Code
                   FROM prItemBarcode pib
                   WHERE pib.Barcode = @barcode
               )
       ),
         Base
    AS (SELECT TOP 1
            ItemCode,
            ColorCode = ISNULL(ColorCode, ''),
            ItemDim1Code = ISNULL(ItemDim1Code, '')
        FROM Resolved
        WHERE ItemCode IS NOT NULL
       )
    SELECT TOP 1
           b.ItemCode,
           InputBarcode = @barcode,
           ProductDescription =
           (
               SELECT TOP 1
                   d.ItemDescription
               FROM cdItemDesc d
               WHERE d.ItemCode = b.ItemCode
                     AND d.LangCode = 'TR'
           ),
           ProductPhotoUrl =
           (
               SELECT TOP 1
                   dbo.GetProductPhotoUrl(pib.Barcode)
               FROM prItemBarcode pib
               WHERE pib.ItemCode = b.ItemCode
               ORDER BY pib.Barcode DESC
           ),
           TotalQty = CAST(ISNULL(
                           (
                               SELECT SUM(ISNULL(s.In_Qty1, 0) - ISNULL(s.Out_Qty1, 0))
                               FROM trStock s
                               WHERE s.ItemCode = b.ItemCode
                                     AND (
                                             @warehouseCode IS NULL
                                             OR @warehouseCode = ''
                                             OR s.WarehouseCode = @warehouseCode
                                         )
                           ),
                           0
                                 ) AS DECIMAL(18, 2)),
           WarehouseCount = ISNULL(
                            (
                                SELECT COUNT(DISTINCT s.WarehouseCode)
                                FROM trStock s
                                WHERE s.ItemCode = b.ItemCode
                                      AND (
                                              @warehouseCode IS NULL
                                              OR @warehouseCode = ''
                                              OR s.WarehouseCode = @warehouseCode
                                          )
                            ),
                            0
                                  )
    FROM Base b;
END
GO
