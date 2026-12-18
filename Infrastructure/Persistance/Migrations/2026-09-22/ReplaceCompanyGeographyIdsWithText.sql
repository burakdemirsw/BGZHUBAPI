-- Companies: ülke / il / ilçe metin olarak tutulur.
-- Countries, Cities, Districts, Neighbourhoods tabloları 2026-Nebim-Refactor-DropCandidates.sql ile kaldırıldı (betik çalıştı, git geçmişindedir);
-- eski Id kolonları artık var olmayan kayıtları gösterdiği için taşınacak veri yoktur.

IF COL_LENGTH(N'dbo.Companies', N'Country') IS NULL
    ALTER TABLE [dbo].[Companies] ADD [Country] [nvarchar](100) NULL;
GO
IF COL_LENGTH(N'dbo.Companies', N'City') IS NULL
    ALTER TABLE [dbo].[Companies] ADD [City] [nvarchar](100) NULL;
GO
IF COL_LENGTH(N'dbo.Companies', N'District') IS NULL
    ALTER TABLE [dbo].[Companies] ADD [District] [nvarchar](100) NULL;
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Companies') AND name = N'idx_Companies_NeighborhoodId')
    DROP INDEX [idx_Companies_NeighborhoodId] ON [dbo].[Companies];
GO

IF COL_LENGTH(N'dbo.Companies', N'CountryId') IS NOT NULL
    ALTER TABLE [dbo].[Companies] DROP COLUMN [CountryId];
GO
IF COL_LENGTH(N'dbo.Companies', N'CityId') IS NOT NULL
    ALTER TABLE [dbo].[Companies] DROP COLUMN [CityId];
GO
IF COL_LENGTH(N'dbo.Companies', N'DistrictId') IS NOT NULL
    ALTER TABLE [dbo].[Companies] DROP COLUMN [DistrictId];
GO
IF COL_LENGTH(N'dbo.Companies', N'NeighborhoodId') IS NOT NULL
    ALTER TABLE [dbo].[Companies] DROP COLUMN [NeighborhoodId];
GO
