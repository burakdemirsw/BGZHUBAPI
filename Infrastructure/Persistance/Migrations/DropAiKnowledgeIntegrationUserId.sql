IF COL_LENGTH(N'dbo.AiKnowledge', N'IntegrationUserId') IS NOT NULL
BEGIN
	DECLARE @sql NVARCHAR(MAX);
	DECLARE @constraintName SYSNAME;
	DECLARE @fkName SYSNAME;
	DECLARE @indexName SYSNAME;

	SELECT TOP (1) @constraintName = dc.name
	FROM sys.default_constraints AS dc
	INNER JOIN sys.columns AS c
		ON c.default_object_id = dc.object_id
	WHERE dc.parent_object_id = OBJECT_ID(N'dbo.AiKnowledge')
	  AND c.name = N'IntegrationUserId';

	IF @constraintName IS NOT NULL
	BEGIN
		SET @sql = N'ALTER TABLE dbo.AiKnowledge DROP CONSTRAINT ' + QUOTENAME(@constraintName);
		EXEC(@sql);
	END;

	WHILE 1 = 1
	BEGIN
		SET @fkName = NULL;

		SELECT TOP (1) @fkName = fk.name
		FROM sys.foreign_keys AS fk
		INNER JOIN sys.foreign_key_columns AS fkc
			ON fkc.constraint_object_id = fk.object_id
		INNER JOIN sys.columns AS c
			ON c.object_id = fkc.parent_object_id
		   AND c.column_id = fkc.parent_column_id
		WHERE fk.parent_object_id = OBJECT_ID(N'dbo.AiKnowledge')
		  AND c.name = N'IntegrationUserId';

		IF @fkName IS NULL
			BREAK;

		SET @sql = N'ALTER TABLE dbo.AiKnowledge DROP CONSTRAINT ' + QUOTENAME(@fkName);
		EXEC(@sql);
	END;

	WHILE 1 = 1
	BEGIN
		SET @indexName = NULL;

		SELECT TOP (1) @indexName = i.name
		FROM sys.indexes AS i
		INNER JOIN sys.index_columns AS ic
			ON ic.object_id = i.object_id
		   AND ic.index_id = i.index_id
		INNER JOIN sys.columns AS c
			ON c.object_id = ic.object_id
		   AND c.column_id = ic.column_id
		WHERE i.object_id = OBJECT_ID(N'dbo.AiKnowledge')
		  AND c.name = N'IntegrationUserId'
		  AND i.is_primary_key = 0
		  AND i.is_unique_constraint = 0;

		IF @indexName IS NULL
			BREAK;

		SET @sql = N'DROP INDEX ' + QUOTENAME(@indexName) + N' ON dbo.AiKnowledge';
		EXEC(@sql);
	END;

	ALTER TABLE dbo.AiKnowledge DROP COLUMN IntegrationUserId;
END;