IF OBJECT_ID(N'dbo.NebimQueryCategories', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimQueryCategories
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		Name NVARCHAR(100) NOT NULL,
		Description NVARCHAR(500) NULL,
		Keywords NVARCHAR(1000) NULL,
		IsActive BIT NOT NULL CONSTRAINT DF_NebimQueryCategories_IsActive DEFAULT (1),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL
	);

	CREATE UNIQUE INDEX UX_NebimQueryCategories_Name
		ON dbo.NebimQueryCategories(Name);
END;

IF OBJECT_ID(N'dbo.NebimQueryCategoryMaps', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimQueryCategoryMaps
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		NebimQueryId UNIQUEIDENTIFIER NOT NULL,
		NebimQueryCategoryId UNIQUEIDENTIFIER NOT NULL,
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT FK_NebimQueryCategoryMaps_NebimQueries
			FOREIGN KEY (NebimQueryId) REFERENCES dbo.NebimQueries(Id) ON DELETE CASCADE,
		CONSTRAINT FK_NebimQueryCategoryMaps_NebimQueryCategories
			FOREIGN KEY (NebimQueryCategoryId) REFERENCES dbo.NebimQueryCategories(Id) ON DELETE CASCADE
	);

	CREATE UNIQUE INDEX UX_NebimQueryCategoryMaps_Query_Category
		ON dbo.NebimQueryCategoryMaps(NebimQueryId, NebimQueryCategoryId);

	CREATE INDEX IX_NebimQueryCategoryMaps_Category_Query
		ON dbo.NebimQueryCategoryMaps(NebimQueryCategoryId, NebimQueryId);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimQueryCategories WHERE Name = N'Order')
BEGIN
	INSERT INTO dbo.NebimQueryCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Order', N'Sipariş ve satış siparişi sorguları.', N'sipariş,siparis,order,sales order,sevkiyat öncesi', 1, SYSDATETIME(), SYSDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimQueryCategories WHERE Name = N'Invoice')
BEGIN
	INSERT INTO dbo.NebimQueryCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Invoice', N'Fatura, e-fatura ve irsaliye sonrası belgeler.', N'fatura,fis,invoice,e-fatura,einvoice,irsaliye', 1, SYSDATETIME(), SYSDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimQueryCategories WHERE Name = N'Customer')
BEGIN
	INSERT INTO dbo.NebimQueryCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Customer', N'Müşteri, cari ve hesap kartı sorguları.', N'müşteri,musteri,cari,customer,account', 1, SYSDATETIME(), SYSDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM dbo.NebimQueryCategories WHERE Name = N'Bank')
BEGIN
	INSERT INTO dbo.NebimQueryCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
	VALUES (NEWID(), N'Bank', N'Banka, hesap hareketi ve ödeme kanalı sorguları.', N'banka,bank,iban,hesap hareketi,ödeme,payment', 1, SYSDATETIME(), SYSDATETIME());
END;