/*
    Kurulum sihirbazı her uygulamanın menüsünde en sonda durur (AI Sohbet, Soru & Cevap Merkezi, E-Ticaret SMS ve
    sonradan eklenecek uygulamalar). Adresi "/setup" ile biten menü, aynı başlıktaki diğer menülerin en büyük sırasının bir
    fazlasına taşınır.

    İdempotenttir: zaten en sondaysa dokunulmaz; yeni menü eklenince tekrar çalıştırılırsa kurulumu yine sona alır.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

UPDATE m
SET OrderIndex = x.MaxOrderIndex + 1,
    UpdatedDate = GETDATE()
FROM dbo.Menus m
CROSS APPLY (
    SELECT MAX(s.OrderIndex) AS MaxOrderIndex
    FROM dbo.Menus s
    WHERE s.ParentId = m.ParentId AND s.Id <> m.Id
) x
WHERE m.ParentId IS NOT NULL
  AND m.Url LIKE N'%/setup'
  AND x.MaxOrderIndex IS NOT NULL
  AND m.OrderIndex <= x.MaxOrderIndex;
GO
