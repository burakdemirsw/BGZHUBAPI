/*
    dbo.SiteReferences'a iş ortakları: Kind (reference / partner), PartnerTitle (logonun yanındaki yazı, örn. "Çözüm Ortağı"),
    PartnerTitleEn (İngilizcesi, isteğe bağlı). Sıra ve ad tekliği tür içindedir: aynı firma hem referans hem iş ortağı olabilir.
    İş ortakları ana sayfanın girişinde görünür; Referanslar ekranından (/admin/site-references, "İş Ortakları") yönetilir.

    API'den ÖNCE çalıştırılır (yeni API bu kolonları okur); var olan kayıtlar referans olur, eski API etkilenmez.
    İlk iş ortakları ayrı script'tedir: SeedSitePartners.sql (API'den sonra).

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.SiteReferences', N'Kind') IS NULL
    ALTER TABLE dbo.SiteReferences ADD Kind NVARCHAR(20) NOT NULL CONSTRAINT DF_SiteReferences_Kind DEFAULT (N'reference');
GO

IF COL_LENGTH(N'dbo.SiteReferences', N'PartnerTitle') IS NULL
    ALTER TABLE dbo.SiteReferences ADD PartnerTitle NVARCHAR(60) NULL;
GO

IF COL_LENGTH(N'dbo.SiteReferences', N'PartnerTitleEn') IS NULL
    ALTER TABLE dbo.SiteReferences ADD PartnerTitleEn NVARCHAR(60) NULL;
GO

-- Ad tekliği tür içinde
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SiteReferences_Name' AND object_id = OBJECT_ID(N'dbo.SiteReferences'))
    DROP INDEX UX_SiteReferences_Name ON dbo.SiteReferences;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SiteReferences_Kind_Name' AND object_id = OBJECT_ID(N'dbo.SiteReferences'))
    CREATE UNIQUE INDEX UX_SiteReferences_Kind_Name ON dbo.SiteReferences (Kind, Name);
GO

SELECT Kind, COUNT(*) AS RecordCount FROM dbo.SiteReferences GROUP BY Kind;
GO
