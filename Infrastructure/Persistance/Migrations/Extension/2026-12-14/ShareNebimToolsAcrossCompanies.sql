-- AI Sohbet'in Nebim araçları ve Nebim Bilgi Bankası kayıtları bütün firmalar için ortak olur (CompanyId boş): yeni Nebim
-- müşterisine kayıt kopyalanmaz. Firmanın aynı adlı kendi aracı varsa o öncelikli kalır (NebimToolRouter).
--   1) Araçlar: kaynak firmanın kayıtları ortak yapılır; diğer firmalardaki birebir aynı kopyalar silinir.
--   2) Bilgi Bankası: aşağıdaki beş kayıt için aynısı. "Ürün raporlarında KARGO ÜCRETİ'ni hariç tut" firmanın kendi ürün
--      kodunu anlattığı için firmada kalır.
--   3) "Nebim tabloları"ndaki ürün özelliği kodlarını (kutu, sezon …) her firma kendisi tanımlar: ortak metinden çıkar,
--      metni kullanan firmalara kendi kaydı olarak eklenir.
-- Tekrar çalıştırılabilir: ortak araç varsa 1. adım atlanır, ortak kaydı olan başlığa dokunulmaz. Firmanın değiştirdiği kopya
-- silinmez. Önceki hâli git geçmişindedir: nebim-sql/kayit/ortak_oncesi_kayitlar.json
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @SourceId UNIQUEIDENTIFIER = 'ACA432F9-EC4B-41AD-87EF-22C946769BDF', @Now DATETIME2 = SYSDATETIME();
DECLARE @NebimId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');
DECLARE @KnowledgeType UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'knowledge' ORDER BY SortOrder);
DECLARE @AttributeCodes NVARCHAR(200) = N'prItemAttribute (AttributeTypeCode: 1 kutu, 2 tedarikçi kodu, 3 tedarikçi, 4 sezon), adları cdItemAttributeDesc.';

IF @NebimId IS NULL OR @KnowledgeType IS NULL
    THROW 50000, N'Nebim eklentisi ya da Bilgi Bankası sistem tipi bulunamadı.', 1;

BEGIN TRANSACTION;

-- 1) Araçlar
IF NOT EXISTS (SELECT 1 FROM dbo.NebimQueries WHERE CompanyId IS NULL)
    UPDATE dbo.NebimQueries SET CompanyId = NULL, UpdatedDate = @Now WHERE CompanyId = @SourceId;

DELETE q
FROM dbo.NebimQueries AS q
    INNER JOIN dbo.NebimQueries AS g ON g.CompanyId IS NULL AND g.ToolName = q.ToolName
    CROSS APPLY (SELECT Json = (SELECT p.ParameterName, p.JsonName, p.DataType, p.Description, p.IsRequired, p.DefaultValue, p.SortOrder
                                FROM dbo.NebimQueryParameters AS p WHERE p.NebimQueryId = q.Id ORDER BY p.SortOrder, p.ParameterName FOR JSON PATH)) AS qp
    CROSS APPLY (SELECT Json = (SELECT p.ParameterName, p.JsonName, p.DataType, p.Description, p.IsRequired, p.DefaultValue, p.SortOrder
                                FROM dbo.NebimQueryParameters AS p WHERE p.NebimQueryId = g.Id ORDER BY p.SortOrder, p.ParameterName FOR JSON PATH)) AS gp
WHERE q.CompanyId IS NOT NULL
      AND q.IsActive = g.IsActive
      AND ISNULL(q.ProcedureName, N'') = ISNULL(g.ProcedureName, N'')
      AND ISNULL(q.ToolDescription, N'') = ISNULL(g.ToolDescription, N'')
      AND ISNULL(q.SchemaJson, N'') = ISNULL(g.SchemaJson, N'')
      AND ISNULL(qp.Json, N'') = ISNULL(gp.Json, N'')
      AND NOT EXISTS (SELECT 1 FROM dbo.NebimQueryExecutionLogs AS l WHERE l.NebimQueryId = q.Id);

UPDATE p
SET Description = REPLACE(p.Description, N'örn. EH-6763', N'örn. ABC-1234'), UpdatedDate = @Now
FROM dbo.NebimQueryParameters AS p
    INNER JOIN dbo.NebimQueries AS q ON q.Id = p.NebimQueryId
WHERE q.CompanyId IS NULL AND CHARINDEX(N'örn. EH-6763', p.Description) > 0;

