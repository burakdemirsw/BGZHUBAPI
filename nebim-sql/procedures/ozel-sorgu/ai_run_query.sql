-- AI'ın yazdığı tek SELECT'i çalıştırır. Sayfalı. Veritabanında iz bırakmaz: sorgu geçici bir fonksiyona konur, çalışır ve
-- fonksiyon hemen silinir. Kayıt istenirse sorgunun metni BgzHub'da (dbo.NebimCustomQueries) durur, burada değil.
--
-- Geçici nesne: dbo.ai_tmp_<32 karakter>. Bağlantı yarıda koparsa silinemeden kalabilir; sonraki çağrı yarım saatten eski
-- olanları temizler.
--
-- Güvenlik:
--   1) Sorgu satır içi tablo fonksiyonu olarak oluşturulur; SQL Server orada tek SELECT'e izin verir,
--      INSERT / UPDATE / DELETE / EXEC / DDL'i kendisi reddeder.
--   2) Uzak / dosya kaynakları, sistem nesneleri, yorum ve ; kabul edilmez.
--   3) Başka veritabanı / sunucu ile dbo.ai_fn_blocked_objects'teki tablolar (parola, API anahtarı, token, kart no) okunamaz.
--   Denetim geçmezse sorgu çalışmaz; neden, hata mesajı olarak döner.
--
-- @SqlText    : tek SELECT (WITH olabilir), ORDER BY'sız. Parametreler @Ad diye geçer, hepsi metindir (NVARCHAR(255)), boşsa NULL'dır.
-- @Parameters : sorgudaki parametreler ve değerleri, JSON nesnesi, örn. {"StartDate":"2026-12-01","ItemCode":"EH-6763"}
-- @OrderBy    : sonuç kolonları, virgülle; her birine DESC / ASC eklenebilir (örn. IptalTarihi DESC, SiparisNo); boşsa ilk kolon
-- @CheckOnly  : 1 ise sorgu çalışmaz, yalnız denetlenir; dönen kolon ve parametre adları tek satırda gelir
-- Kolon adları için: ai_describe_tables
CREATE OR ALTER PROCEDURE [dbo].[ai_run_query]
    @SqlText NVARCHAR(MAX),
    @Parameters NVARCHAR(MAX) = NULL,
    @OrderBy NVARCHAR(200) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL,
    @CheckOnly NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;
    SET LOCK_TIMEOUT 10000;

    DECLARE @Error NVARCHAR(2000), @Sql NVARCHAR(MAX), @NewLine NCHAR(2) = NCHAR(13) + NCHAR(10);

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
    IF @Error IS NOT NULL
        THROW 50000, @Error, 1;

    -- ── Parametreler: adlar JSON anahtarlarından gelir ──
    SET @Parameters = ISNULL(NULLIF(LTRIM(RTRIM(@Parameters)), N''), N'{}');
    IF ISJSON(@Parameters) = 0 OR LEFT(@Parameters, 1) <> N'{'
        THROW 50000, N'Parameters bir JSON nesnesi olmalı, örn. {"StartDate":"2026-12-01"}', 1;

    DECLARE @Params TABLE (SortOrder INT IDENTITY(1, 1) PRIMARY KEY, JsonKey NVARCHAR(4000) COLLATE Latin1_General_CI_AS NOT NULL, Name NVARCHAR(4000) COLLATE Latin1_General_CI_AS NOT NULL);
    INSERT INTO @Params (JsonKey, Name)
    SELECT j.[key], CASE WHEN LEFT(j.[key], 1) = N'@' THEN SUBSTRING(j.[key], 2, 4000) ELSE j.[key] END
    FROM OPENJSON(@Parameters) AS j;

    IF EXISTS (SELECT 1 FROM @Params
               WHERE LEN(Name) NOT BETWEEN 1 AND 50
                     OR Name COLLATE Latin1_General_BIN LIKE N'%[^A-Za-z0-9_]%'
                     OR Name COLLATE Latin1_General_BIN NOT LIKE N'[A-Za-z]%')
       OR (SELECT COUNT(*) FROM @Params) > 20
       OR EXISTS (SELECT 1 FROM @Params GROUP BY Name HAVING COUNT(*) > 1)
        THROW 50000, N'Parametre adları harfle başlamalı, yalnız İngilizce harf, rakam ve _ içermeli, tekrar etmemeli (en çok 20 parametre).', 1;

    SELECT @Error = N'Sorguda kullanılmayan parametre: ' + STRING_AGG(CAST(Name AS NVARCHAR(MAX)), N', ')
    FROM @Params
    WHERE CHARINDEX(N'@' + Name, @SqlText COLLATE Latin1_General_CI_AS) = 0;
    IF @Error IS NOT NULL
        THROW 50000, @Error, 1;

    -- ── Bağlantısı kopan eski çağrılardan kalan geçici fonksiyonlar ──
    IF @@TRANCOUNT = 0
    BEGIN
        SELECT @Sql = STRING_AGG(CAST(N'DROP FUNCTION IF EXISTS dbo.' + QUOTENAME(o.name) + N';' AS NVARCHAR(MAX)), N' ')
        FROM sys.objects AS o
        WHERE o.schema_id = SCHEMA_ID(N'dbo')
              AND o.type = 'IF'
              AND o.name LIKE N'ai[_]tmp[_]' + REPLICATE(N'[0-9A-F]', 32)
              AND o.create_date < DATEADD(MINUTE, -30, GETDATE());

        BEGIN TRY
            IF @Sql IS NOT NULL
                EXEC sys.sp_executesql @Sql;
        END TRY
        BEGIN CATCH
            -- Temizlik bu sorguyu durdurmaz; sonraki çağrı yeniden dener.
        END CATCH;
    END;

    DECLARE @FnName SYSNAME = N'ai_tmp_' + REPLACE(CONVERT(NCHAR(36), NEWID()), N'-', N'');
    DECLARE @FnFullName NVARCHAR(300) = N'dbo.' + QUOTENAME(@FnName), @FnParams NVARCHAR(MAX), @Declares NVARCHAR(MAX), @CallArgs NVARCHAR(MAX);
    DECLARE @DropSql NVARCHAR(400) = N'DROP FUNCTION IF EXISTS ' + @FnFullName + N';';

    -- Değerler dinamik SQL'e yazılmaz, JSON'dan okunur
    SELECT @FnParams = STRING_AGG(CAST(N'@' + Name + N' NVARCHAR(255)' AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY SortOrder),
           @Declares = STRING_AGG(CAST(N'DECLARE @' + Name + N' NVARCHAR(255) = NULLIF(LEFT(JSON_VALUE(@_Json, N''$."' + JsonKey + N'"''), 255), N'''');' AS NVARCHAR(MAX)), @NewLine)
               WITHIN GROUP (ORDER BY SortOrder),
           @CallArgs = STRING_AGG(CAST(N'@' + Name AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY SortOrder)
    FROM @Params;

    BEGIN TRY
        -- ── 1) Sorgu: satır içi tablo fonksiyonu (motor yalnız tek SELECT kabul eder) ──
        SET @Sql = N'CREATE FUNCTION ' + @FnFullName + N' (' + ISNULL(@FnParams, N'') + N')' + @NewLine
                   + N'RETURNS TABLE' + @NewLine + N'AS' + @NewLine + N'RETURN' + @NewLine + N'(' + @NewLine
                   + @SqlText + @NewLine + N');';
        EXEC sys.sp_executesql @Sql;

        IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(@FnFullName) AND type = 'IF')
            THROW 50000, N'Sorgu yalnız okuma yapan tek bir SELECT olmalı.', 1;

        -- ── 2) Okunan nesneler ──
        DECLARE @Refs TABLE (ServerName SYSNAME NULL, DatabaseName SYSNAME NULL, EntityName SYSNAME NULL, EntityId INT NULL);
        INSERT INTO @Refs (ServerName, DatabaseName, EntityName, EntityId)
        SELECT DISTINCT d.referenced_server_name, d.referenced_database_name, d.referenced_entity_name,
               COALESCE(d.referenced_id, OBJECT_ID(ISNULL(QUOTENAME(d.referenced_schema_name) + N'.', N'') + QUOTENAME(d.referenced_entity_name)))
        FROM sys.sql_expression_dependencies AS d
        WHERE d.referencing_id = OBJECT_ID(@FnFullName);

        IF EXISTS (SELECT 1 FROM @Refs WHERE ServerName IS NOT NULL OR DatabaseName IS NOT NULL)
            THROW 50000, N'Yalnız bu veritabanının tabloları okunabilir; tablo adı veritabanı / sunucu adıyla yazılamaz.', 1;

        DECLARE @Blocked NVARCHAR(MAX);
        SELECT @Blocked = STRING_AGG(CAST(r.EntityName AS NVARCHAR(MAX)), N', ')
        FROM @Refs AS r
        WHERE r.EntityId IN (SELECT b.object_id FROM dbo.ai_fn_blocked_objects() AS b)
              OR NOT EXISTS (SELECT 1 FROM sys.objects AS o WHERE o.object_id = r.EntityId AND o.is_ms_shipped = 0 AND o.type IN ( 'U', 'V', 'IF', 'TF', 'FN' ));

        IF @Blocked IS NOT NULL
        BEGIN
            SET @Error = LEFT(N'Şu nesneler özel sorguda okunamaz (yok ya da parola / anahtar gibi gizli bilgi içeriyor): ' + @Blocked, 2000);
            THROW 50000, @Error, 1;
        END;

        -- ── 3) Sıralama kolonları ──
        -- Virgülle birden çok kolon yazılabilir, her birine DESC / ASC eklenebilir (örn. IptalTarihi DESC, SiparisNo); boşsa ilk
        -- kolon. Model listeyi sık sık iki kolona göre sıralıyor; tek kolon kabul edilince sorgu hata verip yeniden yazılıyordu. Kolon adı
        -- değil numarası saklanır: tablo değişkeninin harmanlaması Nebim'inkinden farklı olabilir.
        DECLARE @OrderColumns TABLE (SortOrder INT IDENTITY(1, 1) PRIMARY KEY, ColumnId INT NOT NULL, IsDesc BIT NOT NULL);
        DECLARE @OrderList NVARCHAR(MAX) = REPLACE(REPLACE(ISNULL(@OrderBy, N''), N'[', N''), N']', N'') + N',',
                @OrderPart NVARCHAR(MAX), @OrderColumnId INT, @IsDesc BIT, @Comma INT, @OrderClause NVARCHAR(MAX);

        WHILE LEN(@OrderList) > 0
        BEGIN
            SET @Comma = CHARINDEX(N',', @OrderList);
            SET @OrderPart = LTRIM(RTRIM(LEFT(@OrderList, @Comma - 1)));
            SET @OrderList = SUBSTRING(@OrderList, @Comma + 1, LEN(@OrderList));
            SET @IsDesc = 0;
            IF UPPER(RIGHT(@OrderPart, 5)) = N' DESC'
                SELECT @IsDesc = 1, @OrderPart = RTRIM(LEFT(@OrderPart, LEN(@OrderPart) - 5));
            ELSE IF UPPER(RIGHT(@OrderPart, 4)) = N' ASC'
                SET @OrderPart = RTRIM(LEFT(@OrderPart, LEN(@OrderPart) - 4));

            IF @OrderPart <> N''
            BEGIN
                SET @OrderColumnId = NULL;
                SELECT @OrderColumnId = c.column_id
                FROM sys.columns AS c
                WHERE c.object_id = OBJECT_ID(@FnFullName)
                      AND c.name = @OrderPart;

                -- Kolonlar hatayla birlikte yazılır: model sorguyu bir sonraki denemede düzeltsin
                IF @OrderColumnId IS NULL
                BEGIN
                    SELECT @Error = LEFT(N'OrderBy''daki "' + @OrderPart + N'" sorgunun döndürdüğü bir kolon değil. Kolon adlarını virgülle yazın, '
                                         + N'her birine DESC eklenebilir. Sorgunun kolonları: '
                                         + STRING_AGG(CAST(c.name AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY c.column_id), 2000)
                    FROM sys.columns AS c
                    WHERE c.object_id = OBJECT_ID(@FnFullName);
                    THROW 50000, @Error, 1;
                END;

                -- Aynı kolon ikinci kez yazılırsa ORDER BY hata verir; ilki geçerlidir
                IF NOT EXISTS (SELECT 1 FROM @OrderColumns WHERE ColumnId = @OrderColumnId)
                    INSERT INTO @OrderColumns (ColumnId, IsDesc) VALUES (@OrderColumnId, @IsDesc);
            END;
        END;

        IF NOT EXISTS (SELECT 1 FROM @OrderColumns)
            INSERT INTO @OrderColumns (ColumnId, IsDesc) VALUES (1, 0);

        -- Eşit değerli satırlar sayfalar arasında yer değiştirmesin diye son sıra ilk kolondur
        INSERT INTO @OrderColumns (ColumnId, IsDesc)
        SELECT c.column_id, 0
        FROM sys.columns AS c
        WHERE c.object_id = OBJECT_ID(@FnFullName)
              AND c.column_id = 1
              AND NOT EXISTS (SELECT 1 FROM @OrderColumns AS o WHERE o.ColumnId = c.column_id)
              AND TYPE_NAME(c.user_type_id) NOT IN ( N'text', N'ntext', N'image', N'xml', N'geometry', N'geography' );

        SELECT @OrderClause = STRING_AGG(CAST(N'q.' + QUOTENAME(c.name) + CASE WHEN o.IsDesc = 1 THEN N' DESC' ELSE N'' END AS NVARCHAR(MAX)), N', ')
                                  WITHIN GROUP (ORDER BY o.SortOrder)
        FROM @OrderColumns AS o
            INNER JOIN sys.columns AS c
                ON c.object_id = OBJECT_ID(@FnFullName)
                   AND c.column_id = o.ColumnId;

        IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(@FnFullName) AND name IN ( N'TotalCount', N'TotalPages' ))
            THROW 50000, N'TotalCount ve TotalPages kolon adları sayfalamaya ayrılmıştır; başka ad verin.', 1;

        -- ── 4) Denetim sonucu ya da sayfa ──
        IF LOWER(ISNULL(@CheckOnly, N'')) IN ( N'1', N'true' )
            SELECT ResultColumns = (SELECT STRING_AGG(CAST(c.name AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY c.column_id)
                                    FROM sys.columns AS c
                                    WHERE c.object_id = OBJECT_ID(@FnFullName)),
                   Parameters = (SELECT STRING_AGG(CAST(p.Name AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY p.SortOrder) FROM @Params AS p);
        ELSE
        BEGIN
            DECLARE @Skip INT, @Take INT;
            SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

            SET @Sql = ISNULL(@Declares + @NewLine, N'')
                       + N'SELECT q.*,' + @NewLine
                       + N'       TotalCount = COUNT(*) OVER (),' + @NewLine
                       + N'       TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @_Take) AS INT)' + @NewLine
                       + N'FROM ' + @FnFullName + N'(' + ISNULL(@CallArgs, N'') + N') AS q' + @NewLine
                       + N'ORDER BY ' + @OrderClause + @NewLine
                       + N'OFFSET @_Skip ROWS FETCH NEXT @_Take ROWS ONLY' + @NewLine
                       + N'OPTION (RECOMPILE, MAXDOP 2);';
            EXEC sys.sp_executesql @Sql, N'@_Json NVARCHAR(MAX), @_Skip INT, @_Take INT', @_Json = @Parameters, @_Skip = @Skip, @_Take = @Take;
        END;

        EXEC sys.sp_executesql @DropSql;
    END TRY
    BEGIN CATCH
        -- Geri alınacak bir işlemin içindeysek fonksiyon onunla birlikte yok olur
        IF XACT_STATE() <> -1
        BEGIN
            BEGIN TRY
                EXEC sys.sp_executesql @DropSql;
            END TRY
            BEGIN CATCH
                -- Silinemeyen fonksiyonu sonraki çağrı temizler; kullanıcıya sorgunun kendi hatası döner.
            END CATCH;
        END;

        THROW;
    END CATCH;
END;
GO
