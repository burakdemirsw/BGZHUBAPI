-- ══════════════════════════════════════════════════════════════════════════════
-- QdrantCollections tablosu - CompanyId bazlı Qdrant collection takibi
-- Her şirketin verilerini izole etmek için ayrı collection'lar oluşturulur.
-- Şirket verileri silinmek istendiğinde ilgili collection silinerek temizlenir.
-- ══════════════════════════════════════════════════════════════════════════════

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'QdrantCollections')
BEGIN
    CREATE TABLE [dbo].[QdrantCollections] (
        [Id]                  UNIQUEIDENTIFIER NOT NULL DEFAULT NEWSEQUENTIALID(),
        [CompanyId]           UNIQUEIDENTIFIER NOT NULL,
        [CollectionName]      NVARCHAR(300)    NOT NULL,
        [CollectionType]      NVARCHAR(50)     NOT NULL,
        [EmbeddingDimension]  INT              NOT NULL DEFAULT 512,
        [PointCount]          BIGINT           NOT NULL DEFAULT 0,
        [IsActive]            BIT              NOT NULL DEFAULT 1,
        [IsBlocked]           BIT              NOT NULL DEFAULT 0,
        [CreatedDate]         DATETIME2(7)     NOT NULL,
        [UpdatedDate]         DATETIME2(7)     NOT NULL,

        CONSTRAINT [PK_QdrantCollections] PRIMARY KEY CLUSTERED ([Id]),

        CONSTRAINT [FK_QdrantCollections_Companies_CompanyId]
            FOREIGN KEY ([CompanyId])
            REFERENCES [dbo].[Companies] ([Id])
            ON DELETE NO ACTION
    );

    -- Bir şirketin aynı tipte sadece bir collection'ı olabilir
    CREATE UNIQUE NONCLUSTERED INDEX [UQ_QdrantCollections_CompanyId_CollectionType]
        ON [dbo].[QdrantCollections] ([CompanyId], [CollectionType]);

    -- CollectionName Qdrant'ta unique olmalı
    CREATE UNIQUE NONCLUSTERED INDEX [UQ_QdrantCollections_CollectionName]
        ON [dbo].[QdrantCollections] ([CollectionName]);

    -- CompanyId bazlı sorgular için index
    CREATE NONCLUSTERED INDEX [idx_QdrantCollections_CompanyId]
        ON [dbo].[QdrantCollections] ([CompanyId]);

    -- Aktif collection filtrelemesi için index
    CREATE NONCLUSTERED INDEX [idx_QdrantCollections_IsActive]
        ON [dbo].[QdrantCollections] ([IsActive]);

    PRINT 'QdrantCollections tablosu başarıyla oluşturuldu.';
END
ELSE
BEGIN
    PRINT 'QdrantCollections tablosu zaten mevcut.';
END
GO
