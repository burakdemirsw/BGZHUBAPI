/*
    E-Ticaret AI Asistanı — sohbet başına en fazla yapay zekâ harcaması.

      dbo.StorefrontWidgets        + MaxAiCostPerChat: bir sohbette yapay zekâya harcanabilecek en fazla tutar (TL);
                                     boşsa sınır yoktur (mevcut widget'lar sınırsız kalır)
      dbo.AiRequestLogs            + idx_AiRequestLogs_SourceRecordId: sohbetin harcaması her cevaptan önce okunur;
                                     indeks yoksa bütün log tablosu taranır

    Önkoşul: CreateStorefrontTables.sql, AddAiRequestLogSource.sql, AddAiLocalCost.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'MaxAiCostPerChat') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD MaxAiCostPerChat DECIMAL(9, 2) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.AiRequestLogs') AND name = N'idx_AiRequestLogs_SourceRecordId')
    CREATE NONCLUSTERED INDEX idx_AiRequestLogs_SourceRecordId
        ON dbo.AiRequestLogs (SourceRecordId)
        INCLUDE (CompanyId, CostUsd, LocalCost);
GO
