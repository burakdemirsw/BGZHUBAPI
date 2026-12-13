-- BGZHUB AI Sohbet: kurucu. Nebim veritabanında BİR KEZ, nesne oluşturma yetkisi olan kullanıcıyla çalıştırılır.
-- Bundan sonra AI Sohbet'in okuma prosedürlerini API kendisi kurar ve günceller (Nebim Integrator, RunProc).
-- Tekrar çalıştırılabilir. Nebim tablolarını ve verisini değiştirmez.
--
-- @Name boşsa : kurulu ai_ nesneleri (sürüm özetiyle), @Tables'taki tablolardan var olanlar ve sunucu bilgisi döner.
-- @Name doluysa: @Script çalıştırılır, @Hash nesneye BgzHubHash özelliği olarak yazılır.
--
-- Güvenlik:
--   1) Yalnız dbo şemasında, adı ai_ ile başlayan prosedür ve fonksiyonlar; kendisi ve ai_custom_ / ai_tmp_ hariç.
--   2) Metin o nesnenin CREATE OR ALTER'ı ile başlamak zorundadır; SQL Server metnin kalanını nesnenin gövdesi sayar,
--      araya başka komut eklenemez.
--   3) Çağıranın kendi yetkisiyle çalışır (EXECUTE AS yok): yetkisi olmayan kullanıcı nesne oluşturamaz.
--   API bu prosedürü AI'a ve genel "prosedür çalıştır" uçlarına kapatır.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.ai_install_object', N'P') IS NULL
    EXEC (N'CREATE PROCEDURE dbo.ai_install_object AS SET NOCOUNT ON;');
GO

ALTER PROCEDURE [dbo].[ai_install_object]
    @Name NVARCHAR(128) = NULL,
    @Script NVARCHAR(MAX) = NULL,
    @Hash NVARCHAR(64) = NULL,
    @Tables NVARCHAR(1000) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @Name = NULLIF(LTRIM(RTRIM(@Name)), N'');

    -- ── Durum ──
    IF @Name IS NULL
    BEGIN
        DECLARE @MajorVersion INT = CAST(PARSENAME(CAST(SERVERPROPERTY('ProductVersion') AS NVARCHAR(50)), 4) AS INT),
                @CanCreate INT = CASE
                                     WHEN HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'CREATE PROCEDURE') = 1
                                          AND HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'CREATE FUNCTION') = 1
                                          AND HAS_PERMS_BY_NAME('dbo', 'SCHEMA', 'ALTER') = 1 THEN 1
                                     ELSE 0
                                 END;

        SELECT ItemType = N'object',
               ItemName = CAST(o.name AS NVARCHAR(128)),
               ScriptHash = CAST(ep.value AS NVARCHAR(64)),
               MajorVersion = @MajorVersion,
               CanCreate = @CanCreate
        FROM sys.objects AS o
            LEFT JOIN sys.extended_properties AS ep
                ON ep.class = 1
                   AND ep.major_id = o.object_id
                   AND ep.minor_id = 0
                   AND ep.name = N'BgzHubHash'
        WHERE o.schema_id = SCHEMA_ID(N'dbo')
              AND o.type IN ('P', 'IF', 'TF', 'FN')
              AND o.name LIKE N'ai[_]%'
              AND o.name NOT LIKE N'ai[_]custom[_]%'
              AND o.name NOT LIKE N'ai[_]tmp[_]%'
        UNION ALL
        SELECT N'table', CAST(o.name AS NVARCHAR(128)), NULL, @MajorVersion, @CanCreate
        FROM sys.objects AS o
        WHERE o.schema_id = SCHEMA_ID(N'dbo')
              AND o.type IN ('U', 'V', 'SN')
              AND CHARINDEX(N',' + o.name + N',', N',' + ISNULL(@Tables, N'') + N',') > 0;
        RETURN;
    END;

    -- ── Kurulum ──
    IF @Name COLLATE Latin1_General_BIN NOT LIKE N'ai[_]%'
       OR @Name COLLATE Latin1_General_BIN LIKE N'%[^a-zA-Z0-9_]%'
       OR @Name COLLATE Latin1_General_CI_AS LIKE N'ai[_]custom[_]%'
       OR @Name COLLATE Latin1_General_CI_AS LIKE N'ai[_]tmp[_]%'
       OR @Name COLLATE Latin1_General_CI_AS = N'ai_install_object'
    BEGIN
        RAISERROR(N'Bu adda nesne kurulamaz: %s', 16, 1, @Name);
        RETURN;
    END;

    DECLARE @ObjectType NVARCHAR(20) = CASE
                WHEN CHARINDEX(N'CREATE OR ALTER PROCEDURE [dbo].[' + @Name + N']', @Script) = 1 THEN N'PROCEDURE'
                WHEN CHARINDEX(N'CREATE OR ALTER FUNCTION [dbo].[' + @Name + N']', @Script) = 1 THEN N'FUNCTION'
            END;

    IF @ObjectType IS NULL
    BEGIN
        RAISERROR(N'Kurulum metni nesnenin tanımıyla başlamıyor: %s', 16, 1, @Name);
        RETURN;
    END;

    BEGIN TRY
        BEGIN TRANSACTION;

        EXEC sys.sp_executesql @Script;

        IF EXISTS (SELECT 1 FROM sys.extended_properties
                   WHERE class = 1 AND major_id = OBJECT_ID(N'dbo.' + QUOTENAME(@Name)) AND minor_id = 0 AND name = N'BgzHubHash')
            EXEC sys.sp_updateextendedproperty @name = N'BgzHubHash', @value = @Hash,
                 @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = @ObjectType, @level1name = @Name;
        ELSE
            EXEC sys.sp_addextendedproperty @name = N'BgzHubHash', @value = @Hash,
                 @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = @ObjectType, @level1name = @Name;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH;

    SELECT ItemType = N'installed', ItemName = @Name, ScriptHash = @Hash;
END;
GO
