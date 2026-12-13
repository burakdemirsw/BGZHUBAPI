-- Kayıtlı özel sorguyu (ai_custom_...) çalıştırır. Sayfalı. Başka SP çalıştıramaz.
-- @Name       : ai_list_custom_queries'ten gelen ad (ai_custom_ ön eki yazılmayabilir)
-- @Parameters : JSON nesnesi, örn. {"StartDate":"2026-12-01","ItemCode":"EH-6763"}; SP'de olmayan ad hata verir
CREATE OR ALTER PROCEDURE [dbo].[ai_run_custom_query]
    @Name NVARCHAR(100),
    @Parameters NVARCHAR(MAX) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Message NVARCHAR(2000), @ObjectId INT, @ProcName SYSNAME, @Sql NVARCHAR(MAX);

    SET @Name = LOWER(LTRIM(RTRIM(ISNULL(@Name, N''))) COLLATE Latin1_General_CI_AS);
    IF LEFT(@Name, 10) = N'ai_custom_'
        SET @Name = SUBSTRING(@Name, 11, 100);
    SET @ProcName = N'ai_custom_' + @Name;

    SELECT @ObjectId = p.object_id
    FROM sys.procedures AS p
    WHERE p.schema_id = SCHEMA_ID(N'dbo')
          AND p.name = @ProcName;

    IF @ObjectId IS NULL
    BEGIN
        SET @Message = N'Kayıtlı özel sorgu bulunamadı: ' + @Name;
        RAISERROR(@Message, 16, 1);
        RETURN;
    END;

    SET @Parameters = NULLIF(LTRIM(RTRIM(@Parameters)), N'');
    IF @Parameters IS NOT NULL AND (ISJSON(@Parameters) = 0 OR LEFT(@Parameters, 1) <> N'{')
    BEGIN
        RAISERROR(N'Parameters bir JSON nesnesi olmalı, örn. {"StartDate":"2026-12-01"}', 16, 1);
        RETURN;
    END;

    DECLARE @Values TABLE (Name NVARCHAR(128) COLLATE Latin1_General_CI_AS NOT NULL, Value NVARCHAR(255) NULL);
    IF @Parameters IS NOT NULL
        INSERT INTO @Values (Name, Value)
        SELECT REPLACE(j.[key], N'@', N''), LEFT(j.value, 255)
        FROM OPENJSON(@Parameters) AS j
        WHERE REPLACE(j.[key], N'@', N'') COLLATE Latin1_General_CI_AS NOT IN ( N'Page', N'PageSize' );

    SELECT @Message = STRING_AGG(v.Name, N', ')
    FROM @Values AS v
    WHERE NOT EXISTS (SELECT 1 FROM sys.parameters AS p
                      WHERE p.object_id = @ObjectId AND SUBSTRING(p.name, 2, 128) COLLATE Latin1_General_CI_AS = v.Name);
    IF @Message IS NOT NULL
    BEGIN
        SET @Message = N'Bu sorguda olmayan parametre: ' + @Message;
        RAISERROR(@Message, 16, 1);
        RETURN;
    END;

    -- Parametre adları SP'nin kendi tanımından alınır; değerler tırnaklanıp metin olarak geçer
    SELECT @Sql = STRING_AGG(CAST(p.name + N' = ' + CASE WHEN v.Value IS NULL THEN N'NULL' ELSE N'N''' + REPLACE(v.Value, N'''', N'''''') + N'''' END + N', ' AS NVARCHAR(MAX)), N'')
    FROM sys.parameters AS p
        INNER JOIN @Values AS v
            ON v.Name = SUBSTRING(p.name, 2, 128) COLLATE Latin1_General_CI_AS
    WHERE p.object_id = @ObjectId;

    SET @Sql = N'EXEC dbo.' + QUOTENAME(@ProcName) + N' ' + ISNULL(@Sql, N'') + N'@Page = @Page, @PageSize = @PageSize;';

    EXEC sys.sp_executesql @Sql, N'@Page NVARCHAR(10), @PageSize NVARCHAR(10)', @Page = @Page, @PageSize = @PageSize;
END;
GO
