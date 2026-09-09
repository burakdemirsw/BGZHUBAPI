-- =====================================================================================
-- Nebim Refactor - Sprint 4: SocialMedia tablolarını temizle
-- =====================================================================================
-- Silinecek tablolar:
--   * UserIntegrationUserSocialMediaAccounts   (kullanıcı ↔ sosyal medya bağı)
--   * UserSocialMediaAccountsProperties        (property key/value tablosu)
--   * UserSocialMediaAccounts                  (kullanıcının SM hesapları)
--   * SocialMediaAccounts                      (SM platform tanımları)
--
-- Yaklaşım:
--   1) Hedef tablolara gelen tüm FK'ler dinamik olarak DROP edilir.
--   2) Hedef tabloların kendi FK'leri de DROP edilir.
--   3) Hedef tablolar DROP edilir.
--   4) Kalan hedef tablo kontrolü yapılır.
-- =====================================================================================

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
	BEGIN TRAN;

	DECLARE @TargetTables TABLE (Name sysname NOT NULL PRIMARY KEY);
	INSERT INTO @TargetTables (Name) VALUES
		(N'UserIntegrationUserSocialMediaAccounts'),
		(N'UserSocialMediaAccountsProperties'),
		(N'UserSocialMediaAccounts'),
		(N'SocialMediaAccounts');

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
	INNER JOIN sys.tables AS fk_tab   ON fk.parent_object_id     = fk_tab.object_id
	INNER JOIN sys.tables AS ref_tab  ON fk.referenced_object_id = ref_tab.object_id
	WHERE ref_tab.name IN (SELECT Name FROM @TargetTables)   -- hedef tabloya referans veren FK'ler
	   OR fk_tab.name  IN (SELECT Name FROM @TargetTables);  -- hedef tablonun kendi FK'leri

	IF @dropFkSql IS NOT NULL AND LEN(@dropFkSql) > 0
	BEGIN
		EXEC sp_executesql @dropFkSql;
	END

	------------------------------------------------------------------
	-- 2) Hedef tabloları DROP et (bağımlılık sırasına göre)
	------------------------------------------------------------------
	IF OBJECT_ID(N'dbo.UserIntegrationUserSocialMediaAccounts', N'U') IS NOT NULL
		DROP TABLE dbo.UserIntegrationUserSocialMediaAccounts;

	IF OBJECT_ID(N'dbo.UserSocialMediaAccountsProperties', N'U') IS NOT NULL
		DROP TABLE dbo.UserSocialMediaAccountsProperties;

	IF OBJECT_ID(N'dbo.UserSocialMediaAccounts', N'U') IS NOT NULL
		DROP TABLE dbo.UserSocialMediaAccounts;

	IF OBJECT_ID(N'dbo.SocialMediaAccounts', N'U') IS NOT NULL
		DROP TABLE dbo.SocialMediaAccounts;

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

		THROW 60001, N'SocialMedia tabloları hâlâ mevcut. Rollback yapıldı.', 1;
	END

	COMMIT TRAN;

	SELECT N'OK: SocialMedia ilgili 4 tablo başarıyla silindi.' AS Result;
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRAN;
	THROW;
END CATCH;
