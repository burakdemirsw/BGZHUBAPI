/*
    Uygulamaların altındaki "Arka Plan Servisleri" menüsü ortak /background-jobs adresi yerine uygulamanın kendi
    adresini açar; sayfa yalnız o uygulamanın servislerini gösterir:
      - Soru & Cevap Merkezi   → /marketplace-questions/background-jobs
      - E-Ticaret AI Asistanı  → /storefront/background-jobs
    Yönetim'deki "Servisler" (/background-jobs) bütün servisleri göstermeye devam eder.

    YALNIZ client bu adreslerle canlıya yayınlandıktan SONRA çalıştırılır (önce çalıştırılırsa canlıdaki eski client
    bu iki menüde sayfayı bulamaz).

    Menünün Id'si, sırası ve rol eşleşmeleri korunur; yalnız adresi değişir. Menü, aynı grupta uygulamanın başka bir
    sayfası bulunduğu için o uygulamanın sayılır.

    İdempotenttir; tekrar çalıştırılabilir (adres zaten çevrildiyse bir şey değişmez).
    BgzHub'da 15.12.2026'da, client v1.0.0.49 yayınından sonra çalıştırıldı.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

DECLARE @apps TABLE (UrlPrefix NVARCHAR(100) NOT NULL, NewUrl NVARCHAR(200) NOT NULL);
INSERT INTO @apps (UrlPrefix, NewUrl)
VALUES (N'/marketplace-questions', N'/marketplace-questions/background-jobs'),
       (N'/storefront',            N'/storefront/background-jobs');

UPDATE m
SET Url = a.NewUrl, UpdatedDate = @now
FROM dbo.Menus m
JOIN @apps a ON EXISTS (
    SELECT 1 FROM dbo.Menus s
    WHERE s.ParentId = m.ParentId AND (s.Url = a.UrlPrefix OR s.Url LIKE a.UrlPrefix + N'/%'))
WHERE m.Url IN (N'/background-jobs', N'background-jobs')
  AND NOT EXISTS (SELECT 1 FROM dbo.Menus x WHERE x.Url = a.NewUrl);

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex, m.IsBlocked, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url LIKE N'%background-jobs'
ORDER BY p.Name, m.OrderIndex;
GO
