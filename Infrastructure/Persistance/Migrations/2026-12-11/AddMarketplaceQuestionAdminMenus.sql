/*
    Kenar menü, "Soru & Cevap Merkezi" başlığı altında yalnız Sistem Yöneticisi'nin gördüğü iki sayfa:
      - Bilgi Kaynağı Tipleri  /marketplace-questions/knowledge-types  (tüm şirketler için ortak tip listesi)
      - AI Model Eşleştirme    /marketplace-questions/ai-models        (pazaryeri başına AI modeli, tüm şirketler için)
    Yetkiyi API verir ([SystemAdminRequired]); menü yalnız gösterir.

    Önkoşul: 2026-12-11/AddMarketplaceQuestionMenus.sql (başlık).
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
    THROW 50001, N'"Soru & Cevap Merkezi" menü başlığı yok; önce AddMarketplaceQuestionMenus.sql çalıştırılmalı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/marketplace-questions/knowledge-types')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Bilgi Kaynağı Tipleri', N'Tüm şirketler için ortak bilgi kaynağı tipleri (yalnız Sistem Yöneticisi)',
            N'/marketplace-questions/knowledge-types', N'fa-solid fa-tags', 6, NULL, 0, 0, @now, @now, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/marketplace-questions/ai-models')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'AI Model Eşleştirme', N'Pazaryeri başına Soru & Cevap AI modeli (yalnız Sistem Yöneticisi)',
            N'/marketplace-questions/ai-models', N'fa-solid fa-robot', 7, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
CROSS JOIN dbo.Menus m
WHERE r.RoleDescription = N'Sistem Yöneticisi'
  AND m.Url IN (N'/marketplace-questions/knowledge-types', N'/marketplace-questions/ai-models')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
