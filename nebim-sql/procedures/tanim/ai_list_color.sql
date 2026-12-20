-- Renk listesi (kod + ad). Sayfalı. Çıkan ColorCode stok ve varyant SP'lerinde filtredir.
--#tool list_color
--#description Renk kodları ve adları.
--#returns ColorCode, ColorDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_list_color]
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               ColorCode,
               ColorDescription
        FROM cdColorDesc WITH (NOLOCK)
        WHERE LangCode = 'TR')
    SELECT r.*,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.ColorDescription,
             r.ColorCode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
