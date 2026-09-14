-- Nebim JOIN (FOREIGN KEY) katalogu tablosunu olusturur.
-- Idempotent: birden fazla kez calistirilabilir.

IF NOT EXISTS (
	SELECT 1 FROM sys.objects
	WHERE object_id = OBJECT_ID(N'[dbo].[NebimSchemaRelations]') AND type = N'U')
BEGIN
	CREATE TABLE [dbo].[NebimSchemaRelations]
	(
		[Id]               UNIQUEIDENTIFIER NOT NULL CONSTRAINT [PK_NebimSchemaRelations] PRIMARY KEY,
		[CompanyId]        UNIQUEIDENTIFIER NOT NULL,
		[SourceObjectId]   UNIQUEIDENTIFIER NOT NULL,
		[SourceObjectName] NVARCHAR(256)    NOT NULL,
		[SourceColumnName] NVARCHAR(128)    NOT NULL,
		[TargetSchemaName] NVARCHAR(128)    NOT NULL,
		[TargetObjectName] NVARCHAR(256)    NOT NULL,
		[TargetColumnName] NVARCHAR(128)    NOT NULL,
		[ConstraintName]   NVARCHAR(256)    NOT NULL,
		[IsAllowed]        BIT              NOT NULL CONSTRAINT [DF_NebimSchemaRelations_IsAllowed] DEFAULT (1),
		[LastSyncedAt]     DATETIME2(7)     NOT NULL,
		[CreatedDate]      DATETIME2(7)     NOT NULL,
		[UpdatedDate]      DATETIME2(7)     NOT NULL,
		CONSTRAINT [FK_NebimSchemaRelations_NebimSchemaObjects_SourceObjectId]
			FOREIGN KEY ([SourceObjectId]) REFERENCES [dbo].[NebimSchemaObjects] ([Id]) ON DELETE CASCADE
	);
END
GO

IF NOT EXISTS (
	SELECT 1 FROM sys.indexes
	WHERE object_id = OBJECT_ID(N'[dbo].[NebimSchemaRelations]')
	  AND name = N'UX_NebimSchemaRelations_Source_Target')
BEGIN
	CREATE UNIQUE NONCLUSTERED INDEX [UX_NebimSchemaRelations_Source_Target]
		ON [dbo].[NebimSchemaRelations] ([SourceObjectId], [SourceColumnName], [TargetObjectName], [TargetColumnName]);
END
GO

IF NOT EXISTS (
	SELECT 1 FROM sys.indexes
	WHERE object_id = OBJECT_ID(N'[dbo].[NebimSchemaRelations]')
	  AND name = N'IX_NebimSchemaRelations_CompanyId_IsAllowed')
BEGIN
	CREATE NONCLUSTERED INDEX [IX_NebimSchemaRelations_CompanyId_IsAllowed]
		ON [dbo].[NebimSchemaRelations] ([CompanyId], [IsAllowed]);
END
GO
