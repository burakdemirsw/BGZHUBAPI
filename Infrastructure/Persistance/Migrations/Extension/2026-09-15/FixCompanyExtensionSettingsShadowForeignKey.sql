IF OBJECT_ID(N'dbo.CompanyExtensionSettings', N'U') IS NOT NULL
BEGIN
	IF COL_LENGTH(N'dbo.CompanyExtensionSettings', N'CompanyExtensionId') IS NOT NULL
	BEGIN
		DECLARE @DropSql NVARCHAR(MAX) = N'';

		SELECT @DropSql = @DropSql + N'ALTER TABLE dbo.CompanyExtensionSettings DROP CONSTRAINT [' + fk.name + N'];'
		FROM sys.foreign_keys fk
		WHERE fk.parent_object_id = OBJECT_ID(N'dbo.CompanyExtensionSettings')
		  AND EXISTS
		  (
			  SELECT 1
			  FROM sys.foreign_key_columns fkc
			  INNER JOIN sys.columns c
				  ON c.object_id = fkc.parent_object_id
				 AND c.column_id = fkc.parent_column_id
			  WHERE fkc.constraint_object_id = fk.object_id
				AND c.name = N'CompanyExtensionId'
		  );

		IF LEN(@DropSql) > 0
		BEGIN
			EXEC sp_executesql @DropSql;
		END;

		SET @DropSql = N'';

		SELECT @DropSql = @DropSql + N'DROP INDEX [' + i.name + N'] ON dbo.CompanyExtensionSettings;'
		FROM sys.indexes i
		INNER JOIN sys.index_columns ic
			ON ic.object_id = i.object_id
		   AND ic.index_id = i.index_id
		INNER JOIN sys.columns c
			ON c.object_id = ic.object_id
		   AND c.column_id = ic.column_id
		WHERE i.object_id = OBJECT_ID(N'dbo.CompanyExtensionSettings')
		  AND i.is_hypothetical = 0
		  AND c.name = N'CompanyExtensionId';

		IF LEN(@DropSql) > 0
		BEGIN
			EXEC sp_executesql @DropSql;
		END;

		ALTER TABLE dbo.CompanyExtensionSettings
		DROP COLUMN CompanyExtensionId;
	END;
END;