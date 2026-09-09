-- =====================================================================================
-- Nebim Refactor - Sprint 5: Integration tablolarını temizle
-- =====================================================================================
-- Silinecek tablolar:
--   * IntegrationCustomers
--   * IntegrationConnections
--   * IntegrationConnectionTypes
--   * IntegrationProperties
--   * IntegrationUsers
--   * Integrations
--   * IntegrationTypes
--
-- Yaklaşım:
--   1) Hedef tablolara gelen ve hedef tablolardan çıkan tüm FK'ler DROP edilir.
--   2) Hedef tablolar bağımlılık sırasına göre DROP edilir.
--   3) Doğrulama.
-- =====================================================================================

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
	BEGIN TRAN;

	DECLARE @TargetTables TABLE (Name sysname NOT NULL PRIMARY KEY);
	INSERT INTO @TargetTables (Name) VALUES
		(N'IntegrationCustomers'),
		(N'IntegrationConnections'),
		(N'IntegrationConnectionTypes'),
		(N'IntegrationProperties'),
		(N'IntegrationUsers'),
		(N'Integrations'),
		(N'IntegrationTypes');

	------------------------------------------------------------------
	-- 1) Gelen ve giden tüm FK'leri DROP et
	------------------------------------------------------------------
	DECLARE @dropFkSql nvarchar(max);

	SELECT @dropFkSql = STRING_AGG(
		CAST(
			N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(fk_tab.schema_id)) + N'.' + QUOTENAME(fk_tab.name)
		  + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
		AS nvarchar(max)),
		CHAR(10)
	)
	FROM sys.foreign_keys AS fk
	INNER JOIN sys.tables AS fk_tab  ON fk.parent_object_id     = fk_tab.object_id
	INNER JOIN sys.tables AS ref_tab ON fk.referenced_object_id = ref_tab.object_id
	WHERE ref_tab.name IN (SELECT Name FROM @TargetTables)
	   OR fk_tab.name  IN (SELECT Name FROM @TargetTables);

	IF @dropFkSql IS NOT NULL AND LEN(@dropFkSql) > 0
	BEGIN
		EXEC sp_executesql @dropFkSql;
	END

	------------------------------------------------------------------
	-- 2) Hedef tabloları DROP et (bağımlılık sırasına göre)
	------------------------------------------------------------------
	IF OBJECT_ID(N'dbo.IntegrationCustomers',        N'U') IS NOT NULL DROP TABLE dbo.IntegrationCustomers;
	IF OBJECT_ID(N'dbo.IntegrationConnections',      N'U') IS NOT NULL DROP TABLE dbo.IntegrationConnections;
	IF OBJECT_ID(N'dbo.IntegrationConnectionTypes',  N'U') IS NOT NULL DROP TABLE dbo.IntegrationConnectionTypes;
	IF OBJECT_ID(N'dbo.IntegrationProperties',       N'U') IS NOT NULL DROP TABLE dbo.IntegrationProperties;
	IF OBJECT_ID(N'dbo.IntegrationUsers',            N'U') IS NOT NULL DROP TABLE dbo.IntegrationUsers;
	IF OBJECT_ID(N'dbo.Integrations',                N'U') IS NOT NULL DROP TABLE dbo.Integrations;
	IF OBJECT_ID(N'dbo.IntegrationTypes',            N'U') IS NOT NULL DROP TABLE dbo.IntegrationTypes;

	------------------------------------------------------------------
	-- 3) Doğrulama
	------------------------------------------------------------------
	DECLARE @remaining int =
	(
		SELECT COUNT(*)
		FROM sys.tables t
		WHERE t.name IN (SELECT Name FROM @TargetTables)
	);

	IF @remaining > 0
	BEGIN
		SELECT t.name AS RemainingTable
		FROM sys.tables t
		WHERE t.name IN (SELECT Name FROM @TargetTables);

		THROW 60001, N'Integration tabloları hâlâ mevcut. Rollback yapıldı.', 1;
	END

	COMMIT TRAN;

	SELECT N'OK: Integration ilgili 7 tablo başarıyla silindi.' AS Result;
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRAN;
	THROW;
END CATCH;
