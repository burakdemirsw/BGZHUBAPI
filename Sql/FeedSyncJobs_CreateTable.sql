-- ══════════════════════════════════════════════════════════════════════════════
-- FeedSyncJobs tablosu - CompanyId bazında feed sync işlem takibi
-- ══════════════════════════════════════════════════════════════════════════════

CREATE TABLE [dbo].[FeedSyncJobs]
(
    [Id]                  UNIQUEIDENTIFIER    NOT NULL,
    [CompanyId]           UNIQUEIDENTIFIER    NOT NULL,
    [IntegrationId]       UNIQUEIDENTIFIER    NULL,
    [IntegrationUserId]   UNIQUEIDENTIFIER    NULL,
    [FeedUrl]             NVARCHAR(2000)      NOT NULL,
    [Status]              NVARCHAR(20)        NOT NULL    CONSTRAINT [DF_FeedSyncJobs_Status]           DEFAULT ('Pending'),
    [ProgressPercent]     REAL                NOT NULL    CONSTRAINT [DF_FeedSyncJobs_ProgressPercent]   DEFAULT (0),
    [TotalInFeed]         INT                 NOT NULL    CONSTRAINT [DF_FeedSyncJobs_TotalInFeed]       DEFAULT (0),
    [ProcessedCount]      INT                 NOT NULL    CONSTRAINT [DF_FeedSyncJobs_ProcessedCount]    DEFAULT (0),
    [IndexedCount]        INT                 NOT NULL    CONSTRAINT [DF_FeedSyncJobs_IndexedCount]      DEFAULT (0),
    [NewProductCount]     INT                 NOT NULL    CONSTRAINT [DF_FeedSyncJobs_NewProductCount]   DEFAULT (0),
    [UpdatedProductCount] INT                 NOT NULL    CONSTRAINT [DF_FeedSyncJobs_UpdatedProductCount] DEFAULT (0),
    [ErrorCount]          INT                 NOT NULL    CONSTRAINT [DF_FeedSyncJobs_ErrorCount]        DEFAULT (0),
    [ErrorMessages]       NVARCHAR(MAX)       NULL,
    [StartedAt]           DATETIME2           NULL,
    [CompletedAt]         DATETIME2           NULL,
    [CreatedDate]         DATETIME2           NOT NULL,
    [UpdatedDate]         DATETIME2           NOT NULL,

    CONSTRAINT [PK_FeedSyncJobs] PRIMARY KEY CLUSTERED ([Id]),

    CONSTRAINT [FK_FeedSyncJobs_Companies_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [dbo].[Companies] ([Id])
        ON DELETE NO ACTION
);

-- İndeksler (DbContext konfigürasyonuyla eşleşir)
CREATE NONCLUSTERED INDEX [idx_FeedSyncJobs_CompanyId]
    ON [dbo].[FeedSyncJobs] ([CompanyId]);

CREATE NONCLUSTERED INDEX [idx_FeedSyncJobs_IntegrationId]
    ON [dbo].[FeedSyncJobs] ([IntegrationId]);

CREATE NONCLUSTERED INDEX [idx_FeedSyncJobs_IntegrationUserId]
    ON [dbo].[FeedSyncJobs] ([IntegrationUserId]);

CREATE NONCLUSTERED INDEX [idx_FeedSyncJobs_Status]
    ON [dbo].[FeedSyncJobs] ([Status]);

CREATE NONCLUSTERED INDEX [idx_FeedSyncJobs_CreatedDate]
    ON [dbo].[FeedSyncJobs] ([CreatedDate] DESC);
