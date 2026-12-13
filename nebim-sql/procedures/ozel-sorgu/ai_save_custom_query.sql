-- Özel sorguyu veritabanına kalıcı SP olarak basar (CREATE OR ALTER). Bu bir yazma işlemidir: yalnız yeni nesne açar,
-- Nebim verisini değiştirmez.
--
-- Oluşturduğu nesneler (yalnız ai_custom_ ön ekiyle; başka SP'ye dokunamaz):
--   dbo.ai_custom_fn_<ad> : sorgunun kendisi, satır içi tablo fonksiyonu
--   dbo.ai_custom_<ad>    : sayfalı SP (@Page, @PageSize, TotalCount, TotalPages); fonksiyonu okur
--
-- Güvenlik:
--   1) Sorgu satır içi tablo fonksiyonu olarak oluşturulur; SQL Server orada tek SELECT'e izin verir,
--      INSERT / UPDATE / DELETE / EXEC / DDL'i kendisi reddeder.
--   2) Uzak / dosya kaynakları, sistem nesneleri, yorum ve ; kabul edilmez.
--   3) Başka veritabanı / sunucu ile dbo.ai_fn_blocked_objects'teki tablolar (parola, API anahtarı, token, kart no) okunamaz.
--   Denetimlerden biri geçmezse işlem geri alınır, hiçbir nesne kalmaz.
--
-- @Name       : küçük harf, rakam ve _ (örn. en_cok_satan_urunler)
-- @SqlText    : tek SELECT (WITH olabilir), ORDER BY'sız. Parametreler @Ad diye geçer, hepsi metindir (NVARCHAR(255)), boşsa NULL'dır.
-- @Parameters : virgülle parametre adları (örn. StartDate,ItemCode)
-- @OrderBy    : sonuç kolonu, isteğe bağlı DESC (örn. SatisAdedi DESC); boşsa ilk kolon
-- @Replace    : aynı adda sorgu varsa üzerine yazmak için 1
-- Sonraki adım: ai_run_custom_query. Kolon adları için: ai_describe_tables. Kayıtlı sorgular: ai_list_custom_queries
CREATE OR ALTER PROCEDURE [dbo].[ai_save_custom_query]
    @Name NVARCHAR(100),
    @Description NVARCHAR(1000),
    @SqlText NVARCHAR(MAX),
    @Parameters NVARCHAR(1000) = NULL,
    @OrderBy NVARCHAR(200) = NULL,
    @Replace NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Error NVARCHAR(2000), @NewLine NCHAR(2) = NCHAR(13) + NCHAR(10);

    -- ── Ad ──
    SET @Name = LOWER(LTRIM(RTRIM(ISNULL(@Name, N''))) COLLATE Latin1_General_CI_AS);
    IF LEFT(@Name, 10) = N'ai_custom_'
        SET @Name = SUBSTRING(@Name, 11, 100);

    DECLARE @ProcName SYSNAME = N'ai_custom_' + @Name,
            @FnName SYSNAME = N'ai_custom_fn_' + @Name;

    IF LEN(@Name) NOT BETWEEN 3 AND 60
       OR @Name COLLATE Latin1_General_BIN LIKE N'%[^a-z0-9_]%'
       OR @Name COLLATE Latin1_General_BIN NOT LIKE N'[a-z]%'
       OR LEFT(@Name, 3) = N'fn_'
        SET @Error = N'Ad 3-60 karakter olmalı, harfle başlamalı; yalnız küçük İngilizce harf, rakam ve _ kullanılabilir (fn_ ile başlayamaz).';

    IF @Error IS NULL AND LEN(LTRIM(RTRIM(ISNULL(@Description, N'')))) < 10
        SET @Error = N'Açıklama zorunludur: sorgunun ne döndürdüğü en az 10 karakterle yazılmalı.';

    IF @Error IS NULL
       AND OBJECT_ID(N'dbo.' + QUOTENAME(@ProcName)) IS NOT NULL
       AND ISNULL(LOWER(@Replace), N'') NOT IN ( N'1', N'true' )
        SET @Error = N'Bu adda kayıtlı bir sorgu var. Üzerine yazmak için Replace = 1 gönderin ya da başka ad verin.';

    -- ── Sorgu metni ──
    SET @SqlText = LTRIM(RTRIM(REPLACE(REPLACE(ISNULL(@SqlText, N''), NCHAR(13), N' '), NCHAR(9), N' ')));
    WHILE LEN(@SqlText) > 0 AND RIGHT(@SqlText, 1) IN ( N';', N' ', NCHAR(10) )
        SET @SqlText = LEFT(@SqlText, LEN(@SqlText + N'.') - 2);
    WHILE LEFT(@SqlText, 1) IN ( N' ', NCHAR(10) ) AND LEN(@SqlText) > 0
        SET @SqlText = SUBSTRING(@SqlText, 2, LEN(@SqlText + N'.'));

    -- Ayraç ve boşluklar atılır: [sys] . [sql_logins] ile sys.sql_logins aynı yakalanır
    DECLARE @Compact NVARCHAR(MAX) = LOWER(
        REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@SqlText, N'[', N''), N']', N''), N'"', N''), N' ', N''), NCHAR(10), N'')
        COLLATE Latin1_General_CI_AS);

    IF @Error IS NULL
        SET @Error = CASE
                         WHEN LEN(@SqlText) = 0 THEN N'Sorgu metni boş.'
                         WHEN LEN(@SqlText) > 20000 THEN N'Sorgu en fazla 20.000 karakter olabilir.'
                         WHEN @Compact NOT LIKE N'select%' AND @Compact NOT LIKE N'with%' THEN N'Sorgu SELECT ya da WITH ile başlamalı.'
                         -- Görünmeyen boşluk / denetim karakterleri aşağıdaki denetimleri atlatmasın
                         WHEN @SqlText COLLATE Latin1_General_BIN2 LIKE N'%[' + NCHAR(1) + N'-' + NCHAR(9) + NCHAR(11) + N'-' + NCHAR(31)
                              + NCHAR(127) + N'-' + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8207) + NCHAR(8232) + N'-'
                              + NCHAR(8239) + NCHAR(8287) + N'-' + NCHAR(8303) + NCHAR(12288) + NCHAR(65279) + N']%'
                              THEN N'Sorguda görünmeyen özel karakter var; yalnız normal boşluk kullanın.'
                         WHEN @Compact LIKE N'%;%' THEN N'Tek sorgu yazılmalı; ; kullanılamaz.'
                         WHEN @Compact LIKE N'%--%' OR @Compact LIKE N'%/*%' THEN N'Sorguda yorum kullanılamaz.'
                         WHEN @Compact LIKE N'%openrowset%' OR @Compact LIKE N'%openquery%' OR @Compact LIKE N'%opendatasource%'
                              OR @Compact LIKE N'%openxml%' THEN N'Uzak ya da dosya kaynağı okunamaz.'
                         WHEN @Compact LIKE N'%sys.%' OR @Compact LIKE N'%information[_]schema%' OR @Compact LIKE N'%xp[_]%'
                              OR @Compact LIKE N'%fn[_]%' OR @Compact LIKE N'%::%' OR @Compact LIKE N'%object[_]definition%'
                              OR @Compact LIKE N'%decryptby%' OR @Compact LIKE N'%certprivatekey%'
                              -- Şema adı yazılmadan okunabilen eski sistem görünümleri (sysobjects, syslogins, sysprocesses ...)
                              OR EXISTS (SELECT 1 FROM sys.all_views AS v
                                         WHERE v.schema_id = SCHEMA_ID(N'sys') AND v.name LIKE N'sys%' AND CHARINDEX(v.name, @Compact) > 0)
                              THEN N'Sistem nesneleri okunamaz. Tablo ve kolon adları için describe_tables aracını kullanın.'
                         WHEN @Compact LIKE N'%tablock%' OR @Compact LIKE N'%xlock%' OR @Compact LIKE N'%updlock%'
                              OR @Compact LIKE N'%holdlock%' OR @Compact LIKE N'%paglock%' OR @Compact LIKE N'%rowlock%'
                              OR @Compact LIKE N'%serializable%' OR @Compact LIKE N'%repeatableread%'
                              THEN N'Kilit ipucu (TABLOCK, UPDLOCK, HOLDLOCK ...) kullanılamaz.'
                     END;

    -- ── Parametreler ──
    DECLARE @Params TABLE (SortOrder INT IDENTITY(1, 1) PRIMARY KEY, Name NVARCHAR(128) COLLATE Latin1_General_CI_AS NOT NULL);
    INSERT INTO @Params (Name)
    SELECT REPLACE(LTRIM(RTRIM(value)), N'@', N'')
    FROM STRING_SPLIT(ISNULL(@Parameters, N''), N',')
    WHERE LTRIM(RTRIM(value)) <> N'';

    IF @Error IS NULL
       AND (
               EXISTS (SELECT 1 FROM @Params
                       WHERE LEN(Name) NOT BETWEEN 1 AND 50
                             OR Name COLLATE Latin1_General_BIN LIKE N'%[^A-Za-z0-9_]%'
                             OR Name COLLATE Latin1_General_BIN NOT LIKE N'[A-Za-z]%'
                             OR Name IN ( N'Page', N'PageSize', N'Skip', N'Take' ))
               OR (SELECT COUNT(*) FROM @Params) > 20
               OR EXISTS (SELECT 1 FROM @Params GROUP BY Name HAVING COUNT(*) > 1)
           )
        SET @Error = N'Parametre adları virgülle ayrılmalı; harfle başlamalı, yalnız İngilizce harf, rakam ve _ içermeli, tekrar etmemeli. Page, PageSize, Skip, Take kullanılamaz.';

    IF @Error IS NOT NULL
    BEGIN
        SELECT Success = CAST(0 AS BIT), ProcedureName = CAST(NULL AS NVARCHAR(128)), Message = @Error,
               ResultColumns = CAST(NULL AS NVARCHAR(MAX)), Parameters = @Parameters;
        RETURN;
    END;

    DECLARE @FnParams NVARCHAR(MAX), @ProcParams NVARCHAR(MAX), @CallArgs NVARCHAR(MAX), @Sql NVARCHAR(MAX);
    SELECT @FnParams = STRING_AGG(CAST(N'@' + Name + N' NVARCHAR(255)' AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY SortOrder),
           @ProcParams = STRING_AGG(CAST(N'    @' + Name + N' NVARCHAR(255) = NULL,' + @NewLine AS NVARCHAR(MAX)), N'') WITHIN GROUP (ORDER BY SortOrder),
           @CallArgs = STRING_AGG(CAST(N'NULLIF(@' + Name + N', N'''')' AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY SortOrder)
    FROM @Params;

    DECLARE @OwnTran BIT = CASE WHEN @@TRANCOUNT = 0 THEN 1 ELSE 0 END, @Columns NVARCHAR(MAX);

    BEGIN TRY
        IF @OwnTran = 1
            BEGIN TRANSACTION;

        -- ── 1) Sorgu: satır içi tablo fonksiyonu (motor yalnız tek SELECT kabul eder) ──
        SET @Sql = N'CREATE OR ALTER FUNCTION dbo.' + QUOTENAME(@FnName) + N' (' + ISNULL(@FnParams, N'') + N')' + @NewLine
                   + N'RETURNS TABLE' + @NewLine + N'AS' + @NewLine + N'RETURN' + @NewLine + N'(' + @NewLine
                   + @SqlText + @NewLine + N');';
        EXEC sys.sp_executesql @Sql;

        IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'dbo.' + QUOTENAME(@FnName)) AND type = 'IF')
            THROW 50000, N'Sorgu yalnız okuma yapan tek bir SELECT olmalı.', 1;

        -- ── 2) Okunan nesneler ──
        DECLARE @Refs TABLE (ServerName SYSNAME NULL, DatabaseName SYSNAME NULL, SchemaName SYSNAME NULL, EntityName SYSNAME NULL, EntityId INT NULL);
        INSERT INTO @Refs (ServerName, DatabaseName, SchemaName, EntityName, EntityId)
        SELECT DISTINCT d.referenced_server_name, d.referenced_database_name, d.referenced_schema_name, d.referenced_entity_name,
               COALESCE(d.referenced_id, OBJECT_ID(ISNULL(QUOTENAME(d.referenced_schema_name) + N'.', N'') + QUOTENAME(d.referenced_entity_name)))
        FROM sys.sql_expression_dependencies AS d
        WHERE d.referencing_id = OBJECT_ID(N'dbo.' + QUOTENAME(@FnName));

        IF EXISTS (SELECT 1 FROM @Refs WHERE ServerName IS NOT NULL OR DatabaseName IS NOT NULL)
            THROW 50000, N'Yalnız bu veritabanının tabloları okunabilir; tablo adı veritabanı / sunucu adıyla yazılamaz.', 1;

        DECLARE @Blocked NVARCHAR(MAX);
        SELECT @Blocked = STRING_AGG(r.EntityName, N', ')
        FROM @Refs AS r
        WHERE r.EntityId IN (SELECT b.object_id FROM dbo.ai_fn_blocked_objects() AS b)
              OR NOT EXISTS (SELECT 1 FROM sys.objects AS o WHERE o.object_id = r.EntityId AND o.is_ms_shipped = 0 AND o.type IN ( 'U', 'V', 'IF', 'TF', 'FN' ));

        IF @Blocked IS NOT NULL
        BEGIN
            SET @Error = N'Şu nesneler özel sorguda okunamaz (yok ya da parola / anahtar gibi gizli bilgi içeriyor): ' + @Blocked;
            THROW 50000, @Error, 1;
        END;

        -- ── 3) Sıralama kolonu ──
        DECLARE @OrderColumn SYSNAME, @OrderDirection NVARCHAR(5) = N'';
        SET @OrderBy = LTRIM(RTRIM(REPLACE(REPLACE(ISNULL(@OrderBy, N''), N'[', N''), N']', N'')));
        IF UPPER(RIGHT(@OrderBy, 5)) = N' DESC'
            SELECT @OrderDirection = N' DESC', @OrderBy = RTRIM(LEFT(@OrderBy, LEN(@OrderBy) - 5));
        ELSE IF UPPER(RIGHT(@OrderBy, 4)) = N' ASC'
            SET @OrderBy = RTRIM(LEFT(@OrderBy, LEN(@OrderBy) - 4));

        SELECT TOP (1) @OrderColumn = c.name
        FROM sys.columns AS c
        WHERE c.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(@FnName))
              AND (@OrderBy = N'' OR c.name = @OrderBy)
        ORDER BY c.column_id;

        IF @OrderColumn IS NULL
            THROW 50000, N'OrderBy, sorgunun döndürdüğü tek bir kolonun adı olmalı (isteğe bağlı DESC).', 1;

        IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.' + QUOTENAME(@FnName)) AND name IN ( N'TotalCount', N'TotalPages' ))
            THROW 50000, N'TotalCount ve TotalPages kolon adları sayfalamaya ayrılmıştır; başka ad verin.', 1;

        -- ── 4) Sayfalı SP ──
        SET @Sql = N'-- Özel sorgu: ai_save_custom_query ile oluşturuldu. Elle düzenlemek yerine aynı adla yeniden kaydedin.' + @NewLine
                   + N'CREATE OR ALTER PROCEDURE dbo.' + QUOTENAME(@ProcName) + @NewLine
                   + ISNULL(@ProcParams, N'')
                   + N'    @Page NVARCHAR(10) = NULL,' + @NewLine
                   + N'    @PageSize NVARCHAR(10) = NULL' + @NewLine
                   + N'AS' + @NewLine + N'BEGIN' + @NewLine
                   + N'    SET NOCOUNT ON;' + @NewLine
                   + N'    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;' + @NewLine
                   + N'    SET LOCK_TIMEOUT 10000;' + @NewLine + @NewLine
                   + N'    DECLARE @Skip INT, @Take INT;' + @NewLine
                   + N'    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);' + @NewLine + @NewLine
                   + N'    SELECT q.*,' + @NewLine
                   + N'           TotalCount = COUNT(*) OVER (),' + @NewLine
                   + N'           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)' + @NewLine
                   + N'    FROM dbo.' + QUOTENAME(@FnName) + N'(' + ISNULL(@CallArgs, N'') + N') AS q' + @NewLine
                   + N'    ORDER BY q.' + QUOTENAME(@OrderColumn) + @OrderDirection + @NewLine
                   + N'    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY' + @NewLine
                   + N'    OPTION (RECOMPILE, MAXDOP 2);' + @NewLine
                   + N'END;';
        EXEC sys.sp_executesql @Sql;

        -- ── 5) Açıklama: SP'nin özelliği olarak saklanır (ayrı tablo açılmaz) ──
        SET @Description = LTRIM(RTRIM(@Description));
        IF EXISTS (SELECT 1 FROM sys.extended_properties
                   WHERE class = 1 AND major_id = OBJECT_ID(N'dbo.' + QUOTENAME(@ProcName)) AND minor_id = 0 AND name = N'ai_description')
            EXEC sys.sp_updateextendedproperty @name = N'ai_description', @value = @Description,
                 @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'PROCEDURE', @level1name = @ProcName;
        ELSE
            EXEC sys.sp_addextendedproperty @name = N'ai_description', @value = @Description,
                 @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'PROCEDURE', @level1name = @ProcName;

        SELECT @Columns = STRING_AGG(CAST(c.name AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY c.column_id)
        FROM sys.columns AS c
        WHERE c.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(@FnName));

        IF @OwnTran = 1
            COMMIT TRANSACTION;

        SELECT Success = CAST(1 AS BIT),
               ProcedureName = @ProcName,
               Message = N'Sorgu kaydedildi. Çalıştırmak için run_custom_query aracını Name = ' + @Name + N' ile çağırın.',
               ResultColumns = @Columns,
               Parameters = (SELECT STRING_AGG(Name, N', ') WITHIN GROUP (ORDER BY SortOrder) FROM @Params);
    END TRY
    BEGIN CATCH
        SET @Error = ERROR_MESSAGE();

        IF @OwnTran = 1 AND XACT_STATE() <> 0
            ROLLBACK TRANSACTION;
        ELSE IF @OwnTran = 0
            -- Dıştaki işlem geri almaya karar versin: yarım nesne kalmasın
            THROW;

        SELECT Success = CAST(0 AS BIT), ProcedureName = CAST(NULL AS NVARCHAR(128)), Message = @Error,
               ResultColumns = CAST(NULL AS NVARCHAR(MAX)), Parameters = @Parameters;
    END CATCH;
END;
GO
