/*
    Nebim araçlarının sadeleştirilmesi, 2. adım: yeni API'nin artık okumadığı yapılar silinir.
    - dbo.NebimQueryCategoryMaps ve dbo.NebimQueryCategories (araç kategorileri; model aracı açıklamasından seçer).
    - NebimQueries.QueryKey ve NebimQueries.ExamplePrompt kolonları (aracın tek adı ToolName'dir).
    - Eski özel sorgu satırları (run_custom_query, save_custom_query, list_custom_queries) ve parametreleri: bu araçların tanımı
      koddadır, satırları yeni API'de modele verilmez. Parametreler FK ile (ON DELETE CASCADE) birlikte silinir.

    Yeni API YAYINLANDIKTAN SONRA çalıştırılır: eski API bu kolonları ve kategori tablolarını okur, run_custom_query satırı
    silinirse eski API'de özel sorgular kapanır. Önce RemoveNebimQueryCategories_ApiOncesi.sql çalışmış olmalıdır.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.NebimQueryCategoryMaps', N'U') IS NOT NULL
    DROP TABLE dbo.NebimQueryCategoryMaps;

IF OBJECT_ID(N'dbo.NebimQueryCategories', N'U') IS NOT NULL
    DROP TABLE dbo.NebimQueryCategories;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.NebimQueries') AND name = N'UX_NebimQueries_QueryKey_CompanyId')
    DROP INDEX UX_NebimQueries_QueryKey_CompanyId ON dbo.NebimQueries;

IF COL_LENGTH(N'dbo.NebimQueries', N'QueryKey') IS NOT NULL
    ALTER TABLE dbo.NebimQueries DROP COLUMN QueryKey;

IF COL_LENGTH(N'dbo.NebimQueries', N'ExamplePrompt') IS NOT NULL
    ALTER TABLE dbo.NebimQueries DROP COLUMN ExamplePrompt;

DELETE FROM dbo.NebimQueries
WHERE ToolName IN (N'run_custom_query', N'save_custom_query', N'list_custom_queries');

COMMIT TRANSACTION;
GO
