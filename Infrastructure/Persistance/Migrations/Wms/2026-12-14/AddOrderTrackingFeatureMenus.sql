/*
    Kenar menü, "Sipariş Takip & İade": İade Talepleri'nin hemen altına
      - Raporlar  /otp/reports  (iade oranı, nedenler, en çok iade edilen ürünler ve bedenler, sonuçlanma süresi)
      - İade Kuralları  /otp/return-rules  (değişim, fotoğraf, hediye çeki, otomatik onay; hepsi kapalı başlar)
    Sayfaları İade Talepleri'ni (/otp/claims) gören roller görür. Veriyi API kullanıcının şirketine göre sınırlar.

    İdempotenttir; aynı url ya da aynı rol-menü eşleşmesi tekrar eklenmez. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER, @claimsOrder INT;
SELECT TOP 1 @parentId = ParentId, @claimsOrder = OrderIndex FROM dbo.Menus WHERE Url = N'/otp/claims';

IF @parentId IS NULL
    THROW 50001, N'/otp/claims menüsü ya da bağlı olduğu "Sipariş Takip & İade" başlığı bulunamadı.', 1;

BEGIN TRANSACTION;

DECLARE @menus TABLE (Name NVARCHAR(100), Description NVARCHAR(300), Url NVARCHAR(200), Icon NVARCHAR(100), Seq INT);
INSERT INTO @menus VALUES
    (N'Raporlar', N'İade oranı, iade nedenleri, en çok iade edilen ürünler ve bedenler', N'/otp/reports', N'fa-solid fa-chart-column', 1),
    (N'İade Kuralları', N'Değişim, iade fotoğrafı, hediye çeki ve otomatik onay kuralları', N'/otp/return-rules', N'fa-solid fa-list-check', 2);

DELETE FROM @menus WHERE Url IN (SELECT m.Url FROM dbo.Menus m WHERE m.Url IS NOT NULL);

-- Yeni menülere İade Talepleri'nin altında yer açılır
UPDATE dbo.Menus
SET OrderIndex = OrderIndex + (SELECT COUNT(*) FROM @menus)
WHERE ParentId = @parentId AND OrderIndex > @claimsOrder AND EXISTS (SELECT 1 FROM @menus);

INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
SELECT NEWID(), @parentId, n.Name, n.Description, n.Url, n.Icon,
       @claimsOrder + ROW_NUMBER() OVER (ORDER BY n.Seq), NULL, 0, 0, @now, @now, 0
FROM @menus n;

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), src.RoleId, m.Id, 0, @now, @now
FROM (SELECT DISTINCT rm.RoleId
      FROM dbo.RoleMenus rm
      JOIN dbo.Menus claims ON claims.Id = rm.MenuId AND claims.Url = N'/otp/claims'
      WHERE rm.IsBlocked = 0) src
CROSS JOIN dbo.Menus m
WHERE m.Url IN (N'/otp/reports', N'/otp/return-rules')
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = src.RoleId AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
