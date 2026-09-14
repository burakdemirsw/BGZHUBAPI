IF OBJECT_ID(N'dbo.NebimSchemaCategories', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimSchemaCategories
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		Name NVARCHAR(100) NOT NULL,
		Description NVARCHAR(500) NULL,
		Keywords NVARCHAR(1000) NULL,
		IsActive BIT NOT NULL CONSTRAINT DF_NebimSchemaCategories_IsActive DEFAULT (1),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL
	);

	CREATE UNIQUE INDEX UX_NebimSchemaCategories_Name
		ON dbo.NebimSchemaCategories(Name);
END;

IF OBJECT_ID(N'dbo.NebimSchemaCategoryMaps', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimSchemaCategoryMaps
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		NebimSchemaObjectId UNIQUEIDENTIFIER NOT NULL,
		NebimSchemaCategoryId UNIQUEIDENTIFIER NOT NULL,
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT FK_NebimSchemaCategoryMaps_NebimSchemaObjects
			FOREIGN KEY (NebimSchemaObjectId) REFERENCES dbo.NebimSchemaObjects(Id) ON DELETE CASCADE,
		CONSTRAINT FK_NebimSchemaCategoryMaps_NebimSchemaCategories
			FOREIGN KEY (NebimSchemaCategoryId) REFERENCES dbo.NebimSchemaCategories(Id) ON DELETE CASCADE
	);

	CREATE UNIQUE INDEX UX_NebimSchemaCategoryMaps_Object_Category
		ON dbo.NebimSchemaCategoryMaps(NebimSchemaObjectId, NebimSchemaCategoryId);

	CREATE INDEX IX_NebimSchemaCategoryMaps_Category_Object
		ON dbo.NebimSchemaCategoryMaps(NebimSchemaCategoryId, NebimSchemaObjectId);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimSchemaCategories WHERE Name = N'Stok')
BEGIN
	INSERT INTO dbo.NebimSchemaCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Stok', N'Stok, depo ve envanter hareketleri.', N'stok,stock,inventory,depo,warehouse,envanter', 1, SYSDATETIME(), SYSDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimSchemaCategories WHERE Name = N'Sipariş')
BEGIN
	INSERT INTO dbo.NebimSchemaCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Sipariş', N'Sipariş başlık/satır ve sipariş süreçleri.', N'siparis,sipariş,order,satis,satış,salesorder,orderline', 1, SYSDATETIME(), SYSDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimSchemaCategories WHERE Name = N'Fatura')
BEGIN
	INSERT INTO dbo.NebimSchemaCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Fatura', N'Fatura ve faturalama süreçleri.', N'fatura,invoice,einvoice,e-fatura,irsaliye', 1, SYSDATETIME(), SYSDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimSchemaCategories WHERE Name = N'Ürün')
BEGIN
	INSERT INTO dbo.NebimSchemaCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Ürün', N'Ürün, kart ve ürün açıklama verileri.', N'urun,ürün,item,product,malzeme', 1, SYSDATETIME(), SYSDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimSchemaCategories WHERE Name = N'Barkod')
BEGIN
	INSERT INTO dbo.NebimSchemaCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Barkod', N'Barkod ve etiket verileri.', N'barkod,barcode,etiket,label', 1, SYSDATETIME(), SYSDATETIME());
END;
