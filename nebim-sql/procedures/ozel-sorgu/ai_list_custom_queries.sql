-- Kayıtlı özel sorgular: ad, açıklama, parametreler, dönen kolonlar. Sayfalı.
-- Çıkan Name: ai_run_custom_query
CREATE OR ALTER PROCEDURE [dbo].[ai_list_custom_queries]
    @Search NVARCHAR(255) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT p.object_id,
               Name = SUBSTRING(p.name, 11, 128),
               Description = CONVERT(NVARCHAR(1000), ep.value),
               UpdatedDate = p.modify_date
        FROM sys.procedures AS p
            LEFT JOIN sys.extended_properties AS ep
                ON ep.class = 1
                   AND ep.major_id = p.object_id
                   AND ep.minor_id = 0
                   AND ep.name = N'ai_description'
        WHERE p.schema_id = SCHEMA_ID(N'dbo')
              AND p.name LIKE N'ai[_]custom[_]%')
    SELECT r.Name,
           r.Description,
           Parameters = pr.Parameters,
           ResultColumns = cl.ResultColumns,
           r.UpdatedDate,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
        OUTER APPLY
    (
        SELECT Parameters = STRING_AGG(SUBSTRING(sp.name, 2, 128), N', ') WITHIN GROUP (ORDER BY sp.parameter_id)
        FROM sys.parameters AS sp
        WHERE sp.object_id = r.object_id
              AND sp.name NOT IN ( N'@Page', N'@PageSize' )
    ) AS pr
        OUTER APPLY
    (
        SELECT ResultColumns = STRING_AGG(CAST(c.name AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY c.column_id)
        FROM sys.columns AS c
        WHERE c.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(N'ai_custom_fn_' + r.Name))
    ) AS cl
    WHERE (
              @Search IS NULL
              OR CHARINDEX(@Search, r.Name) > 0
              OR CHARINDEX(@Search COLLATE Latin1_General_CI_AI, r.Description COLLATE Latin1_General_CI_AI) > 0
          )
    ORDER BY r.Name
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
