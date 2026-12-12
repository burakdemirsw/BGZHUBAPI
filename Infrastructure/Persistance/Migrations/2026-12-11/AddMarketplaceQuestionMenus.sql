/*
    Kenar menü: "Soru & Cevap Merkezi" ayrı başlık (Satış Kanalları ile Sipariş Takip & İade arasında) ve altında
      - Sorular           /marketplace-questions                    (mevcut sayfa; Satış Kanalları altından taşınır)
      - AI Ayarları       /marketplace-questions/ai-settings        (yeni; varsayılan model, mağaza bilgileri, pazaryerine göre
                                                                     model ve otomatik cevaplama)
      - Bilgi Kaynakları  /marketplace-questions/knowledge-sources  (yeni)
      - Test Alanı        /marketplace-questions/test               (yeni; müşteri gibi soru sorup AI cevabını görme)
      - Arka Plan Servisleri  /background-jobs  (Yönetim'deki "Servisler" sayfasının ikinci menü kaydı; soru çekme ve
                              otomatik cevaplama işlerinin son / sonraki çalışması burada görülür)
    Başlık ve yeni kayıtlar, mevcut Soru & Cevap sayfası atanmış rollere eşlenir.

    İdempotenttir; tekrar çalıştırılabilir (aynı url / aynı rol-menü eşleşmesi tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @titleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = N'Soru & Cevap Merkezi' AND IsTitle = 1 AND ParentId IS NULL);

IF @titleId IS NULL
BEGIN
    SET @titleId = NEWID();
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (@titleId, NULL, N'Soru & Cevap Merkezi', N'Pazaryeri müşteri soruları ve AI cevaplama', NULL, NULL, 25, NULL, 0, 0, @now, @now, 1);
END

UPDATE dbo.Menus
SET ParentId = @titleId, Name = N'Sorular', OrderIndex = 1, UpdatedDate = @now
WHERE Url = N'/marketplace-questions' AND IsTitle = 0
  AND (ParentId IS NULL OR ParentId <> @titleId OR Name <> N'Sorular' OR OrderIndex <> 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/marketplace-questions/ai-settings')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'AI Ayarları', N'Soru & Cevap AI modeli, mağaza bilgileri ve otomatik cevaplama',
            N'/marketplace-questions/ai-settings', N'fa-solid fa-gear', 2, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/marketplace-questions/knowledge-sources')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Bilgi Kaynakları', N'Soru & Cevap AI''ının kullandığı mağaza bilgileri',
            N'/marketplace-questions/knowledge-sources', N'fa-solid fa-book-open', 3, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/marketplace-questions/test')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Test Alanı', N'Müşteri gibi soru sorup AI cevabını görme (kaydedilmez, gönderilmez)',
            N'/marketplace-questions/test', N'fa-solid fa-flask', 4, NULL, 0, 0, @now, @now, 0);

-- Sıra: Sorular, AI Ayarları, Bilgi Kaynakları, Test Alanı, Arka Plan Servisleri
UPDATE dbo.Menus SET OrderIndex = 3, UpdatedDate = @now
WHERE Url = N'/marketplace-questions/knowledge-sources' AND ParentId = @titleId AND OrderIndex <> 3;
UPDATE dbo.Menus SET OrderIndex = 4, UpdatedDate = @now
WHERE Url = N'/marketplace-questions/test' AND ParentId = @titleId AND OrderIndex <> 4;
UPDATE dbo.Menus SET OrderIndex = 5, UpdatedDate = @now
WHERE Url = N'/background-jobs' AND ParentId = @titleId AND OrderIndex <> 5;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/background-jobs' AND ParentId = @titleId)
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Arka Plan Servisleri', N'Soru çekme ve otomatik cevaplama işlerinin çalışma durumu',
            N'/background-jobs', N'fa-solid fa-clock-rotate-left', 5, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus q ON q.Id = rm.MenuId
    WHERE q.Url = N'/marketplace-questions' AND rm.IsBlocked = 0
) src
CROSS JOIN dbo.Menus m
WHERE (m.Id = @titleId OR m.Url IN (N'/marketplace-questions/ai-settings', N'/marketplace-questions/knowledge-sources', N'/marketplace-questions/test')
       OR (m.Url = N'/background-jobs' AND m.ParentId = @titleId))
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
