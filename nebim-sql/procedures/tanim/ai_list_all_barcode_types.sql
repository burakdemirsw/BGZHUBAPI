-- Barkod tipleri (EAN13, TRD, HB...). Sayfalı.
--#tool list_all_barcode_types
--#description Barkod tiplerinin listesi.
--#returns BarcodeTypeCode
CREATE OR ALTER PROCEDURE [dbo].[ai_list_all_barcode_types]
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               BarcodeTypeCode
        FROM cdBarcodeTypeDesc WITH (NOLOCK))
    SELECT r.*,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.BarcodeTypeCode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
