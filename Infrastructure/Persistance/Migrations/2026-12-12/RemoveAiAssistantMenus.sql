-- =====================================================================================
-- Eski asistan yapısının menü kayıtlarını kaldırır ("AI Asistan" başlığı altında):
-- AI Asistanlar (/admin/ai-assistants), AI Bilgi Bankası (/admin/ai-knowledge),
-- AI Bilgi Tipleri (/admin/ai-knowledge-types).
--
-- Hiçbir AI akışı asistan kaydını ve eski bilgi tabanını artık okumuyor: model her uygulamanın
-- AI Ayarları'ndan (dbo.AiAppModelSettings), talimat / bilgi / politika ortak Bilgi Bankası'ndan
-- (dbo.KnowledgeBaseEntries) geliyor. Tablolar (dbo.AiAssistants, dbo.AiKnowledge,
-- dbo.AiKnowledgeTypes) silinmez, yedek kalır. "Sağlayıcı ve Model", "Kayıtlar" ve "Nebim" kalır.
--
-- Kayıtlar Id ile değil adresle bulunur; her veritabanında çalışır. Tekrar çalıştırıldığında
-- silecek kayıt bulamaz, hata vermez. Alt menüsü kalmayan, kendi adresi olmayan üst grup da silinir
-- (bugün "Asistanlar" ve "AI Asistan > Bilgi Bankası" grupları).
-- =====================================================================================

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

DECLARE @AssistantMenus TABLE (Id uniqueidentifier PRIMARY KEY, ParentId uniqueidentifier NULL);

INSERT INTO @AssistantMenus (Id, ParentId)
SELECT Id, ParentId
FROM dbo.Menus
WHERE Url IN (
    N'admin/ai-assistants',      N'/admin/ai-assistants',
    N'admin/ai-knowledge',       N'/admin/ai-knowledge',
    N'admin/ai-knowledge-types', N'/admin/ai-knowledge-types'
);

DECLARE @EmptyParents TABLE (Id uniqueidentifier PRIMARY KEY);

INSERT INTO @EmptyParents (Id)
SELECT p.Id
FROM dbo.Menus p
WHERE p.Id IN (SELECT ParentId FROM @AssistantMenus WHERE ParentId IS NOT NULL)
  AND NULLIF(LTRIM(RTRIM(p.Url)), N'') IS NULL
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Menus c
      WHERE c.ParentId = p.Id
        AND c.Id NOT IN (SELECT Id FROM @AssistantMenus)
  );

DELETE FROM dbo.RoleMenus
WHERE MenuId IN (SELECT Id FROM @AssistantMenus UNION SELECT Id FROM @EmptyParents);
PRINT CONCAT(N'RoleMenus silinen: ', @@ROWCOUNT);

DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @AssistantMenus);
PRINT CONCAT(N'Menus (asistan menüleri) silinen: ', @@ROWCOUNT);

DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @EmptyParents);
PRINT CONCAT(N'Menus (boş kalan üst grup) silinen: ', @@ROWCOUNT);

COMMIT TRANSACTION;
GO