-- 2) Firmanın kendi ürün özelliği kodları (ortak metinden çıkmadan önce)
INSERT INTO dbo.KnowledgeBaseEntries (Id, AppCode, CompanyId, TypeId, ExtensionId, Title, Content, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), N'AI_CHAT', s.CompanyId, @KnowledgeType, @NebimId, N'Ürün özelliği kodları',
       N'prItemAttribute tablosundaki ürün özelliği türleri (AttributeTypeCode): 1 kutu, 2 tedarikçi kodu, 3 tedarikçi, 4 sezon.', 205, 1, @Now, @Now
FROM (SELECT DISTINCT CompanyId FROM dbo.KnowledgeBaseEntries
      WHERE AppCode = N'AI_CHAT' AND ExtensionId = @NebimId AND CompanyId IS NOT NULL AND Title = N'Nebim tabloları' AND IsActive = 1
            AND CHARINDEX(@AttributeCodes, Content) > 0) AS s
WHERE NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries AS e
                  WHERE e.AppCode = N'AI_CHAT' AND e.ExtensionId = @NebimId AND e.CompanyId = s.CompanyId AND e.Title = N'Ürün özelliği kodları');

-- 3) Bilgi Bankası
DECLARE @Titles TABLE (Title NVARCHAR(200) NOT NULL PRIMARY KEY);
INSERT INTO @Titles (Title)
VALUES (N'Tanımsız Nebim sorgusu'), (N'Hazır aracı olmayan Nebim sorusu'), (N'Depo transferi kodunun doğrulanması'),
       (N'Nebim tabloları'), (N'Sipariş, satış ve iade tanımları');

UPDATE e
SET CompanyId = NULL, UpdatedDate = @Now
FROM dbo.KnowledgeBaseEntries AS e
    INNER JOIN @Titles AS t ON t.Title = e.Title
WHERE e.AppCode = N'AI_CHAT' AND e.ExtensionId = @NebimId AND e.CompanyId = @SourceId
      AND NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries AS g
                      WHERE g.AppCode = N'AI_CHAT' AND g.ExtensionId = @NebimId AND g.CompanyId IS NULL AND g.Title = e.Title);

-- Ortak kayıt firmanınkinin yanında verilir, yerine geçmez: aynı metin AI'a iki kez gitmesin
DELETE e
FROM dbo.KnowledgeBaseEntries AS e
    INNER JOIN @Titles AS t ON t.Title = e.Title
    INNER JOIN dbo.KnowledgeBaseEntries AS g ON g.AppCode = e.AppCode AND g.ExtensionId = e.ExtensionId AND g.CompanyId IS NULL AND g.Title = e.Title
WHERE e.AppCode = N'AI_CHAT' AND e.ExtensionId = @NebimId AND e.CompanyId IS NOT NULL
      AND e.TypeId = g.TypeId AND e.IsActive = g.IsActive AND e.Content = g.Content AND ISNULL(e.Condition, N'') = ISNULL(g.Condition, N'');

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(REPLACE(Content, @AttributeCodes,
                              N'prItemAttribute (AttributeTypeCode özellik türüdür), adları cdItemAttributeDesc. Tür kodlarının anlamı firmaya göre değişir; ayrıca yazmıyorsa tahmin etme, describe_tables ile tür adlarının tablosunu bulup oku.'),
                      N'Raf stoğu: AllProductStock', N'Raf takibi varsa raf stoğu: AllProductStock'),
    UpdatedDate = @Now
WHERE AppCode = N'AI_CHAT' AND ExtensionId = @NebimId AND CompanyId IS NULL AND Title = N'Nebim tabloları'
      AND CHARINDEX(@AttributeCodes, Content) > 0;

COMMIT TRANSACTION;

SELECT Firma = ISNULL(c.Name, N'(ortak)'), Arac = COUNT(*), Acik = SUM(CAST(q.IsActive AS INT)),
       Parametre = SUM(p.Adet)
FROM dbo.NebimQueries AS q
    LEFT JOIN dbo.Companies AS c ON c.Id = q.CompanyId
    OUTER APPLY (SELECT Adet = COUNT(*) FROM dbo.NebimQueryParameters AS p WHERE p.NebimQueryId = q.Id) AS p
GROUP BY c.Name;

SELECT Firma = ISNULL(c.Name, N'(ortak)'), t.Usage, e.Title, e.IsActive, e.SortOrder, Uzunluk = LEN(e.Content)
FROM dbo.KnowledgeBaseEntries AS e
    INNER JOIN dbo.KnowledgeBaseTypes AS t ON t.Id = e.TypeId
    LEFT JOIN dbo.Companies AS c ON c.Id = e.CompanyId
WHERE e.AppCode = N'AI_CHAT' AND e.ExtensionId = @NebimId
ORDER BY c.Name, e.SortOrder;
GO
