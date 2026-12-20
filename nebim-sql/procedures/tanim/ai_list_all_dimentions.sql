-- Beden listesi. Sayfalı. Çıkan ItemDim1Code stok ve varyant SP'lerinde filtredir.
--#tool list_all_dimentions
--#description Beden tanımlarının listesi.
--#returns ItemDim1Code
CREATE OR ALTER PROCEDURE [dbo].[ai_list_all_dimentions]
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               ItemDim1Code
        FROM cdItemDim1 WITH (NOLOCK))
    SELECT r.*,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.ItemDim1Code
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
