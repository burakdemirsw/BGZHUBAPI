IF COL_LENGTH(N'dbo.Messages', N'IsLiked') IS NULL
BEGIN
	ALTER TABLE dbo.Messages
	ADD IsLiked BIT NULL;
END
GO

IF COL_LENGTH(N'dbo.Messages', N'ReactionType') IS NOT NULL
BEGIN
	UPDATE dbo.Messages
	SET IsLiked = CASE
		WHEN ReactionType = 1 THEN CAST(1 AS BIT)
		WHEN ReactionType = 2 THEN CAST(0 AS BIT)
		ELSE NULL
	END
	WHERE IsLiked IS NULL;

	DECLARE @dfName NVARCHAR(128);
	SELECT @dfName = dc.name
	FROM sys.default_constraints dc
	INNER JOIN sys.columns c
		ON c.default_object_id = dc.object_id
	INNER JOIN sys.tables t
		ON t.object_id = c.object_id
	WHERE t.name = N'Messages' AND c.name = N'ReactionType';

	IF @dfName IS NOT NULL
	BEGIN
		EXEC(N'ALTER TABLE dbo.Messages DROP CONSTRAINT ' + QUOTENAME(@dfName));
	END

	ALTER TABLE dbo.Messages DROP COLUMN ReactionType;
END
GO
