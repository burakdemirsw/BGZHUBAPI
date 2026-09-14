-- NebimSchemaColumns tablosuna cekirdek kolon isaretleri ekler.
-- Idempotent: birden fazla kez calistirilabilir.

IF NOT EXISTS (
	SELECT 1 FROM sys.columns
	WHERE object_id = OBJECT_ID(N'[dbo].[NebimSchemaColumns]') AND name = N'IsCoreColumn')
BEGIN
	ALTER TABLE [dbo].[NebimSchemaColumns]
		ADD [IsCoreColumn] BIT NOT NULL CONSTRAINT [DF_NebimSchemaColumns_IsCoreColumn] DEFAULT (0);
END
GO

IF NOT EXISTS (
	SELECT 1 FROM sys.columns
	WHERE object_id = OBJECT_ID(N'[dbo].[NebimSchemaColumns]') AND name = N'CoreOrder')
BEGIN
	ALTER TABLE [dbo].[NebimSchemaColumns]
		ADD [CoreOrder] INT NOT NULL CONSTRAINT [DF_NebimSchemaColumns_CoreOrder] DEFAULT (0);
END
GO

IF NOT EXISTS (
	SELECT 1 FROM sys.indexes
	WHERE object_id = OBJECT_ID(N'[dbo].[NebimSchemaColumns]')
	  AND name = N'IX_NebimSchemaColumns_SchemaObjectId_IsCoreColumn_CoreOrder')
BEGIN
	CREATE NONCLUSTERED INDEX [IX_NebimSchemaColumns_SchemaObjectId_IsCoreColumn_CoreOrder]
		ON [dbo].[NebimSchemaColumns] ([SchemaObjectId], [IsCoreColumn], [CoreOrder]);
END
GO
