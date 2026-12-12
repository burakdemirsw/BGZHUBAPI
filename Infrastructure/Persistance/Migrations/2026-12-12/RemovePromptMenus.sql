-- =====================================================================================
-- Eski "AI Asistan > Asistanlar" altındaki prompt ekranlarının menü kayıtlarını kaldırır:
-- Promptlar (/admin/prompts), Prompt Asistan Atamaları (/admin/prompt-ai-assistants),
-- Prompt Tipleri (/admin/prompt-types).
--
-- AI Sohbet bu tabloları 10.09.2026'dan beri okumuyor; platformun kuralları artık her uygulamanın
-- Bilgi Bankası'nda "Politika" tipiyle yazılıyor (dbo.KnowledgeBaseEntries). Tablolar
-- (dbo.Prompts, dbo.PromptAiAssistants, dbo.PromptTypes) silinmez, yedek kalır.
--
-- Kayıtlar Id ile değil adresle bulunur; her veritabanında çalışır. Tekrar çalıştırıldığında
-- silecek kayıt bulamaz, hata vermez. Alt menüsü kalmayan, kendi adresi olmayan üst grup da silinir
-- (bugün "Asistanlar" grubunda AI Asistanlar kaldığı için silinmez).
-- =====================================================================================

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

DECLARE @PromptMenus TABLE (Id uniqueidentifier PRIMARY KEY, ParentId uniqueidentifier NULL);

INSERT INTO @PromptMenus (Id, ParentId)
SELECT Id, ParentId
FROM dbo.Menus
WHERE Url IN (
    N'admin/prompts',              N'/admin/prompts',
    N'admin/prompt-ai-assistants', N'/admin/prompt-ai-assistants',
    N'admin/prompt-types',         N'/admin/prompt-types'
);

DECLARE @EmptyParents TABLE (Id uniqueidentifier PRIMARY KEY);

INSERT INTO @EmptyParents (Id)
SELECT p.Id
FROM dbo.Menus p
WHERE p.Id IN (SELECT ParentId FROM @PromptMenus WHERE ParentId IS NOT NULL)
  AND NULLIF(LTRIM(RTRIM(p.Url)), N'') IS NULL
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Menus c
      WHERE c.ParentId = p.Id
        AND c.Id NOT IN (SELECT Id FROM @PromptMenus)
  );

DELETE FROM dbo.RoleMenus
WHERE MenuId IN (SELECT Id FROM @PromptMenus UNION SELECT Id FROM @EmptyParents);
PRINT CONCAT(N'RoleMenus silinen: ', @@ROWCOUNT);

DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @PromptMenus);
PRINT CONCAT(N'Menus (prompt menüleri) silinen: ', @@ROWCOUNT);

DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @EmptyParents);
PRINT CONCAT(N'Menus (boş kalan üst grup) silinen: ', @@ROWCOUNT);

COMMIT TRANSACTION;
GO
