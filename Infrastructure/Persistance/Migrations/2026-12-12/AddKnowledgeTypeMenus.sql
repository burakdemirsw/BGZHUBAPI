/*
    Kenar menü: AI uygulamalarının başlıkları aynı düzende olur. Her uygulamada önce uygulamanın kendi ekranları, sonra Raporlar /
    Arka Plan Servisleri, en sonda AI bölümü aynı sırayla: AI Ayarları -> Bilgi Bankası -> Bilgi Kaynağı Tipleri ->
    Kurulum Sihirbazı (varsa).
      - AI Sohbet              : "Ayarlar" adı "AI Ayarları" olur; /ai-chat/knowledge-types eklenir.
      - Soru & Cevap Merkezi   : "Bilgi Kaynakları" adı "Bilgi Bankası" olur.
      - E-Ticaret AI Asistanı  : "Mağaza Bilgileri" adı "Bilgi Bankası" olur; /storefront/knowledge-types eklenir.
    Bilgi Bankası ve tipleri ortak tablolardadır (dbo.KnowledgeBaseEntries / dbo.KnowledgeBaseTypes).
    Yeni tipler menülerini /marketplace-questions/knowledge-types'ı gören roller görür (Sistem Yöneticisi). Yetkiyi API
    verir: tip ekleme / değiştirme / silme yalnız Sistem Yöneticisi.

    Grup, Bilgi Bankası menüsünün bağlı olduğu kayıttan bulunur; /background-jobs gibi birden çok grupta olan adresler
    yalnız o grupta değişir. Listede olmayan menü (sonradan eklenen) yerinde kalır; kurulum sihirbazı yine en sona
    alınır.
    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez, sıra / ad zaten doğruysa
    değişmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @typesName NVARCHAR(100) = N'Bilgi Kaynağı Tipleri';
DECLARE @typesDescription NVARCHAR(500) = N'Bilgi Bankası kayıtlarının tipleri; bütün şirketler için ortak (yalnız Sistem Yöneticisi)';

-- Grup: Bilgi Bankası menüsünün adresi (grubu bulmak için). Name / Description boşsa değişmez.
DECLARE @layout TABLE (
    GroupUrl NVARCHAR(200) NOT NULL,
    Url NVARCHAR(200) NOT NULL,
    OrderIndex INT NOT NULL,
    Name NVARCHAR(100) NULL,
    Description NVARCHAR(500) NULL);

INSERT INTO @layout (GroupUrl, Url, OrderIndex, Name, Description) VALUES
    -- AI Sohbet
    (N'/ai-chat/knowledge', N'/nebim-ai-chat',             1, NULL, NULL),
    (N'/ai-chat/knowledge', N'/ai-chat/extensions',        2, NULL, NULL),
    (N'/ai-chat/knowledge', N'/ai-chat/reports',           3, NULL, NULL),
    (N'/ai-chat/knowledge', N'/ai-chat/settings',          4, N'AI Ayarları', NULL),
    (N'/ai-chat/knowledge', N'/ai-chat/knowledge',         5, N'Bilgi Bankası', N'AI Sohbet''in uyduğu talimatlar ve firmanın bilgileri'),
    (N'/ai-chat/knowledge', N'/ai-chat/knowledge-types',   6, @typesName, @typesDescription),
    (N'/ai-chat/knowledge', N'/ai-chat/setup',             7, NULL, NULL),
    -- Soru & Cevap Merkezi
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions',                   1, NULL, NULL),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/canned-answers',    2, NULL, NULL),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/test',              3, NULL, NULL),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/reports',           4, NULL, NULL),
    (N'/marketplace-questions/knowledge-sources', N'/background-jobs',                         5, NULL, NULL),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/ai-settings',       6, NULL, NULL),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/ai-models',         7, NULL, NULL),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/knowledge-sources', 8, N'Bilgi Bankası', N'Soru & Cevap AI''ının uyduğu talimatlar ve mağaza bilgileri'),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/knowledge-types',   9, @typesName, @typesDescription),
    (N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/setup',            10, NULL, NULL),
    -- E-Ticaret AI Asistanı
    (N'/storefront/knowledge', N'/storefront/settings',         1, NULL, NULL),
    (N'/storefront/knowledge', N'/storefront/payment-methods',  2, NULL, NULL),
    (N'/storefront/knowledge', N'/background-jobs',             3, NULL, NULL),
    (N'/storefront/knowledge', N'/storefront/knowledge',        4, N'Bilgi Bankası', N'Asistanın uyduğu talimatlar ve kargo, iade, ödeme, beden gibi bilgiler'),
    (N'/storefront/knowledge', N'/storefront/knowledge-types',  5, @typesName, @typesDescription);

DECLARE @groups TABLE (GroupUrl NVARCHAR(200) NOT NULL, ParentId UNIQUEIDENTIFIER NULL);
INSERT INTO @groups (GroupUrl, ParentId)
SELECT DISTINCT l.GroupUrl,
       (SELECT TOP 1 m.ParentId FROM dbo.Menus m WHERE m.Url = l.GroupUrl AND m.ParentId IS NOT NULL)
FROM @layout l;

IF EXISTS (SELECT 1 FROM @groups WHERE ParentId IS NULL)
    THROW 50001, N'Bir AI uygulamasının Bilgi Bankası menüsü ya da bağlı olduğu grup bulunamadı.', 1;

-- Tipler menüleri (yoksa eklenir; sırası aşağıda verilir)
INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), g.ParentId, l.Name, l.Description, l.Url, N'fa-solid fa-tags', l.OrderIndex, NULL, 0, 0, @now, @now, 0
FROM @layout l
JOIN @groups g ON g.GroupUrl = l.GroupUrl
WHERE l.Url LIKE N'%/knowledge-types'
  AND NOT EXISTS (SELECT 1 FROM dbo.Menus m WHERE m.Url = l.Url);

-- Sıra, ad ve açıklama (yalnız değişenler)
UPDATE m
SET OrderIndex = l.OrderIndex,
    Name = ISNULL(l.Name, m.Name),
    Description = ISNULL(l.Description, m.Description),
    UpdatedDate = @now
FROM dbo.Menus m
JOIN @groups g ON g.ParentId = m.ParentId
JOIN @layout l ON l.GroupUrl = g.GroupUrl AND l.Url = m.Url
WHERE m.OrderIndex <> l.OrderIndex
   OR (l.Name IS NOT NULL AND m.Name <> l.Name)
   OR (l.Description IS NOT NULL AND ISNULL(m.Description, N'') <> l.Description);

-- Kurulum sihirbazı uygulamanın menüsünde en sonda kalır (MoveSetupMenusLast.sql ile aynı kural).
UPDATE s
SET OrderIndex = x.MaxOrderIndex + 1, UpdatedDate = @now
FROM dbo.Menus s
JOIN @groups g ON g.ParentId = s.ParentId
CROSS APPLY (SELECT MAX(o.OrderIndex) AS MaxOrderIndex FROM dbo.Menus o WHERE o.ParentId = s.ParentId AND o.Id <> s.Id) x
WHERE s.Url LIKE N'%/setup'
  AND x.MaxOrderIndex IS NOT NULL
  AND s.OrderIndex <= x.MaxOrderIndex;

-- Yeni tipler menülerini Soru & Cevap'ın tipler menüsünü gören roller görür.
INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM dbo.RoleMenus src
JOIN dbo.Menus mq ON mq.Id = src.MenuId AND mq.Url = N'/marketplace-questions/knowledge-types'
CROSS JOIN dbo.Menus m
WHERE m.Url IN (N'/ai-chat/knowledge-types', N'/storefront/knowledge-types')
  AND src.IsBlocked = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.Icon, m.OrderIndex,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.ParentId IN (SELECT ParentId FROM dbo.Menus
                     WHERE Url IN (N'/ai-chat/knowledge', N'/marketplace-questions/knowledge-sources', N'/storefront/knowledge'))
ORDER BY p.Name, m.OrderIndex;
GO
