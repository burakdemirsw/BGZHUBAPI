-- Ürünün barkodları (renk ve beden bazında). @BarcodeTypeCode boşsa bütün tipler gelir. Sayfalı.
--#tool gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode
--#description Ürünün bütün renk ve bedenlerinin barkodları.
--#param ItemCode: Ürün kodu, örn. ABC-1234
--#param BarcodeTypeCode: Barkod tipi; boşsa bütün tipler. Tipler: list_all_barcode_types
--#returns ItemCode, ColorCode, ItemDim1Code, Barcode, BarcodeTypeCode
CREATE OR ALTER PROCEDURE [dbo].[ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode]
    @ItemCode NVARCHAR(255),
    @BarcodeTypeCode NVARCHAR(255) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SET @BarcodeTypeCode = NULLIF(@BarcodeTypeCode, '');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT b.ItemCode,
           b.ColorCode,
           b.ItemDim1Code,
           b.Barcode,
           b.BarcodeTypeCode,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM prItemBarcode AS b WITH (NOLOCK)
    WHERE b.ItemCode = @ItemCode
          AND (@BarcodeTypeCode IS NULL OR b.BarcodeTypeCode = @BarcodeTypeCode)
    ORDER BY b.ColorCode,
             b.ItemDim1Code,
             b.BarcodeTypeCode,
             b.Barcode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
