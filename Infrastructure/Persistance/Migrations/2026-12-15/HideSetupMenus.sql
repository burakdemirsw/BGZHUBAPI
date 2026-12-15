/*
    Kurulum Sihirbazı yan menüden kalkar; uygulamanın Ayarlar ekranından ve Uygulamalar ekranından (/apps) açılır:
      - Sipariş Takip & İade   /otp/setup                    → Ayarlar (/otp/settings)
      - E-Ticaret SMS          /order-sms/setup              → Ayarlar (/order-sms/settings)
      - Akıllı Uyarılar        /smart-alerts/setup           → Uyarı Ayarları (/smart-alerts/settings)
      - AI Sohbet              /ai-chat/setup                → Ayarlar (/ai-chat/settings)
      - Soru & Cevap Merkezi   /marketplace-questions/setup  → Ayarlar (/marketplace-questions/settings)

    Menü SİLİNMEZ, gizlenir (IsInvisible = 1): sayfanın yetkisi menünün rol eşleşmesinden gelir, silinirse sihirbaz 403
    verir. Menü ekleyen eski scriptler de uygulamanın grubunu bu kayıtlardan bulur.

    YALNIZ client bu değişiklikle canlıya yayınlandıktan SONRA çalıştırılır: eski client Uygulamalar ekranındaki Kurulum
    bağlantısını ve kuruluma yönlendirmeyi yan menüde görünen kayıtlara göre gösterir, gizli menüde ikisi de kaybolur.

    İdempotenttir. Yan menüyü düzenle ekranından bilerek yeniden gösterilen kurulum menüsü tekrar çalıştırmada yine gizlenir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @setup TABLE (Url NVARCHAR(200) PRIMARY KEY);
INSERT INTO @setup (Url)
VALUES (N'/otp/setup'), (N'/order-sms/setup'), (N'/smart-alerts/setup'), (N'/ai-chat/setup'), (N'/marketplace-questions/setup');

UPDATE m
SET IsInvisible = 1, UpdatedDate = GETDATE()
FROM dbo.Menus m
JOIN @setup s ON m.Url IN (s.Url, STUFF(s.Url, 1, 1, N''))
WHERE m.IsInvisible = 0;

COMMIT TRANSACTION;
GO

SELECT p.Name AS ParentName, m.Name, m.Url, m.OrderIndex, m.IsBlocked, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
LEFT JOIN dbo.Menus p ON p.Id = m.ParentId
WHERE m.Url LIKE N'%/setup'
ORDER BY p.Name, m.OrderIndex;
GO
