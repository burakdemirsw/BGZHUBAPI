/*
    Nebim araçlarının sadeleştirilmesi, 1. adım: eski API'yi bozmayan temizlik.
    - NebimQueries.QueryKey boş geçilebilir olur ve tekliği kalkar (yeni API yazmaz; araç ToolName ile bulunur).
    - Gizli "Nebim Şema" menüsü (/admin/nebim-schema) ve rol eşleşmesi silinir: sayfa client'tan kaldırıldı.
    - Kodda kullanılmayan dbo.NebimQueryExecutionLogs (boş) ve dbo.NebimQuerySqlBackups (2026-09'daki eski sorgu metni yedeği)
      tabloları silinir.

    API'den ÖNCE çalıştırılır; eski API etkilenmez. Kategori tabloları, QueryKey / ExamplePrompt kolonları ve eski özel sorgu
    satırları 2. adımdadır: RemoveNebimQueryCategories_ApiSonrasi.sql (API'den sonra).

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.NebimQueries') AND name = N'UX_NebimQueries_QueryKey_CompanyId')
    DROP INDEX UX_NebimQueries_QueryKey_CompanyId ON dbo.NebimQueries;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.NebimQueries') AND name = N'QueryKey' AND is_nullable = 0)
    ALTER TABLE dbo.NebimQueries ALTER COLUMN QueryKey NVARCHAR(100) NULL;

DELETE rm
FROM dbo.RoleMenus AS rm
    INNER JOIN dbo.Menus AS m ON m.Id = rm.MenuId
WHERE m.Url = N'/admin/nebim-schema';

DELETE FROM dbo.Menus WHERE Url = N'/admin/nebim-schema';

IF OBJECT_ID(N'dbo.NebimQueryExecutionLogs', N'U') IS NOT NULL
    DROP TABLE dbo.NebimQueryExecutionLogs;

IF OBJECT_ID(N'dbo.NebimQuerySqlBackups', N'U') IS NOT NULL
    DROP TABLE dbo.NebimQuerySqlBackups;

COMMIT TRANSACTION;
GO
