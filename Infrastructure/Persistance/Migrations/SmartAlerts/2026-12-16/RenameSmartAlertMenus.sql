/*
    Akıllı Uyarılar menüsünde otomasyonlar öne çıkar (kullanıcı kararı, 2026-12-16):
      - /smart-alerts           "Uyarılar"       → "Otomasyonlar" (otomasyon listesi + yakalanan olaylar sekmesi)
      - /smart-alerts/settings  "Uyarı Ayarları" → "Ayarlar"      (Genel, Bildirimler, Durum; Otomasyonlar bölümü kalktı)

    Menüler silinmez, adresleri ve rol eşleşmeleri değişmez; yalnız ad, açıklama ve ikon güncellenir.

    YALNIZ client ve API bu değişiklikle canlıya yayınlandıktan SONRA çalıştırılır: eski client'ta /smart-alerts yalnız uyarı
    listesidir, "Otomasyonlar" adı yanlış sayfayı gösterir.

    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

UPDATE dbo.Menus
SET Name = N'Otomasyonlar',
    Description = N'Kurduğunuz otomasyonlar ve yakaladıkları olaylar (süren ve geçmiş uyarılar)',
    Icon = N'fa-solid fa-diagram-project',
    UpdatedDate = GETDATE()
WHERE Url IN (N'/smart-alerts', N'smart-alerts')
  AND (Name <> N'Otomasyonlar' OR Icon <> N'fa-solid fa-diagram-project' OR Description IS NULL
       OR Description <> N'Kurduğunuz otomasyonlar ve yakaladıkları olaylar (süren ve geçmiş uyarılar)');

UPDATE dbo.Menus
SET Name = N'Ayarlar',
    Description = N'Uygulamayı açma, izlenecek siteler, telefon bildirimleri ve uygulamanın durumu',
    Icon = N'fa-solid fa-gear',
    UpdatedDate = GETDATE()
WHERE Url IN (N'/smart-alerts/settings', N'smart-alerts/settings')
  AND (Name <> N'Ayarlar' OR Icon <> N'fa-solid fa-gear' OR Description IS NULL
       OR Description <> N'Uygulamayı açma, izlenecek siteler, telefon bildirimleri ve uygulamanın durumu');

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.Icon, m.OrderIndex, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url LIKE N'/smart-alerts%'
ORDER BY m.OrderIndex;
GO
