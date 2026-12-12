/*
    Kenar menü, "Soru & Cevap Merkezi" başlığı altında Raporlar sayfası (/marketplace-questions/reports): cevap süresi,
    cevap kaynakları, soru konuları ve en çok soru alan ürünler. Sorular sayfasını (/marketplace-questions) gören
    rollere atanır. Veriyi API kullanıcının şirketine göre sınırlar; menü yalnız gösterir.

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

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/marketplace-questions/reports')
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @titleId, N'Raporlar', N'Cevap süresi, cevap kaynakları, soru konuları ve en çok soru alan ürünler',
            N'/marketplace-questions/reports', N'fa-solid fa-chart-column', 10, NULL, 0, 0, @now, @now, 0);

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (
    SELECT DISTINCT rm.RoleId
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus q ON q.Id = rm.MenuId
    WHERE q.Url = N'/marketplace-questions' AND rm.IsBlocked = 0
) src
CROSS JOIN dbo.Menus m
WHERE m.Url = N'/marketplace-questions/reports'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
