/*
    Nebim veritabanına doğrudan erişim kaldırılır; tüm Nebim sorguları yalnızca NebimIntegrator RunProc ile çalışır.
      1) ProcedureName'i olmayan sorgular listelenir: artık modele sunulmaz, Nebim'de procedure tanımlanıp ProcedureName girilmelidir.
      2) Sorgulardaki SQL metinleri (QueryText) NebimQuerySqlBackups tablosuna yedeklenir (procedure oluştururken gerekebilir).
      3) NebimQueries'ten yalnızca DB yoluna ait kolonlar kaldırılır: QueryText, ResultMode, RouteType, IsReadOnly, TimeoutSeconds, MaxRows.
         Kolonlara bağlı DEFAULT/CHECK constraint'ler ve index'ler önce kaldırılır.
      4) Nebim SQL bağlantı ayarı (nebim extension'ındaki sql_connection_string) ve CompanyNebimConnections tablosu kaldırılır.
         (MoveCompanyNebimConnectionsToExtensionSettings.sql çalıştırılmış olsa da olmasa da doğru sonuç verir.)

    NebimQueryExecutionLogs.RouteType geçmiş kayıt olarak kalır; yeni kayıtlarda değeri 'integrator'dır.
    Script tekrar çalıştırılabilir ve tek transaction içinde çalışır; hata olursa hiçbir değişiklik kalmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    -- ══════════════════════════════════════════════════════════════
    -- 1) PROCEDURE'Ü OLMAYAN SORGULAR (bilgi amaçlı)
    -- ══════════════════════════════════════════════════════════════

    SELECT q.Id, q.ToolName, q.QueryKey, q.IsActive, N'ProcedureName yok: modele sunulmayacak' AS Durum
    FROM dbo.NebimQueries q
    WHERE q.ProcedureName IS NULL OR LTRIM(RTRIM(q.ProcedureName)) = N''
    ORDER BY q.IsActive DESC, q.ToolName;

    -- ══════════════════════════════════════════════════════════════
    -- 2) SQL METİNLERİNİN YEDEĞİ
    -- ══════════════════════════════════════════════════════════════

    IF COL_LENGTH(N'dbo.NebimQueries', N'QueryText') IS NOT NULL AND COL_LENGTH(N'dbo.NebimQueries', N'RouteType') IS NOT NULL
    BEGIN
        IF OBJECT_ID(N'dbo.NebimQuerySqlBackups', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.NebimQuerySqlBackups
            (
                NebimQueryId UNIQUEIDENTIFIER NOT NULL,
                ToolName NVARCHAR(400) NOT NULL,
                QueryKey NVARCHAR(400) NOT NULL,
                RouteType NVARCHAR(30) NULL,
                ProcedureName NVARCHAR(150) NULL,
                QueryText NVARCHAR(MAX) NOT NULL,
                BackupDate DATETIME2 NOT NULL,
                CONSTRAINT PK_NebimQuerySqlBackups PRIMARY KEY (NebimQueryId)
            );
        END;

        -- Kolonlar ikinci çalıştırmada olmayacağından onlara dokunan ifade dinamik SQL ile çalışır.
        EXEC sp_executesql N'
            INSERT INTO dbo.NebimQuerySqlBackups (NebimQueryId, ToolName, QueryKey, RouteType, ProcedureName, QueryText, BackupDate)
            SELECT q.Id, q.ToolName, q.QueryKey, q.RouteType, q.ProcedureName, q.QueryText, SYSUTCDATETIME()
            FROM dbo.NebimQueries q
            WHERE LTRIM(RTRIM(ISNULL(q.QueryText, N''''))) <> N''''
              AND NOT EXISTS (SELECT 1 FROM dbo.NebimQuerySqlBackups b WHERE b.NebimQueryId = q.Id);';
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 3) DB YOLUNA AİT KOLONLAR
    -- ══════════════════════════════════════════════════════════════

    DECLARE @TableId INT = OBJECT_ID(N'dbo.NebimQueries');
    DECLARE @Columns TABLE (Name SYSNAME);
    INSERT INTO @Columns VALUES (N'QueryText'), (N'ResultMode'), (N'RouteType'), (N'IsReadOnly'), (N'TimeoutSeconds'), (N'MaxRows');

    DECLARE @Column SYSNAME, @Sql NVARCHAR(MAX);

    WHILE EXISTS (SELECT 1 FROM @Columns)
    BEGIN
        SELECT TOP 1 @Column = Name FROM @Columns;
        DELETE FROM @Columns WHERE Name = @Column;

        IF COL_LENGTH(N'dbo.NebimQueries', @Column) IS NULL
            CONTINUE;

        SET @Sql = N'';

        -- DEFAULT constraint
        SELECT @Sql = @Sql + N'ALTER TABLE dbo.NebimQueries DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
        FROM sys.default_constraints dc
        INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
        WHERE dc.parent_object_id = @TableId AND c.name = @Column;

        -- CHECK constraint (kolon seviyesi ya da tanımında kolonu geçen tablo seviyesi)
        SELECT @Sql = @Sql + N'ALTER TABLE dbo.NebimQueries DROP CONSTRAINT ' + QUOTENAME(cc.name) + N';'
        FROM sys.check_constraints cc
        LEFT JOIN sys.columns c ON c.object_id = cc.parent_object_id AND c.column_id = cc.parent_column_id
        WHERE cc.parent_object_id = @TableId
          AND (c.name = @Column OR CHARINDEX(N'[' + @Column + N']', cc.definition) > 0);

        -- Kolonu içeren index / unique constraint (PK hariç)
        SELECT @Sql = @Sql +
            CASE WHEN i.is_unique_constraint = 1
                 THEN N'ALTER TABLE dbo.NebimQueries DROP CONSTRAINT ' + QUOTENAME(i.name) + N';'
                 ELSE N'DROP INDEX ' + QUOTENAME(i.name) + N' ON dbo.NebimQueries;'
            END
        FROM sys.indexes i
        WHERE i.object_id = @TableId
          AND i.is_primary_key = 0
          AND EXISTS
          (
              SELECT 1
              FROM sys.index_columns ic
              INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
              WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND c.name = @Column
          );

        IF LEN(@Sql) > 0
            EXEC sp_executesql @Sql;

        SET @Sql = N'ALTER TABLE dbo.NebimQueries DROP COLUMN ' + QUOTENAME(@Column) + N';';
        EXEC sp_executesql @Sql;
    END;

    -- ══════════════════════════════════════════════════════════════
    -- 4) NEBİM SQL BAĞLANTI AYARLARI
    -- ══════════════════════════════════════════════════════════════

    DELETE s
    FROM dbo.CompanyExtensionSettings s
    INNER JOIN dbo.ExtensionDefinitions e ON e.Id = s.ExtensionId
    WHERE e.Code = N'nebim' AND s.[Key] = N'sql_connection_string';

    DELETE d
    FROM dbo.ExtensionSettingDefinitions d
    INNER JOIN dbo.ExtensionDefinitions e ON e.Id = d.ExtensionId
    WHERE e.Code = N'nebim' AND d.[Key] = N'sql_connection_string';

    IF OBJECT_ID(N'dbo.CompanyNebimConnections', N'U') IS NOT NULL
        DROP TABLE dbo.CompanyNebimConnections;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
